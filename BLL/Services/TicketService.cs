using BLL.Clients;
using BLL.Hubs;
using DAL.Interfaces;
using Domain.DTOs;
using Domain.Enums;
using Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Resend;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class TicketService : Service<Ticket> 
    {
        IRepository<Ticket> _rep;
        EmailService _emailService;
        UserManager<User> _userManager;
        IConfiguration _configuration;
        IResend _resendClient;
        IHubContext<ChatHub> _hubContext;
        GeminiClient _geminiClient;
        SupportFileService _supportFileService;
        public TicketService(IRepository<Ticket> rep, EmailService emailService, UserManager<User> userManager, IConfiguration configuration, IResend resendClient, IHubContext<ChatHub> hubContext, GeminiClient geminiClient, SupportFileService supportFileService) : base(rep)
        {
            _rep = rep;
            _emailService = emailService;
            _userManager = userManager;
            _configuration = configuration;
            _resendClient = resendClient;
            _hubContext = hubContext;
            _geminiClient = geminiClient;
            _supportFileService = supportFileService;
        }

        public async Task<Ticket?> CreateTicket(CreateTicket request, string userId)
        {
            var tickets = await GetAllAsync();
            var ticket = tickets.FirstOrDefault(t => t.UserId == userId && t.IsOpen);
            if (ticket != null) return null;
            ticket = new Ticket
            {
                Topic = request.Topic,
                UserId = userId,
                ConversationType = request.ConversationType
            };
            var storedFilePath = await UploadFileIfExistsAsync(ticket.Id, request.FilePath);
            ticket.Messages.Add(new Message
            {
                Content = request.FirstMessage,
                FilePath = storedFilePath,
                SenderId = userId
            });
            if (ticket.ConversationType == Conversation.LiveChat)
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (user != null)
                {
                    await SendChatMessageAsync(ticket.Id, user.UserName!, new MessageDto
                    {
                        Content = request.FirstMessage,
                        FilePath = request.FilePath
                    });
                }
            }
            if (ticket.ConversationType == Conversation.AI)
            {
                ticket.AgentId = "AI";
                var responce = await _geminiClient.GetSupportReply(ticket, _configuration["Gemini:ApiKey"] ?? string.Empty);
                ticket.Messages.Add(new Message
                {
                    Content = responce.Content,
                    SenderId = "AI"
                });
            }
            ticket.TicketPriority = await _geminiClient.GetPriority(ticket, _configuration["Gemini:ApiKey"] ?? string.Empty);
            await CreateAsync(ticket);
            return ticket;  
        }
        public async Task<(bool success, string? message)> AcceptTicket(string ticketId, string agentId, MessageDto message)
        {
            var ticket = await GetAsync(ticketId);
            if (ticket == null) return (false, "Ticket not found");
            if (!ticket.IsOpen) return (false, "Ticket is closed");
            if (!string.IsNullOrEmpty(ticket.AgentId)) return (false, "Ticket is already accepted by another agent");
            ticket.AgentId = agentId;
            await UpdateAsync(ticket);
            var responce = await Responce(ticketId, agentId, message);
            return responce;
        }
        public async Task<List<Ticket>> GetOpenedTickets()
        {
            var tickets = await GetAllAsync();
            return tickets
                .Where(x => x.IsOpen)
                .OrderByDescending(x => x.TicketPriority)
                .ToList();
        }
        public async Task<(bool success, string? message)> Responce(string ticketId, string id, MessageDto message) 
        {
            var ticket = await GetAsync(ticketId);
            if (ticket == null) return (false, "Ticket not found");
            if (!ticket.IsOpen) return (false, "Ticket is closed");
            if (ticket.AgentId != id && ticket.UserId != id) return (false, "You are not the owner of this ticket");
            var storedFilePath = await UploadFileIfExistsAsync(ticket.Id, message.FilePath);
            ticket.Messages.Add(new Message
            {
                Content = message.Content,
                FilePath = storedFilePath,
                SenderId = id
            });
            if (ticket.ConversationType == Conversation.Email && ticket.AgentId == id)
            {
                var user = await _userManager.FindByIdAsync(ticket.UserId);
                var from = _configuration["Support:FromEmail"];
                var name = _configuration["Support:FromName"];
                await _emailService.SendEmailAsync(user.Email, ticket.Topic, message.Content, from, name, message.FilePath);
            }
            if (ticket.ConversationType == Conversation.LiveChat)
            {
                if (ticket.AgentId == id)
                {
                    var agent = await _userManager.FindByIdAsync(ticket.AgentId);
                    if (agent != null)
                        await SendChatMessageAsync(ticket.Id, agent.UserName!, message);
                }
                else if (ticket.UserId == id)
                {
                    var user = await _userManager.FindByIdAsync(ticket.UserId);
                    if (user != null)
                        await SendChatMessageAsync(ticket.Id, user.UserName!, message);
                }
            }
            if (ticket.ConversationType == Conversation.AI)
            {
                var responce = await _geminiClient.GetSupportReply(ticket, _configuration["Gemini:ApiKey"] ?? string.Empty);
                ticket.Messages.Add(new Message
                {
                    Content = responce.Content,
                    SenderId = "AI"
                });
            }
            await UpdateAsync(ticket);
            return (true, null);
        }
        public async Task<(bool success, string? message)> CloseTicket(string ticketId, string id)
        {
            var ticket = await GetAsync(ticketId);
            if (ticket == null) return (false, "Ticket not found");
            if (!ticket.IsOpen) return (false, "Ticket is already closed");
            if (ticket.AgentId != id && ticket.UserId != id) return (false, "You are not the owner of this ticket");
            ticket.IsOpen = false;
            ticket.ClosedAt = DateTime.UtcNow;
            await UpdateAsync(ticket);
            if (ticket.ConversationType == Conversation.LiveChat)
            {
                await _hubContext.Clients.Group(ticket.Id).SendAsync("TicketClosed", ticket.Id);
            }
            return (true, null);
        }

        private async Task<string?> UploadFileIfExistsAsync(string ticketId, string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return filePath;

            await using var stream = File.OpenRead(filePath);
            var (blobPath, _, _) = await _supportFileService.UploadAsync(ticketId, stream, Path.GetFileName(filePath));
            return blobPath;
        }

        private async Task SendChatMessageAsync(string chatRoomName, string userName, MessageDto message)
        {
            await _hubContext.Clients.Group(chatRoomName).SendAsync("ReceiveMessage", userName, message.Content);
            if (!string.IsNullOrEmpty(message.FilePath))
            {
                if (File.Exists(message.FilePath))
                {
                    var bytes = await File.ReadAllBytesAsync(message.FilePath);
                    await _hubContext.Clients.Group(chatRoomName).SendAsync("ReceiveFile", userName, bytes);
                }
                else
                {
                    var file = await _supportFileService.DownloadBytesAsync(message.FilePath);
                    if (file != null)
                        await _hubContext.Clients.Group(chatRoomName).SendAsync("ReceiveFile", userName, file.Value.bytes);
                }
            }
        }
        public async Task<Ticket?> GetTicketByUserId(string userId)
        {
            var tickets = await GetAllAsync();
            return tickets.FirstOrDefault(t => (t.UserId == userId || t.AgentId == userId) && t.IsOpen);
        }
        public async Task<List<Ticket>> GetAllTickets(string userId)
        {
            var tickets = await GetAllAsync();
            return tickets.Where(t => (t.UserId == userId || t.AgentId == userId)).ToList();
        }
        public async Task<(bool success, string? error, Stream? stream, string? contentType, string? fileName)> DownloadFile(string ticketId, string messageId, string userId)
        {
            var ticket = await GetAsync(ticketId);
            if (ticket == null) return (false, "Ticket not found", null, null, null);
            if (ticket.AgentId != userId && ticket.UserId != userId)
                return (false, "You are not the owner of this ticket", null, null, null);

            var message = ticket.Messages.FirstOrDefault(m => m.Id == messageId);
            if (message == null) return (false, "Message not found", null, null, null);
            if (string.IsNullOrWhiteSpace(message.FilePath))
                return (false, "Message does not contain a file", null, null, null);

            var file = await _supportFileService.OpenReadAsync(message.FilePath);
            if (file == null) return (false, "File not found", null, null, null);

            var fileName = Path.GetFileName(message.FilePath);
            return (true, null, file.Value.stream, file.Value.contentType, fileName);
        }
        public async Task<(bool success, string? message)> HandleEmailReceived(ResendWebhookPayload payload) 
        {
            if (payload.Type != "email.received" || payload.Data == null)   
                return (false, "Invalid payload");
            var emailResponse = await _resendClient.ReceivedEmailRetrieveAsync(payload.Data.EmailId);
            var email = emailResponse.Content;
            if (email == null) return (false, "Email not found");
            var user = await _userManager.FindByEmailAsync(email.From.Email);
            if (user == null) return (false, "User not found");
            var ticket = (await GetAllAsync()).FirstOrDefault(t => t.UserId == user.Id && t.IsOpen);
            if (ticket != null)
            {
                string emailIdStr = email.Id.ToString();
                if (!ticket.Messages.Any(m => m.Id == emailIdStr))
                {
                    ticket.Messages.Add(new Message
                    {
                        Id = emailIdStr,
                        TicketId = ticket.Id,
                        SenderId = user.Id,
                        Content = email.TextBody ?? email.HtmlBody ?? string.Empty,
                        SendedAt = email.MomentCreated ?? DateTime.UtcNow,
                        FilePath = email.Attachments?.FirstOrDefault()?.Filename
                    });
                    await UpdateAsync(ticket);
                }
            }
            return (true, "Email processed successfully");
        }
    }
}

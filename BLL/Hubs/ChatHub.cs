using Domain.DTOs;
using Domain.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace BLL.Hubs
{
    public class ChatHub(ILogger<ChatHub> logger) : Hub
    {
        public async Task JoinChat(string chatRoomName, string userName)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, chatRoomName);
            logger.LogInformation("User {UserName} joined chat {ChatRoomName}", userName, chatRoomName);
            await Clients.OthersInGroup(chatRoomName).SendAsync("UserJoined", $"{userName} joined the chat.");
        }
        public async Task LeaveChat(string chatRoomName, string userName)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, chatRoomName);
            logger.LogInformation("User {UserName} left chat {ChatRoomName}", userName, chatRoomName);
            await Clients.Group(chatRoomName).SendAsync("UserLeft", $"{userName} left the chat.");
        }
    }
}

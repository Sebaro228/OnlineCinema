using BLL.Services;
using Domain.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class TicketController(TicketService ticketService, ILogger<TicketController> logger) : ControllerBase
    {
        [HttpPost("CreateTicket")]
        public async Task<IActionResult> CreateTicket(CreateTicket request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();
            var ticket = await ticketService.CreateTicket(request, userId);
            if (ticket == null)
            {
                logger.LogWarning("Ticket creation rejected: open ticket already exists for user {UserId}", userId);
                return BadRequest("Open ticket already exists");
            }
            logger.LogInformation("Ticket {TicketId} created by user {UserId}", ticket.Id, userId);
            return Ok(ticket);
        }
        [HttpPost("AcceptTicket/{ticketId}")]
        [Authorize(Roles = "SupportAgent")]
        public async Task<IActionResult> AcceptTicket(string ticketId, [FromBody] MessageDto message)
        {
            var agentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (agentId == null) return Unauthorized();
            var res = await ticketService.AcceptTicket(ticketId, agentId, message);
            if (!res.success)
            {
                logger.LogWarning("Failed to accept ticket {TicketId} by agent {AgentId}: {Message}", ticketId, agentId, res.message);
                return BadRequest(res.message);
            }
            logger.LogInformation("Ticket {TicketId} accepted by agent {AgentId}", ticketId, agentId);
            return Ok();
        }
        [HttpPost("Responce/{ticketId}")]
        public async Task<IActionResult> Responce(string ticketId, [FromBody] MessageDto message)
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (id == null) return Unauthorized();
            var res = await ticketService.Responce(ticketId, id, message);
            if (!res.success)
            {
                logger.LogWarning("Failed to respond to ticket {TicketId} by user {UserId}: {Message}", ticketId, id, res.message);
                return BadRequest(res.message);
            }
            logger.LogInformation("Response added to ticket {TicketId} by user {UserId}", ticketId, id);
            return Ok();
        }
        [HttpPost("CloseTicket/{ticketId}")]
        public async Task<IActionResult> CloseTicket(string ticketId)
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (id == null) return Unauthorized();
            var res = await ticketService.CloseTicket(ticketId, id);
            if (!res.success)
            {
                logger.LogWarning("Failed to close ticket {TicketId} by user {UserId}: {Message}", ticketId, id, res.message);
                return BadRequest(res.message);
            }
            logger.LogInformation("Ticket {TicketId} closed by user {UserId}", ticketId, id);
            return Ok();
        }
        [HttpGet("GetOpenedTickets")]
        [Authorize(Roles = "SupportAgent")]
        public async Task<IActionResult> GetOpenedTickets()
        {
            var tickets = await ticketService.GetOpenedTickets();
            return Ok(tickets);
        }
        [HttpGet("GetTicketByUserId")]
        public async Task<IActionResult> GetTicketByUserId()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();
            var ticket = await ticketService.GetTicketByUserId(userId);
            if (ticket == null) return NotFound();
            return Ok(ticket);
        }
        [HttpGet("GetAllTickets")]
        public async Task<IActionResult> GetAllTickets()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();
            var tickets = await ticketService.GetAllTickets(userId);
            return Ok(tickets);
        }
        [AllowAnonymous]
        [HttpPost("HandleEmailReceived")]
        public async Task<IActionResult> HandleEmailReceived([FromBody] ResendWebhookPayload payload)
        {
            var res = await ticketService.HandleEmailReceived(payload);
            if (!res.success)
            {
                logger.LogWarning("Email webhook handling failed: {Message}", res.message);
                return BadRequest(res.message);
            }
            logger.LogInformation("Inbound email webhook processed");
            return Ok();
        }
    }
}

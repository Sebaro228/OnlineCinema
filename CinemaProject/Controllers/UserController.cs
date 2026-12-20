using BLL.Services;
using Domain.Models;
using Domain.Roles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    public class UserController(UserService service, ILogger<UserController> logger) : ControllerBase
    {
        [HttpPost("AddRole")]
        public async Task<IActionResult> AddRole(string id, string role)
        {
            var (success, message) = await service.AddRole(id, role);
            if (!success)
            {
                logger.LogWarning("Failed to add role {Role} to user {UserId}: {Message}", role, id, message);
                return BadRequest(message);
            }
            logger.LogInformation("Role {Role} added to user {UserId}", role, id);
            return Ok();
        }
        [HttpPost("RemoveRole")]
        public async Task<IActionResult> RemoveRole(string id, string role)
        {
            var (success, message) = await service.RemoveRole(id, role);
            if (!success)
            {
                logger.LogWarning("Failed to remove role {Role} from user {UserId}: {Message}", role, id, message);
                return BadRequest(message);
            }
            logger.LogInformation("Role {Role} removed from user {UserId}", role, id);
            return Ok();
        }
        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll()
        {
            var users = await service.GetAllAsync();
            return Ok(users);
        }

        [HttpGet("Get")]
        public async Task<IActionResult> Get(string id)
        {
            var user = await service.GetAsync(id);
            if (user == null) return NotFound();
            return Ok(user);
        }

        [HttpDelete("Delete")]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await service.GetAsync(id);
            if (user is null)
            {
                logger.LogWarning("User {UserId} not found for deletion", id);
                return NotFound();
            }

            await service.DeleteAsync(user);
            logger.LogInformation("User {UserId} deleted", id);
            return Ok();
        }
    }
}

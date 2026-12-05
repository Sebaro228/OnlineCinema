using BLL.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Stripe;
using System.Security.Claims;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PaymentsController : ControllerBase
    {
        private readonly PaymentService _paymentService;
        private readonly UserService _userService;

        public PaymentsController(PaymentService paymentService, UserService userService)
        {
            _paymentService = paymentService;
            _userService = userService;
        }

        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook()
        {
            var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();
            var signature = Request.Headers["Stripe-Signature"];
            try
            {
                await _paymentService.HandleWebhookAsync(json, signature!);
                return Ok();
            }
            catch (StripeException)
            {
                return BadRequest(); 
            }
        }
        [HttpPost("createSession")]
        public async Task<IActionResult> CreateSession()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await _userService.GetAsync(userId);
            var sessionUrl = await _paymentService.CreateSubscriptionCheckoutSession(userId, user.Email, "", user.StripeCustomerId);
            return Ok(sessionUrl);
        }
    }
}

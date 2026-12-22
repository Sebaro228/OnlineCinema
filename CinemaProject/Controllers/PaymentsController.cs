using BLL.Interfaces;
using BLL.Services;
using Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Stripe;
using System.Security.Claims;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PaymentsController : ControllerBase
    {
        private readonly PaymentService _paymentService;
        private readonly UserService _userService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PaymentsController> _logger;
        private readonly ITariffService _tariffService;

        public PaymentsController(PaymentService paymentService, UserService userService, IConfiguration configuration, ILogger<PaymentsController> logger, ITariffService tariffService)
        {
            _paymentService = paymentService;
            _userService = userService;
            _configuration = configuration;
            _logger = logger;
            _tariffService = tariffService;     
        }

        [HttpPost("webhook")]
        [AllowAnonymous]
        public async Task<IActionResult> Webhook()
        {
            var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();
            var signature = Request.Headers["Stripe-Signature"];
            try
            {
                var result = await _paymentService.HandleWebhookAsync(json, signature!);
                if (result != null) return Ok(result);
                return Ok();
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe webhook signature or payload validation failed");
                return BadRequest(); 
            }
        }
        [HttpPost("createSession")]
        public async Task<IActionResult> CreateSession(string level)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await _userService.GetAsync(userId);
            var tariffs = await _tariffService.GetAllAsync();
            var tariff = tariffs.FirstOrDefault(t => t.Title == level);
            var priceId = tariff?.Id;
            if (user?.Subscription?.Tariff?.Title == null || user?.Subscription?.Tariff?.Title != level)
            {
                var result = await _paymentService.UpgradeSubscriptionAsync(user.Subscription.Id, priceId);
                return Ok(result);
            }
            var sessionUrl = await _paymentService.CreateSubscriptionCheckoutSession(userId, user.Email, priceId, level, user.StripeCustomerId);
            return Ok(sessionUrl);
        }
        [HttpPost("createCustomerPortalSession")]
        public async Task<IActionResult> CreateCustomerPortalSession()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await _userService.GetAsync(userId);
            var sessionUrl = await _paymentService.CreateCustomerPortalSessionAsync(user.StripeCustomerId);
            return Ok(sessionUrl);
        }
    }
}

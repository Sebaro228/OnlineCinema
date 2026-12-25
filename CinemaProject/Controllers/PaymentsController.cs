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
            var tariff = await _tariffService.FirstOrDefaultAsync(t => t.Title == level);
            if (tariff == null) return NotFound($"Tariff '{level}' not found");
            if (tariff.Price >= user?.Subscription?.Tariff?.Price)
            {
                var res = await _paymentService.UpgradeSubscriptionAsync(user.Subscription.Id, tariff.Id);
                return Ok(res);
            }
            var sessionUrl = await _paymentService.CreateSubscriptionCheckoutSession(userId, user.Email, tariff.Id, level, user.StripeCustomerId);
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
        [HttpGet("upgradePrice")]
        public async Task<IActionResult> GetUpgradePrice(string level)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await _userService.GetAsync(userId);
            if (user?.Subscription == null || string.IsNullOrEmpty(user.Subscription.Id) || user.Subscription.Tariff?.Title == "Free")
                return BadRequest("User does not have an active paid subscription");

            var tariff = await _tariffService.FirstOrDefaultAsync(t => t.Title == level);
            if (tariff == null) return NotFound($"Tariff '{level}' not found");

            var (amount, error) = await _paymentService.GetUpgradePriceAsync(user.Subscription.Id, tariff.Id);
            if (error != null) return BadRequest(error);

            return Ok(amount);
        }
    }
}

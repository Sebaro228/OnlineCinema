using BLL.Interfaces;
using Domain.DTOs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Stripe;
using Stripe.Checkout;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domain.Enums;
namespace BLL.Services
{
    public class PaymentService
    {
        readonly string _webhookSecret;
        readonly StripeClient _stripeClient;
        readonly UserService _userService;
        readonly ISubscriptionService _subscriptionService;
        readonly ILogger<PaymentService> _logger;
        public PaymentService(IConfiguration configuration, UserService userService, ISubscriptionService subscriptionService, ILogger<PaymentService> logger)
        {
            _webhookSecret = configuration["Stripe:WebhookSecret"];
            var secretKey = configuration["Stripe:SecretKey"];
            _stripeClient = new StripeClient(secretKey);
            _userService = userService;
            _subscriptionService = subscriptionService;
            _logger = logger;
        }
        public async Task<string> CreateSubscriptionCheckoutSession(string userId, string userEmail, string priceId, SubscriptionLevel level, string? existingStripeCustomerId = null)
        {
            var user = await _userService.GetAsync(userId);
            if (user?.Subscription?.Level >= level) return "You already have this subscription or higher";
            var options = new SessionCreateOptions
            {
                Mode = "subscription",
                SuccessUrl = "https://cinema-frontend-black.vercel.app/subscription/success?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl = "https://cinema-frontend-black.vercel.app/subscription/cancel",
                ClientReferenceId = userId,
                Metadata = new Dictionary<string, string>
                {
                    { "subscriptionLevel", level.ToString() }
                },
                LineItems = new List<SessionLineItemOptions>
                {
                    new SessionLineItemOptions
                    {
                        Price = priceId,
                        Quantity = 1
                    }
                }
            };
            if (!string.IsNullOrEmpty(existingStripeCustomerId)) options.Customer = existingStripeCustomerId;
            else options.CustomerEmail = userEmail;

            var service = new SessionService(_stripeClient);
            Session session = await service.CreateAsync(options);
            return session.Url;
        }
        public async Task<string> UpgradeSubscriptionAsync(string stripeSubscriptionId, string priceId)
        {
            try
            {
                var systemSubscriptionService = new Stripe.SubscriptionService(_stripeClient);
                Subscription currentSubscription = await systemSubscriptionService.GetAsync(stripeSubscriptionId);
                string currentItemId = currentSubscription.Items.Data[0].Id;
                var updateOptions = new SubscriptionUpdateOptions
                {
                    Items = new List<SubscriptionItemOptions>
                    {
                        new SubscriptionItemOptions
                        {
                            Id = currentItemId,
                            Price = priceId
                        }
                    },
                    ProrationBehavior = "always_invoice"
                };
                await systemSubscriptionService.UpdateAsync(stripeSubscriptionId, updateOptions);
                var user = (await _userService.GetAllAsync()).FirstOrDefault(u => u.StripeCustomerId == currentSubscription.CustomerId);
                await _subscriptionService.UpgradeSubscriptionAsync(user);
                return "Subscription upgraded successfully";
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe subscription upgrade failed for {SubscriptionId}", stripeSubscriptionId);
                return $"{ex.Message}";
            }
        }
        public async Task<string> CreateCustomerPortalSessionAsync(string stripeCustomerId)
        {
            var options = new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = stripeCustomerId,
                ReturnUrl = "https://cinema-frontend-black.vercel.app"
            };

            var service = new Stripe.BillingPortal.SessionService(_stripeClient);
            var session = await service.CreateAsync(options);

            return session.Url;
        }
        public async Task<string?> HandleWebhookAsync(string jsonPayload, string stripeSignatureHeader)
        {
            Event stripeEvent = EventUtility.ConstructEvent(
                jsonPayload,
                stripeSignatureHeader,
                _webhookSecret
            );

            _logger.LogInformation("Processing Stripe webhook event {EventType} ({EventId})", stripeEvent.Type, stripeEvent.Id);

            switch (stripeEvent.Type)
            {
                case EventTypes.CheckoutSessionCompleted:
                    var session = stripeEvent.Data.Object as Session;
                    if (session != null)
                    {
                        var level = session.Metadata != null &&
                                    session.Metadata.TryGetValue("subscriptionLevel", out var levelStr) &&
                                    levelStr == "Pro"
                            ? Domain.Enums.SubscriptionLevel.Pro
                            : Domain.Enums.SubscriptionLevel.Standart;

                        var request = new AddSubscriptionRequest
                        {
                            CustomerId = session.CustomerId,
                            SubscriptionId = session.SubscriptionId,
                            Level = level
                        };
                        string userId = session.ClientReferenceId;
                        var user = await _userService.GetAsync(userId);
                        await _subscriptionService.AddSubscriptionAsync(user, request);
                    }
                    break;

                case EventTypes.InvoicePaid:
                    var invoice = stripeEvent.Data.Object as Invoice;
                    var subId = invoice?.Parent?.SubscriptionDetails?.SubscriptionId;
                    if (invoice != null && subId != null)
                    {
                        var users = await _userService.GetAllAsync();
                        var user = users.FirstOrDefault(u => u.StripeCustomerId == invoice.CustomerId);
                        if (user != null) await _subscriptionService.ExtendSubscriptionAsync(user);
                    }
                    break;

                case EventTypes.InvoicePaymentFailed:
                    var failedInvoice = stripeEvent.Data.Object as Invoice;
                    if (failedInvoice != null)
                    {
                        _logger.LogWarning("Stripe invoice payment failed for customer {CustomerId}", failedInvoice.CustomerId);
                        return "Payment failed, please try again later";
                    }
                    break;

                case EventTypes.CustomerSubscriptionDeleted:
                    var subscription = stripeEvent.Data.Object as Subscription;
                    if (subscription != null)
                    {
                        var users = await _userService.GetAllAsync();
                        var user = users.FirstOrDefault(u => u.StripeCustomerId == subscription.CustomerId);
                        if (user != null) await _subscriptionService.RemoveSubscriptionAsync(user);
                    }
                    break;
            }
            return null;
        }
    }
}

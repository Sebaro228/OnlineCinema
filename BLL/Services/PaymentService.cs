using Domain.DTOs;
using Microsoft.Extensions.Configuration;
using Stripe;
using Stripe.Checkout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class PaymentService
    {
        readonly string _webhookSecret;
        readonly UserService _userService;
        readonly SubscriptionService _subscriptionService;
        public PaymentService(IConfiguration configuration, UserService userService, SubscriptionService subscriptionService)
        {
            _webhookSecret = configuration["Stripe:WebhookSecret"];
            _userService = userService;
            _subscriptionService = subscriptionService;
        }
        public async Task<string> CreateSubscriptionCheckoutSession(string userId, string userEmail, string priceId, string? existingStripeCustomerId = null)
        {
            var options = new SessionCreateOptions
            {
                Mode = "subscription",
                SuccessUrl = "https://cinema-frontend-black.vercel.app",
                CancelUrl = "https://cinema-frontend-black.vercel.app",
                ClientReferenceId = userId,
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

            var service = new SessionService();
            Session session = await service.CreateAsync(options);
            return session.Url;
        }
        public async Task<string> CreateCustomerPortalSessionAsync(string stripeCustomerId)
        {
            var options = new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = stripeCustomerId,
                ReturnUrl = "https://cinema-frontend-black.vercel.app"
            };

            var service = new Stripe.BillingPortal.SessionService();
            var session = await service.CreateAsync(options);

            return session.Url;
        }
        public async Task HandleWebhookAsync(string jsonPayload, string stripeSignatureHeader)
        {
            Event stripeEvent = EventUtility.ConstructEvent(
                jsonPayload,
                stripeSignatureHeader,
                _webhookSecret
            );

            switch (stripeEvent.Type)
            {
                case EventTypes.CheckoutSessionCompleted:
                    var session = stripeEvent.Data.Object as Session;
                    if (session != null)
                    {
                        var request = new AddSubscriptionRequest
                        {
                            CustomerId = session.CustomerId,
                            SubscriptionId = session.SubscriptionId,
                            Level = session.Metadata["subscriptionLevel"] == "Pro" ? Domain.Enums.SubscriptionLevel.Pro : Domain.Enums.SubscriptionLevel.Standart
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
                        // Знайти користувача за invoice.CustomerId і продовжити термін дії підписки
                    }
                    break;

                case EventTypes.InvoicePaymentFailed:
                    var failedInvoice = stripeEvent.Data.Object as Invoice;
                    if (failedInvoice != null)
                    {
                        // Позначити підписку як проблемну (PastDue) та надіслати лист користувачу
                    }
                    break;

                case EventTypes.CustomerSubscriptionDeleted:
                    var subscription = stripeEvent.Data.Object as Subscription;
                    if (subscription != null)
                    {
                        // Знайти користувача за subscription.CustomerId і забрати платний доступ
                    }
                    break;
            }
        }
    }
}

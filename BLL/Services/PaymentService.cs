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
        public PaymentService(IConfiguration configuration)
        {
            _webhookSecret = configuration["Stripe:WebhookSecret"];
        }
        public async Task<string> CreateSubscriptionCheckoutSession(string userId, string userEmail, string priceId, string? existingStripeCustomerId = null)
        {
            var options = new SessionCreateOptions
            {
                Mode = "subscription",
                SuccessUrl = "https://cinema-frontend-black.vercel.app{CHECKOUT_SESSION_ID}",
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
    }
}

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
using Domain.Models;
namespace BLL.Services
{
    public class PaymentService
    {
        readonly string _webhookSecret;
        readonly StripeClient _stripeClient;
        readonly UserService _userService;
        readonly ISubscriptionService _subscriptionService;
        readonly ITariffService _tariffService;
        readonly ILogger<PaymentService> _logger;
        public PaymentService(IConfiguration configuration, UserService userService, ISubscriptionService subscriptionService, ITariffService tariffService, ILogger<PaymentService> logger)
        {
            _webhookSecret = configuration["Stripe:WebhookSecret"];
            var secretKey = configuration["Stripe:SecretKey"];
            _stripeClient = new StripeClient(secretKey);
            _userService = userService;
            _subscriptionService = subscriptionService;
            _tariffService = tariffService;
            _logger = logger;
        }
        public async Task<string> CreateSubscriptionCheckoutSession(string userId, string userEmail, string priceId, string level, string? existingStripeCustomerId = null)
        {
            var user = await _userService.GetAsync(userId);
            if (user?.Subscription?.Tariff?.Title == level || user?.Subscription?.Tariff?.Title == "Free") return "You already have this subscription or higher";
            var options = new SessionCreateOptions
            {
                Mode = "subscription",
                SuccessUrl = "https://cinema-frontend-black.vercel.app/subscription/success?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl = "https://cinema-frontend-black.vercel.app/subscription/cancel",
                ClientReferenceId = userId,
                Metadata = new Dictionary<string, string>
                {
                    { "subscriptionLevel", level }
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
                var currentSubscription = await systemSubscriptionService.GetAsync(stripeSubscriptionId);
                var currentItem = currentSubscription.Items.Data[0];

                var priceService = new PriceService(_stripeClient);
                var newPrice = await priceService.GetAsync(priceId);
                var currentAmount = currentItem.Price?.UnitAmount ?? 0;
                var newAmount = newPrice.UnitAmount ?? 0;

                if (newAmount <= currentAmount)
                {
                    return "New subscription must be more expensive than the current one";
                }

                string currentItemId = currentItem.Id;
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
                await _subscriptionService.UpgradeSubscriptionAsync(user, priceId);
                return "Subscription upgraded successfully";
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe subscription upgrade failed for {SubscriptionId}", stripeSubscriptionId);
                return $"{ex.Message}";
            }
        }
        public async Task<(double? amount, string? error)> GetUpgradePriceAsync(string stripeSubscriptionId, string priceId)
        {
            try
            {
                var systemSubscriptionService = new Stripe.SubscriptionService(_stripeClient);
                var currentSubscription = await systemSubscriptionService.GetAsync(stripeSubscriptionId);
                var currentItem = currentSubscription.Items.Data[0];

                var priceService = new PriceService(_stripeClient);
                var newPrice = await priceService.GetAsync(priceId);
                var currentAmount = currentItem.Price?.UnitAmount ?? 0;
                var newAmount = newPrice.UnitAmount ?? 0;

                if (newAmount <= currentAmount)
                {
                    return (null, "New subscription must be more expensive than the current one");
                }

                var invoiceService = new InvoiceService(_stripeClient);
                var previewInvoice = await invoiceService.CreatePreviewAsync(new InvoiceCreatePreviewOptions
                {
                    Customer = currentSubscription.CustomerId,
                    Subscription = stripeSubscriptionId,
                    SubscriptionDetails = new InvoiceSubscriptionDetailsOptions
                    {
                        ProrationBehavior = "always_invoice",
                        ProrationDate = DateTime.UtcNow,
                        Items = new List<InvoiceSubscriptionDetailsItemOptions>
                        {
                            new InvoiceSubscriptionDetailsItemOptions
                            {
                                Id = currentItem.Id,
                                Price = priceId
                            }
                        }
                    }
                });

                return (previewInvoice.AmountDue / 100.0, null);
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe upgrade price preview failed for {SubscriptionId}", stripeSubscriptionId);
                return (null, ex.Message);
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
                            ? "Pro"
                            : "Standart";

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
                    var subscription = stripeEvent.Data.Object as Stripe.Subscription;
                    if (subscription != null)
                    {
                        var users = await _userService.GetAllAsync();
                        var user = users.FirstOrDefault(u => u.StripeCustomerId == subscription.CustomerId);
                        if (user != null) await _subscriptionService.RemoveSubscriptionAsync(user);
                    }
                    break;

                case EventTypes.ProductCreated:
                    var createdProduct = stripeEvent.Data.Object as Product;
                    if (createdProduct != null)
                    {
                        await CreateTariffFromStripeAsync(createdProduct);
                    }
                    break;

                case EventTypes.PriceCreated:
                    var createdPrice = stripeEvent.Data.Object as Price;
                    if (createdPrice != null && createdPrice.Active && !string.IsNullOrEmpty(createdPrice.ProductId))
                    {
                        var productService = new ProductService(_stripeClient);
                        var product = await productService.GetAsync(createdPrice.ProductId);
                        if (product != null)
                        {
                            await CreateTariffFromStripeAsync(product, createdPrice);
                        }
                    }
                    break;

                case EventTypes.ProductUpdated:
                    var updatedProduct = stripeEvent.Data.Object as Product;
                    if (updatedProduct != null && !updatedProduct.Active)
                    {
                        await DeleteTariffByProductAsync(updatedProduct, lookupPrices: true);
                    }
                    break;

                case EventTypes.ProductDeleted:
                    var deletedProduct = stripeEvent.Data.Object as Product;
                    if (deletedProduct != null)
                    {
                        await DeleteTariffByProductAsync(deletedProduct, lookupPrices: false);
                    }
                    break;
            }
            return null;
        }

        private async Task CreateTariffFromStripeAsync(Product product, Price? knownPrice = null)
        {
            if (!product.Active) return;

            var price = knownPrice;
            if (price == null)
            {
                var priceService = new PriceService(_stripeClient);
                if (!string.IsNullOrEmpty(product.DefaultPriceId))
                {
                    price = await priceService.GetAsync(product.DefaultPriceId);
                }
                else
                {
                    var prices = await priceService.ListAsync(new PriceListOptions
                    {
                        Product = product.Id,
                        Active = true,
                        Limit = 1
                    });
                    price = prices.Data.FirstOrDefault();
                }
            }

            if (price == null || !price.Active || price.UnitAmount == null) return;

            if (await _tariffService.GetAsync(price.Id) != null) return;
            if (await _tariffService.AnyAsync(t => t.Title == product.Name)) return;

            var tariff = new Tariff
            {
                Id = price.Id,
                Title = product.Name ?? string.Empty,
                Description = product.Description ?? string.Empty,
                Price = price.UnitAmount.Value / 100.0
            };

            await _tariffService.CreateAsync(tariff);
        }

        private async Task DeleteTariffByProductAsync(Product product, bool lookupPrices)
        {
            var deletedAny = false;

            if (lookupPrices)
            {
                var priceService = new PriceService(_stripeClient);
                var prices = await priceService.ListAsync(new PriceListOptions { Product = product.Id });
                foreach (var price in prices.Data)
                {
                    var tariff = await _tariffService.GetAsync(price.Id);
                    if (tariff != null)
                    {
                        await _tariffService.DeleteAsync(tariff);
                        deletedAny = true;
                    }
                }
            }

            if (!deletedAny && !string.IsNullOrEmpty(product.Name))
            {
                var tariffByTitle = await _tariffService.FirstOrDefaultAsync(t => t.Title == product.Name);
                if (tariffByTitle != null)
                {
                    await _tariffService.DeleteAsync(tariffByTitle);
                }
            }
        }
    }
}

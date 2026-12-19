using BLL.Interfaces;
using DAL.Interfaces;
using Domain.DTOs;
using Domain.Enums;
using Domain.Models;
using Microsoft.AspNetCore.Identity;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Subscription = Domain.Models.Subscription;

namespace BLL.Services
{
    public class SubscriptionService : ISubscriptionService
    {
        readonly IRepository<Subscription> _repository;
        readonly UserManager<User> _userManager;
        readonly TariffService _tariffService;
        public SubscriptionService(IRepository<Subscription> repository, UserManager<User> userManager, TariffService tariffService)
        {
            _repository = repository;
            _userManager = userManager;
            _tariffService = tariffService;
        }
        public async Task<string?> GetSubscriptionLevelAsync(User u)
        => await Task.FromResult(u.Subscription?.Tariff.Title);
        public async Task<Subscription?> AddSubscriptionAsync(User u, AddSubscriptionRequest request)
        {
            u.StripeCustomerId = request.CustomerId;
            var tariffs = await _tariffService.GetAllAsync();
            var tariff = tariffs.FirstOrDefault(t => t.Title == request.Level);
            var subscription = new Subscription
            {
                Id = request.SubscriptionId,
                UserId = u.Id,
                User = u,
                Tariff = tariff,
                ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            };
            await _userManager.UpdateAsync(u);
            await _repository.CreateAsync(subscription);
            await _repository.SaveChangeAsync();
            return subscription;
        }
        public async Task<(bool success, string error)> ExtendSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Tariff.Title == "Free") return (false, "User does not have an active subscription");
            u.Subscription.ExpiryDate = u.Subscription.ExpiryDate.AddMonths(1);
            _repository.Update(u.Subscription);
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
        public async Task<(bool success, string error)> RemoveSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Tariff.Title == "Free") return (false, "User does not have an active subscription");
            await _repository.DeleteAsync(u.Subscription);
            u.Subscription = null;
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
        public async Task<(bool success, string error)> UpgradeSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Tariff.Title == "Free") return (false, "User does not have an active subscription");
            if (u.Subscription.Tariff.Title == "Pro") return (false, "User already has the highest subscription level");
            u.Subscription.Tariff.Title = "Pro";
            _repository.Update(u.Subscription);
            await _repository.SaveChangeAsync();
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
        public async Task<(bool success, string error)> DowngradeSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Tariff.Title == "Free") return (false, "User does not have an active subscription");
            if (u.Subscription.Tariff.Title == "Standart") return (false, "User already has the lowest subscription level");
            u.Subscription.Tariff.Title = "Standart";
            _repository.Update(u.Subscription);
            await _repository.SaveChangeAsync();
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
    }
}

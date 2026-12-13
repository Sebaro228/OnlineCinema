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
        public SubscriptionService(IRepository<Subscription> repository, UserManager<User> userManager)
        {
            _repository = repository;
            _userManager = userManager;
        }
        public async Task<SubscriptionLevel> GetSubscriptionLevelAsync(User u)
        => await Task.FromResult(u.Subscription?.Level ?? SubscriptionLevel.Free);
        public async Task<Subscription?> AddSubscriptionAsync(User u, AddSubscriptionRequest request)
        {
            u.StripeCustomerId = request.CustomerId;
            var subscription = new Subscription
            {
                Id = request.SubscriptionId,
                UserId = u.Id,
                User = u,
                Level = request.Level,
                ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1))
            };
            await _userManager.UpdateAsync(u);
            await _repository.CreateAsync(subscription);
            await _repository.SaveChangeAsync();
            return subscription;
        }
        public async Task<(bool success, string error)> ExtendSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Level == SubscriptionLevel.Free) return (false, "User does not have an active subscription");
            u.Subscription.ExpiryDate = u.Subscription.ExpiryDate.AddMonths(1);
            _repository.Update(u.Subscription);
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
        public async Task<(bool success, string error)> RemoveSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Level == SubscriptionLevel.Free) return (false, "User does not have an active subscription");
            await _repository.DeleteAsync(u.Subscription);
            u.Subscription = null;
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
        public async Task<(bool success, string error)> UpgradeSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Level == SubscriptionLevel.Free) return (false, "User does not have an active subscription");
            if (u.Subscription.Level == SubscriptionLevel.Pro) return (false, "User already has the highest subscription level");
            u.Subscription.Level = SubscriptionLevel.Pro;
            _repository.Update(u.Subscription);
            await _repository.SaveChangeAsync();
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
        public async Task<(bool success, string error)> DowngradeSubscriptionAsync(User u)
        {
            if (u.Subscription == null || u.Subscription.Level == SubscriptionLevel.Free) return (false, "User does not have an active subscription");
            if (u.Subscription.Level == SubscriptionLevel.Standart) return (false, "User already has the lowest subscription level");
            u.Subscription.Level = SubscriptionLevel.Standart;
            _repository.Update(u.Subscription);
            await _repository.SaveChangeAsync();
            await _userManager.UpdateAsync(u);
            return (true, string.Empty);
        }
    }
}

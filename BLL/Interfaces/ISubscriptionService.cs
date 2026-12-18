using Domain.DTOs;
using Domain.Enums;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Interfaces
{
    public interface ISubscriptionService
    {
        public Task<SubscriptionLevel> GetSubscriptionLevelAsync(User u);
        public Task<Subscription?> AddSubscriptionAsync(User u, AddSubscriptionRequest request);
        public Task<(bool success, string error)> ExtendSubscriptionAsync(User u);
        public Task<(bool success, string error)> RemoveSubscriptionAsync(User u);
        public Task<(bool success, string error)> UpgradeSubscriptionAsync(User u);
        public Task<(bool success, string error)> DowngradeSubscriptionAsync(User u);
    }
}

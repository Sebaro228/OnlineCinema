using BLL.Interfaces;
using Domain.Enums;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class SubscriptionService : ISubscriptionService
    {
        public SubscriptionLevel GetSubscriptionLevel(User u)
        => u.Subscription?.Level ?? SubscriptionLevel.Free;
    }
}

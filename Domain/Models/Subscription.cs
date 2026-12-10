using Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Models
{
    public class Subscription
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public SubscriptionLevel Level { get; set; } = SubscriptionLevel.Free;
        public DateOnly ExpiryDate { get; set; }

        public string UserId = string.Empty;
        public User User = null!;
    }
}

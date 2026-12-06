using Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.DTOs
{
    public class AddSubscriptionRequest
    {
        public SubscriptionLevel Level { get; set; }
        public string CustomerId { get; set; }
        public string SubscriptionId { get; set; }
    }
}

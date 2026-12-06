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
    }
}

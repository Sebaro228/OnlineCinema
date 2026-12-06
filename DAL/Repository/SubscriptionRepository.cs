using DAL.Context;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DAL.Repository
{
    public class SubscriptionRepository : Repository<Subscription>
    {
        public SubscriptionRepository(CinemaContext context) : base(context) { }
    }
}

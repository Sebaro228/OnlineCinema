using DAL.Context;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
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
        public override async Task<Subscription?> GetAsync(string id)
            => await _context.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Tariff)
            .FirstOrDefaultAsync(s => string.Equals(s.Id, id));
        public override async Task<IEnumerable<Subscription>> GetAllAsync()
            => await _context.Subscriptions
            .Include(s => s.User)
            .Include(s => s.Tariff)
            .ToListAsync();
    }
}

using DAL.Context;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DAL.Repository
{
    public class TariffRepository : Repository<Tariff>
    {
        public TariffRepository(CinemaContext context) : base(context) { } 
    }
}

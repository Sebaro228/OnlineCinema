using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Interfaces
{
    public interface ITariffService
    {
        public Task<Tariff?> AddTariff(Tariff tariff);
        public Task<bool> RemoveTariff(string id);
    }
}

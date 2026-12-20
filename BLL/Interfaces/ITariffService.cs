using Domain.DTOs;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Interfaces
{
    public interface ITariffService : IService<Tariff>
    {
        public Task<(Tariff? tariff, string message)> AddTariff(AddTariffDto tariffDto);
        public Task<bool> RemoveTariff(string id);
    }
}

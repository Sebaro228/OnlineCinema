using BLL.Interfaces;
using DAL.Interfaces;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class TariffService : Service<Tariff>, ITariffService
    {
        readonly IRepository<Tariff> _repository;
        public TariffService(IRepository<Tariff> repository) : base(repository)
        {
            _repository = repository;
        }
        public async Task<Tariff?> AddTariff(Tariff tariff)
        {
            await _repository.CreateAsync(tariff);
            await _repository.SaveChangeAsync();
            return tariff;
        }
        public async Task<bool> RemoveTariff(string id)
        {
            var tariff = await _repository.GetAsync(id);
            if (tariff == null) return false;
            await _repository.DeleteAsync(tariff);
            await _repository.SaveChangeAsync();
            return true;
        }
    }
}

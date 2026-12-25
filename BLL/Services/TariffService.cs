using AutoMapper;
using BLL.Interfaces;
using DAL.Interfaces;
using Domain.DTOs;
using Domain.Models;
using Microsoft.Extensions.Configuration;
using Stripe;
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
        readonly IMapper _mapper;
        readonly StripeClient _stripeClient;
        public TariffService(IRepository<Tariff> repository, IMapper mapper, IConfiguration configuration) : base(repository)
        {
            _repository = repository;
            _mapper = mapper;
            _stripeClient = new StripeClient(configuration["Stripe:SecretKey"]);
        }
        public async Task<(Tariff? tariff, string message)> AddTariff(AddTariffDto tariffDto)
        {
            var tariffs = await _repository.GetAllAsync();
            var existingTariff = tariffs.FirstOrDefault(t => t.Title == tariffDto.Title);
            if (existingTariff != null || tariffDto.Title == "Free") return (null, "Tariff with this title already exists");
            existingTariff = tariffs.FirstOrDefault(t => t.Price == tariffDto.Price);
            if (existingTariff != null) return (null, "Tariff with this price already exists");

            var productService = new ProductService(_stripeClient);
            var product = await productService.CreateAsync(new ProductCreateOptions
            {
                Name = tariffDto.Title,
                Description = tariffDto.Description,
                Active = true
            });

            var priceService = new PriceService(_stripeClient);
            var price = await priceService.CreateAsync(new PriceCreateOptions
            {
                Product = product.Id,
                UnitAmount = (long)Math.Round(tariffDto.Price * 100, MidpointRounding.AwayFromZero),
                Currency = "usd",
                Recurring = new PriceRecurringOptions
                {
                    Interval = "month"
                }
            });

            var tariff = _mapper.Map<Tariff>(tariffDto);
            tariff.Id = price.Id;

            await _repository.CreateAsync(tariff);
            await _repository.SaveChangeAsync();
            return (tariff, "Tariff created successfully");
        }
        public async Task<bool> RemoveTariff(string id)
        {
            var tariff = await _repository.GetAsync(id);
            if (tariff == null) return false;

            var priceService = new PriceService(_stripeClient);
            var price = await priceService.GetAsync(id);
            if (!string.IsNullOrEmpty(price?.ProductId))
            {
                var productService = new ProductService(_stripeClient);
                await productService.UpdateAsync(price.ProductId, new ProductUpdateOptions { Active = false });
            }

            await _repository.DeleteAsync(tariff);
            await _repository.SaveChangeAsync();
            return true;
        }
    
    }
}

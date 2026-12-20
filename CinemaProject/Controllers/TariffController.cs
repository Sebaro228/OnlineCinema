using BLL.Interfaces;
using Domain.DTOs;
using Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TariffController : ControllerBase
    {
        readonly ITariffService _tariffService;
        public TariffController(ITariffService tariffService)
        {
            _tariffService = tariffService;
        }
        [HttpGet("GetAllTariffs")]
        public async Task<IActionResult> GetAllTariffs()
        {
            var tariffs = await _tariffService.GetAllAsync();
            return Ok(tariffs);
        }
        [HttpGet("GetTariff/{id}")]
        public async Task<IActionResult> GetTariff(string id)
        {
            var tariff = await _tariffService.GetAsync(id);
            if (tariff == null) return NotFound();
            return Ok(tariff);
        }
        [Authorize(Roles = "SubscriptionManager")]
        [HttpPost("CreateTariff")]
        public async Task<IActionResult> CreateTariff(AddTariffDto tariff)
        {
            var createdTariff = await _tariffService.AddTariff(tariff);
            if (createdTariff.tariff == null) return BadRequest(createdTariff.message);
            return Ok(createdTariff.tariff);
        }
        [Authorize(Roles = "SubscriptionManager")]
        [HttpDelete("DeleteTariff/{id}")]
        public async Task<IActionResult> DeleteTariff(string id)
        {
            var res = await _tariffService.RemoveTariff(id);
            if (!res) return NotFound();
            return Ok();
        }
    }
}

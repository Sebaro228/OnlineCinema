using AutoMapper;
using BLL.Interfaces;
using BLL.Services;
using Domain.DTOs;
using Domain.Enums;
using Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CinemaProject.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FilmController : ControllerBase
    {
        private readonly IFilmService _service;
        private readonly IMapper _mapper;
        private readonly ILogger<FilmController> _logger;
        private readonly ITariffService _tariffService;

        public FilmController(IFilmService service, IMapper mapper, 
            ILogger<FilmController> logger, ITariffService tariffService)
        {
            _service = service;
            _mapper = mapper;
            _logger = logger;
            _tariffService = tariffService;
        }

        [HttpPost("Create")]
        [Authorize(Roles = "ContentManager")]
        public async Task<IActionResult> CreateFilm([FromBody] FilmDto dto)
        {
            if (dto is null)
                return BadRequest("The film data cannot be null");

            if (string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("A title cannot be empty");

            if (dto.Title.Length > 250)
                return BadRequest("A title cannot exceed 250 characters");

            if (string.IsNullOrWhiteSpace(dto.Description))
                return BadRequest("A description cannot be empty");

            if (dto.Year < 1880 || dto.Year > DateTime.UtcNow.Year)
                return BadRequest("Invalid release year");

            //if (!Enum.IsDefined(
            //    typeof(SubscriptionLevel), dto.RequiredSubscription))
            //    return BadRequest("Invalid subscription level");

            if (string.IsNullOrWhiteSpace(dto.RequiredTariffId))
                dto.RequiredTariffId = null;
            else if (!await _tariffService.AnyAsync(t => t.Id == dto.RequiredTariffId))
                return BadRequest("Invalid tariff id");

            if (!double.IsFinite(dto.Rating) ||
                dto.Rating < 0 || dto.Rating > 10)
                return BadRequest("Rating must be between 0 and 10");

            if (string.IsNullOrWhiteSpace(dto.Genre))
                return BadRequest("A genre cannot be empty");

            if (string.IsNullOrWhiteSpace(dto.Country))
                return BadRequest("A country cannot be empty");

            Film f = _mapper.Map<Film>(dto);

            await _service.CreateAsync(f);
            _logger.LogInformation("Film {FilmId} ({Title}) created", f.Id, f.Title);

            return Ok(f);
        }

        [HttpDelete("Delete")]
        [Authorize(Roles = "ContentManager")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("A film id can not be empty");

            Film? f = await _service.GetAsync(id);
            if (f is null)
            {
                _logger.LogWarning("Film {FilmId} not found for deletion", id);
                return NotFound();
            }

            await _service.DeleteAsync(f);
            _logger.LogInformation("Film {FilmId} deleted", id);
            return Ok("Deleted");
        }

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _service.GetAllAsync());
        }

        [HttpGet("Get")]
        public async Task<IActionResult> Get(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("A film id can not be empty");

            Film? f = await _service.GetAsync(id);
            if (f is null)
                return NotFound();
            return Ok(f);
        }

        [Authorize(Roles = "ContentManager")]
        [HttpPut("Update")]
        public async Task<IActionResult> Update(
            string id, [FromBody] FilmUpdateDto dto)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("A film id cannot be empty");

            if (dto is null)
                return BadRequest("The film data cannot be null");

            if (dto.Title is null &&
                dto.Description is null &&
                dto.Year is null &&
                dto.RequiredTariffId is not null && string.IsNullOrEmpty(dto.RequiredTariffId) &&
                dto.Rating is null &&
                dto.Genre is null &&
                dto.Country is null)
                return BadRequest("At least one field must be provided");

            if (dto.Title is not null &&
                (string.IsNullOrWhiteSpace(dto.Title) ||
                 dto.Title.Length > 250))
                return BadRequest("Invalid title");

            if (dto.Description is not null &&
                string.IsNullOrWhiteSpace(dto.Description))
                return BadRequest("A description cannot be empty");

            if (dto.Year.HasValue &&
                (dto.Year.Value < 1880 ||
                 dto.Year.Value > DateTime.UtcNow.Year))
                return BadRequest("Invalid release year");

            if (dto.RequiredTariffId is not null &&
                !string.IsNullOrEmpty(dto.RequiredTariffId) &&
                !await _tariffService.AnyAsync(t => string.Equals(t.Id, dto.RequiredTariffId)))
                return BadRequest("Invalid subscription level");

            if (dto.Rating.HasValue &&
                (!double.IsFinite(dto.Rating.Value) ||
                 dto.Rating.Value < 0 ||
                 dto.Rating.Value > 10))
                return BadRequest("Rating must be between 0 and 10");

            if (dto.Genre is not null &&
                string.IsNullOrWhiteSpace(dto.Genre))
                return BadRequest("A genre cannot be empty");

            if (dto.Country is not null &&
                string.IsNullOrWhiteSpace(dto.Country))
                return BadRequest("A country cannot be empty");

            Film? f = await _service.GetAsync(id);

            if (f is null)
                return NotFound();

            f.Title = dto.Title ?? f.Title;
            f.Description = dto.Description ?? f.Description;
            f.Year = dto.Year ?? f.Year;
            f.Rating = dto.Rating ?? f.Rating;
            f.Genre = dto.Genre ?? f.Genre;
            f.Country = dto.Country ?? f.Country;
            f.RequiredTariffId = 
                dto.RequiredTariffId is not null && string.IsNullOrEmpty(dto.RequiredTariffId) ? 
                f.RequiredTariffId : dto.RequiredTariffId;

            //if (dto.RequiredSubscription.HasValue)
            //    f.RequiredSubscription =
            //        (SubscriptionLevel)dto.RequiredSubscription.Value;

            await _service.UpdateAsync(f);
            _logger.LogInformation("Film {FilmId} updated", f.Id);

            return Ok(f);
        }
    }
}

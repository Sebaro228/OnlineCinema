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
    [Authorize]
    public class TimecodeController : ControllerBase
    {
        private IFilmTimecodeService _timecodeService;
        private IFilmService _filmService;
        private ICurrentUserService _currentUserService;

        public TimecodeController(
            IFilmTimecodeService timecodeService,
            IFilmService filmService,
            ICurrentUserService currentUserService
        )
        {
            _timecodeService = timecodeService;
            _filmService = filmService;
            _currentUserService = currentUserService;
        }

        [HttpGet]
        public async Task<IActionResult> Get(string filmId)
        {
            Film? f = await _filmService.GetAsync(filmId);
            if (f is null)
                return BadRequest("A film was not found");

            User? u = await _currentUserService.GetCurrentUserAsync();
            if (u is null)
                return Forbid("Unauthorized");

            return Ok(await _timecodeService.GetTimecodeAsync(f, u));
        }

        [HttpPost]
        public async Task<IActionResult> Post(TimecodeDto dto)
        {
            Film? f = await _filmService.GetAsync(dto.FilmId);
            if (f is null)
                return BadRequest("A film was not found");
            User? u = await _currentUserService.GetCurrentUserAsync();
            if(u is null)
                return Forbid("Unauthorized");

            await _timecodeService.SaveTimecodeAsync(f, u, dto.Seconds);
            return Ok();
        }
    }
}

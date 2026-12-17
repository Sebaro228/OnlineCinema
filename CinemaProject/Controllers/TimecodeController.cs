using BLL.Interfaces;
using Domain.DTOs;
using Domain.Linking;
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

        private async Task<(User?, Film?)> GetDataAsync(string filmId)
        {
            return (await _currentUserService.GetCurrentUserAsync(),
                await _filmService.GetAsync(filmId));
        }

        [HttpGet("Get")]
        public async Task<IActionResult> Get(string filmId)
        {
            var (u, f) = await GetDataAsync(filmId);

            if (f is null)
                return BadRequest("A film was not found");

            if (u is null)
                return Forbid("Unauthorized");

            if (f.Timecodes.FirstOrDefault(t => string.Equals(t.UserId, u.Id)) is { } timecode)
                return Ok(timecode.TimecodeSeconds);

            return NotFound();
        }

        [HttpPost("Create")]
        public async Task<IActionResult> Create(TimecodeDto dto)
        {
            var (u, f) = await GetDataAsync(dto.FilmId);

            if (f is null)
                return BadRequest("A film was not found");

            if(u is null)
                return Forbid("Unauthorized");

            UserFilmTimecode t = new()
            {
                Film = f,
                User = u,
                TimecodeSeconds = dto.Seconds
            };

            await _timecodeService.CreateAsync(t);
            return Ok();
        }

        [HttpDelete("Delete")]
        public async Task<IActionResult> Delete(string filmId)
        {
            var (u, f) = await GetDataAsync(filmId);

            if (f is null)
                return BadRequest("A film was not found");
            
            if (u is null)
                return Forbid("Unauthorized");

            if (f.Timecodes.FirstOrDefault(t => string.Equals(t.UserId, u.Id)) is { } timecode)
            {
                await _timecodeService.DeleteAsync(timecode);
                return Ok();
            }

            return NotFound();
        }

        [HttpPut("Update")]
        public async Task<IActionResult> Update(TimecodeDto dto)
        {
            var (u, f) = await GetDataAsync(dto.FilmId);

            if (f is null)
                return BadRequest("A film was not found");
            
            if (u is null)
                return Forbid("Unauthorized");

            if (f.Timecodes.FirstOrDefault(t => string.Equals(t.UserId, u.Id)) is { } timecode)
            {
                timecode.TimecodeSeconds = dto.Seconds;

                await _timecodeService.UpdateAsync(timecode);
                return Ok();
            }

            return NotFound();
        }
    }
}

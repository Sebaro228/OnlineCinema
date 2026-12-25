using BLL.Interfaces;
using BLL.Services;
using Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class FavoritesController : ControllerBase
    {
        private readonly IFilmService _filmService;
        private readonly IFavoritesService _favoritesService;
        private readonly ICurrentUserService _currentUserService;

        public FavoritesController(
            IFilmService filmService,
            IFavoritesService favoritesService,
            ICurrentUserService currentUserService
        )
        {
            _filmService = filmService;
            _favoritesService = favoritesService;
            _currentUserService = currentUserService;
        }

        [HttpPost("Add")]
        public async Task<IActionResult> AddFavoriteFilm(string filmId)
        {
            User? u = await _currentUserService.GetCurrentUserAsync();
            if (u is null)
                return Unauthorized();

            Film? f = await _filmService.GetAsync(filmId);
            if( f is null)
                return NotFound("A film was not found");

            if (_favoritesService.IsInFavoritesAsync(u, filmId))
                return BadRequest("Film already in favorites");

            await _favoritesService.AddFavoriteFilmAsync(u, f);
            return Ok();
        }

        [HttpPost("Remove")]
        public async Task<IActionResult> RemoveFavoriteFilm(string filmId)
        {
            User? u = await _currentUserService.GetCurrentUserAsync();
            if(u is null)
                return Unauthorized();

            Film? f = await _filmService.GetAsync(filmId);
            if (f is null)
                return NotFound("A film was not found");

            if (!_favoritesService.IsInFavoritesAsync(u, filmId))
                return NotFound("This film is not in the favorites");

            await _favoritesService.RemoveFavoriteFilmAsync(u, f);
            return Ok();
        }

        [HttpPost("Get")]
        public async Task<IActionResult> GetFavorites()
        {
            User? u = await _currentUserService.GetCurrentUserAsync();
            if(u is null)
                return Unauthorized();

            return Ok(u.Favorites);
        }
    }
}

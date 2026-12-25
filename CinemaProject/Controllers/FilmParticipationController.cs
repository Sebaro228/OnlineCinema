using AutoMapper;
using BLL.Interfaces;
using BLL.Services;
using Domain.DTOs;
using Domain.Linking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CinemaProject.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FilmParticipationController : ControllerBase
    {
        private readonly IFilmParticipationService _participationService;
        private readonly IFilmService _filmService;
        private readonly IParticipantService _participantService;
        private readonly IMapper _mapper;

        public FilmParticipationController(
            IFilmParticipationService participationService,
            IFilmService filmService,
            IParticipantService participantService,
            IMapper mapper
        )
        {
            _participationService = participationService;
            _filmService = filmService;
            _participantService = participantService;
            _mapper = mapper;
        }

        [HttpPost("Create")]
        [Authorize(Roles = "ContentManager")]
        public async Task<IActionResult> CreateFilmParticipation(FilmParticipationDto dto)
        {
            if (dto is null)
                return BadRequest("The participation data can not be null");
            if (string.IsNullOrWhiteSpace(dto.ParticipantId))
                return BadRequest("A participant id can not be empty");
            if (string.IsNullOrWhiteSpace(dto.FilmId))
                return BadRequest("A film id can not be empty");
            if (dto.ParticipantRoles is null || !dto.ParticipantRoles.Any())
                return BadRequest("Participant should have at least one role");
            if (dto.ParticipantRoles.Any(role => string.IsNullOrWhiteSpace(role)))
                return BadRequest("A participant role can not be empty");

            if (!await _participantService.AnyAsync(p => string.Equals(p.Id, dto.ParticipantId)))
                return BadRequest("There is no participant with this id");

            if (!await _filmService.AnyAsync(f => string.Equals(f.Id, dto.FilmId)))
                return BadRequest("There is no film with this id");

            FilmParticipation p = _mapper.Map<FilmParticipation>(dto);
            await _participationService.CreateAsync(p);
            return Ok(p);
        }

        [HttpDelete("Delete")]
        [Authorize(Roles = "ContentManager")]
        public async Task<IActionResult> DeleteFilmParticipation(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("A participation id can not be empty");

            FilmParticipation? p = await _participationService.GetAsync(id);
            if (p is null)
                return NotFound();

            await _participationService.DeleteAsync(p);
            return Ok();
        }

        [HttpGet("Get")]
        public async Task<IActionResult> GetFilmParticipation(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("A participation id can not be empty");

            FilmParticipation? p = await _participationService.GetAsync(id);
            if (p is null)
                return NotFound();
            return Ok(p);
        }

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAllFilmParticipations()
        {
            return Ok(await _participationService.GetAllAsync());
        }

        [HttpPut("Update")]
        [Authorize(Roles = "ContentManager")]
        public async Task<IActionResult> UpdateFilmParticipations(
            string id, [FromBody] FilmParticipationUpdateDto dto)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("A participation id cannot be empty");

            if (dto is null)
                return BadRequest("The participation data cannot be null");

            if (dto.FilmId is null &&
                dto.ParticipantId is null &&
                dto.ParticipantRoles is null)
                return BadRequest("At least one field must be provided");

            if (dto.FilmId is not null &&
                string.IsNullOrWhiteSpace(dto.FilmId))
                return BadRequest("A film id cannot be empty");

            if (dto.ParticipantId is not null &&
                string.IsNullOrWhiteSpace(dto.ParticipantId))
                return BadRequest("A participant id cannot be empty");

            if (dto.ParticipantRoles is not null &&
                (dto.ParticipantRoles.Count == 0 ||
                 dto.ParticipantRoles.Any(string.IsNullOrWhiteSpace)))
                return BadRequest("Participant roles cannot be empty");

            FilmParticipation? par = await _participationService.GetAsync(id);

            if (par is null)
                return NotFound();

            if (dto.FilmId is not null &&
                dto.FilmId != par.FilmId &&
                !await _filmService.AnyAsync(f => f.Id == dto.FilmId))
                return BadRequest("There is no film with this id");

            if (dto.ParticipantId is not null &&
                dto.ParticipantId != par.ParticipantId &&
                !await _participantService.AnyAsync(p => p.Id == dto.ParticipantId))
                return BadRequest("There is no participant with this id");

            par.FilmId = dto.FilmId ?? par.FilmId;
            par.ParticipantId = dto.ParticipantId ?? par.ParticipantId;
            par.ParticipantRoles = dto.ParticipantRoles ?? par.ParticipantRoles;

            await _participationService.UpdateAsync(par);

            return Ok(par);
        }
    }
}

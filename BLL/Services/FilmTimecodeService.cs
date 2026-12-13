using BLL.Interfaces;
using DAL.Interfaces;
using Domain.Linking;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class FilmTimecodeService : IFilmTimecodeService
    {
        private IFilmTimecodeRepository _repository;
        public FilmTimecodeService(IFilmTimecodeRepository repository)
        {
            _repository = repository;
        }

        public async Task<double> GetTimecodeAsync(Film f, User u)
        {
            return (await _repository.FirstOrDefaultAsync(uft =>
                string.Equals(uft.FilmId, f.Id) &&
                string.Equals(uft.UserId, u.Id)
            ))?.TimecodeSeconds ?? 0.0;
        }

        public async Task SaveTimecodeAsync(Film f, User u, double seconds)
        {
            UserFilmTimecode item = new UserFilmTimecode()
            {
                Film = f,
                User = u,
                TimecodeSeconds = seconds
            };

            if (await _repository.AnyAsync(uft =>
                string.Equals(uft.FilmId, f.Id) &&
                string.Equals(uft.UserId, u.Id))
            )
                _repository.Update(item);
            else
                await _repository.CreateAsync(item);

            await _repository.SaveChangeAsync();
        }
    }
}

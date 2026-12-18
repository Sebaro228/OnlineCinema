using Domain.DTOs;
using Domain.Models;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Interfaces
{
    public interface IFilmService : IService<Film>
    {
        public Task CreateTrailerDataAsync(Film f, Trailer t);

        public Task<Stream> GetPosterAsync(Film f);
        public string GetPosterUrl(Film f);
        public Task<Stream> GetVideoAsync(Film f);
        public TempUrlDto GetVideoUrl(Film f);
        public Task<Trailer?> GetTrailerDataAsync(string id);
        public Task<Stream> GetTrailerFileAsync(string id);
        public string GetTrailerUrl(Trailer t);

        public Task DeletePosterAsync(Film f);
        public Task DeleteVideoAsync(Film f);
        public Task DeleteTrailerDataAsync(string id);
        public Task DeleteTrailerFileAsync(string id);
        protected Task DeleteAllTrailersAsync(Film f);

        public Task UpdatePosterAsync(Film f, Stream s, string newExt, string newMime);
        public Task UpdateVideoAsync(Film f, Func<Stream> s, string newExt, string newMime);
        public Task UpdateTrailerDataAsync(Trailer t);
        public Task UpdateTrailerFileAsync(Trailer t, Stream s, string newExt, string newMime);
    }
}

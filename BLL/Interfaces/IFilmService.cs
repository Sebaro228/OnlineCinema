using Domain.DTOs;
using Domain.Models;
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
        public UrlDto GetPosterUrl(Film f);
        public Task<Stream> GetVideoAsync(Film f);
        public UrlDto GetVideoUrl(Film f);
        public Task<Trailer?> GetTrailerDataAsync(string id);
        public Task<Stream> GetTrailerFileAsync(string id);
        public UrlDto GetTrailerUrl(Trailer t);

        public Task DeletePosterAsync(Film f);
        public Task DeleteVideoAsync(Film f);
        public Task DeleteTrailerDataAsync(string id);
        public Task DeleteTrailerFileAsync(string id);
        protected Task DeleteAllTrailersAsync(Film f);

        public Task UpdatePosterAsync(Film f, Stream s, string newExt, string newMime);
        public Task UpdateVideoAsync(Film f, Stream s, string newExt, string newMime);
        public Task UpdateTrailerDataAsync(Trailer t);
        public Task UpdateTrailerFileAsync(Trailer t, Stream s, string newExt, string newMime);
    }
}

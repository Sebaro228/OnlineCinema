using Azure.Storage.Blobs;
using BLL.Interfaces;
using DAL.Interfaces;
using DAL.Repository;
using Domain.DTOs;
using Domain.Models;
using FFMpegCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class FilmService : Service<Film>, IFilmService
    {
        private readonly IFilmRepository _repository;
        private readonly ILogger<FilmService> _logger;
        private readonly int ExpiryMinutes = 30;

        public FilmService(IFilmRepository repository, ILogger<FilmService> logger) : base(repository)
        {
            _repository = repository;
            _logger = logger;
        }

        public override async Task DeleteAsync(Film f)
        {
            if (!string.IsNullOrEmpty(f.PosterExtension))
                await DeletePosterAsync(f);
            if (f.Trailers.Any())
                await DeleteAllTrailersAsync(f);
            if (!string.IsNullOrEmpty(f.VideoExtension))
                await DeleteVideoAsync(f);

            await _repository.DeleteAsync(f);
            await _repository.SaveChangeAsync();
        }

        private async Task ReplaceFileAsync(string newPath, string? oldPath, Stream stream,
            Action applyMetadata, Action restoreMetadata)
        {
            try
            {
                await _repository.UploadBlobAsync(newPath, stream);
            }
            catch
            {
                await TryDeleteNewBlobAsync(newPath);
                throw;
            }

            try
            {
                applyMetadata();
                await _repository.SaveChangeAsync();
            }
            catch
            {
                restoreMetadata();
                await TryDeleteNewBlobAsync(newPath);
                throw;
            }

            if (!string.IsNullOrWhiteSpace(oldPath))
            {
                try { await _repository.DeleteBlobAsync(oldPath); }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Old blob cleanup failed for {OldPath}", oldPath);
                }
            }
        }

        private async Task TryDeleteNewBlobAsync(string path)
        {
            try { await _repository.DeleteBlobAsync(path); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "New blob cleanup failed for {Path}", path);
            }
        }

        public async Task CreateTrailerDataAsync(Film f, Trailer t)
        {
            await _repository.SaveTrailerDataAsync(f, t);
        }

        public async Task DeletePosterAsync(Film f)
        {
            await _repository.DeletePosterAsync(f);
            f.PosterExtension = string.Empty;
            f.PosterMime = string.Empty;
            f.PosterBlobPath = string.Empty;
            await _repository.SaveChangeAsync();
        }

        public async Task DeleteTrailerDataAsync(string id)
        {
            Trailer? t = await _repository.GetTrailerDataAsync(id);
            if(t is null)
                return;
            _repository.DeleteTrailerDataAsync(t);
            await _repository.SaveChangeAsync();
        }

        public async Task DeleteTrailerFileAsync(string id)
        {
            Trailer? t = await _repository.GetTrailerDataAsync(id);
            if (t is null)
                return;
            await _repository.DeleteTrailerFileAsync(t);
            t.Extension = string.Empty;
            t.Mime = string.Empty;
            t.BlobPath = string.Empty;
            await _repository.SaveChangeAsync();
        }

        public async Task DeleteAllTrailersAsync(Film f)
        {
            foreach (Trailer t in f.Trailers)
            {
                await _repository.DeleteTrailerFileAsync(t);
                _repository.DeleteTrailerDataAsync(t);
            }
            await _repository.SaveChangeAsync();
        }

        public async Task DeleteVideoAsync(Film f)
        {
            await _repository.DeleteVideoAsync(f);
            f.VideoExtension = string.Empty;
            f.VideoMime = string.Empty;
            f.VideoBlobPath = string.Empty;
            await _repository.SaveChangeAsync();
        }



        public async Task<Stream> GetPosterAsync(Film f)
        {
            return await _repository.GetPosterAsync(f);
        }

        public string GetPosterUrl(Film f)
            => _repository.GetPosterUrl(f);

        public async Task<Trailer?> GetTrailerDataAsync(string id)
        {
            return await _repository.GetTrailerDataAsync(id);
        }

        public async Task<Stream> GetTrailerFileAsync(string id)
        {
            Trailer? t = await _repository.GetTrailerDataAsync(id);
            if (t is null)
                return Stream.Null;
            return await _repository.GetTrailerFileAsync(t);
        }

        public string GetTrailerUrl(Trailer t)
            => _repository.GetTrailerUrl(t);

        public async Task<Stream> GetVideoAsync(Film f)
        {
            return await _repository.GetVideoAsync(f);
        }

        public TempUrlDto GetVideoUrl(Film f)
            => new()
            {
                Url = _repository.GetVideoUrl(f, ExpiryMinutes),
                ExpiryMinutes = ExpiryMinutes
            };



        public async Task UpdatePosterAsync(Film f, Stream s, string newExt, string newMime)
        {
            string oldPath = f.PosterBlobPath;
            string oldExt = f.PosterExtension, oldMime = f.PosterMime, oldStoredPath = f.PosterBlobPath;
            string path = $"posters/{f.Id}/{Guid.NewGuid():N}{newExt}"; //:N - формат(32 шістнадцятиричних цифри)
            await ReplaceFileAsync(path, oldPath, s,
                () => { f.PosterExtension = newExt; f.PosterMime = newMime; f.PosterBlobPath = path; },
                () => { f.PosterExtension = oldExt; f.PosterMime = oldMime; f.PosterBlobPath = oldStoredPath; });
        }

        public async Task UpdateTrailerDataAsync(Trailer t)
        {
            _repository.UpdateTrailerData(t);
            await _repository.SaveChangeAsync();
        }

        public async Task UpdateTrailerFileAsync(Trailer t, Stream s, string newExt, string newMime)
        {
            string oldPath = t.BlobPath;
            string oldExt = t.Extension, oldMime = t.Mime, oldStoredPath = t.BlobPath;
            string path = $"trailers/{t.FilmId}/{t.Id}/{Guid.NewGuid():N}{newExt}";
            await ReplaceFileAsync(path, oldPath, s,
                () => { t.Extension = newExt; t.Mime = newMime; t.BlobPath = path; },
                () => { t.Extension = oldExt; t.Mime = oldMime; t.BlobPath = oldStoredPath; });
        }

        public async Task UpdateVideoAsync(Film f, Func<Stream> getStream, string newExt, string newMime)
        {
            Stream s = getStream();

            double oldDuration = f.Duration;
            double newDuration = (await FFProbe.AnalyseAsync(s)).Duration.TotalSeconds;
            if (s.CanSeek)
                s.Position = 0;
            else
                s = getStream();

            string oldPath = f.VideoBlobPath;
            string oldExt = f.VideoExtension, oldMime = f.VideoMime, oldStoredPath = f.VideoBlobPath;
            string path = $"videos/{f.Id}/{Guid.NewGuid():N}{newExt}";

            await ReplaceFileAsync(path, oldPath, s,
                () => { f.VideoExtension = newExt; f.VideoMime = newMime; f.VideoBlobPath = path; f.Duration = newDuration; },
                () => { f.VideoExtension = oldExt; f.VideoMime = oldMime; f.VideoBlobPath = oldStoredPath; f.Duration = oldDuration; });
        }
    }
}

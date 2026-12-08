using Domain.Enums;
using Domain.Linking;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Domain.Models
{
    public class Film
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        [MaxLength(250)]
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Year { get; set; }
        public double Rating { get; set; }
        public string VideoExtension { get; set; } = string.Empty;
        public string VideoMime { get; set; } = string.Empty;
        public string PosterExtension { get; set; } = string.Empty;
        public string PosterMime { get; set; } = string.Empty;
        public string PosterBlobPath { get; set; } = string.Empty;
        public string VideoBlobPath { get; set; } = string.Empty;
        public SubscriptionLevel RequiredSubscription { get; set; } = SubscriptionLevel.Free;
        public List<Trailer> Trailers { get; set; } = new();
        public List<FilmParticipation> Participations { get; set; } = new();
        [JsonIgnore]
        public List<User> FavoritedBy { get; set; } = new();
    }
}

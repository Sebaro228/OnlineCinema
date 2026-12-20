using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Domain.Enums;
using Domain.Linking;
using Microsoft.AspNetCore.Identity;
namespace Domain.Models
{
    public class User : IdentityUser
    {
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? Avatar { get; set; }
        [JsonIgnore]
        public List<Film> Favorites { get; set; } = new();
        public Subscription? Subscription { get; set; } = null;
        [JsonIgnore]
        public List<UserFilmTimecode> Timecodes { get; set; } = new();
        public string? StripeCustomerId { get; set; }
    }
}

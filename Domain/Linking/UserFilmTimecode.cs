using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Linking
{
    public class UserFilmTimecode
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public double TimecodeSeconds { get; set; }

        public string UserId { get; set; } = string.Empty;
        public User User { get; set; } = null!;

        public string FilmId { get; set; } = string.Empty;
        public Film Film { get; set; } = null!;
    }
}

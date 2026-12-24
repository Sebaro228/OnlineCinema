using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.DTOs
{
    public class FilmParticipationUpdateDto
    {
        public string? ParticipantId { get; set; }
        public string? FilmId { get; set; }
        public List<string>? ParticipantRoles { get; set; }
    }
}

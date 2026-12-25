using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.DTOs
{
    public class FilmUpdateDto
    {
        [MaxLength(250)]
        public string? Title { get; set; }
        public string? Description { get; set; }
        public int? Year { get; set; }
        public string? RequiredTariffId { get; set; } = string.Empty;
        public double? Rating { get; set; }
        public string? Genre { get; set; }
        public string? Country { get; set; }
    }
}

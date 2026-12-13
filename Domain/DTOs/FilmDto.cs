using Domain.Enums;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.DTOs
{
    public class FilmDto
    {
        [MaxLength(250)]
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Year { get; set; }
        public int RequiredSubscription { get; set; }
        public double Rating { get; set; }
         public string Genre { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.DTOs
{
    public class TempUrlDto
    {
        public string Url { get; set; } = string.Empty;
        public int ExpiryMinutes { get; set; }
    }
}

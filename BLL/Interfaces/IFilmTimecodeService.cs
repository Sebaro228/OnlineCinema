using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Interfaces
{
    public interface IFilmTimecodeService
    {
        public Task SaveTimecodeAsync(Film f, User u, double seconds);
        public Task<double> GetTimecodeAsync(Film f, User u);
    }
}

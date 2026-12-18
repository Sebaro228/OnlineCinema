using BLL.Interfaces;
using DAL.Interfaces;
using Domain.Linking;
using Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Services
{
    public class FilmTimecodeService : Service<UserFilmTimecode>, IFilmTimecodeService 
    {
        public FilmTimecodeService(IFilmTimecodeRepository repository) : base(repository) { }
    }
}

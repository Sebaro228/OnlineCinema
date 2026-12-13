using DAL.Context;
using DAL.Interfaces;
using Domain.Linking;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace DAL.Repository
{
    public class FilmTimecodeRepository : Repository<UserFilmTimecode>, IFilmTimecodeRepository
    {
        public FilmTimecodeRepository(CinemaContext context) : base(context) { }

        public override async Task<UserFilmTimecode?> FirstOrDefaultAsync(Expression<Func<UserFilmTimecode, bool>> pred)
            => await _dbSet
            .Include(uft => uft.User)
            .Include(uft => uft.Film)
            .FirstOrDefaultAsync(pred);
    }
}

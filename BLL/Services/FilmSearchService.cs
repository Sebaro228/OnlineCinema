using BLL.Interfaces;
using DAL.Context;
using Domain.DTOs;
using Domain.Enums;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace BLL.Services
{
    public class FilmSearchService : IFilmSearchService
    {
        private readonly CinemaContext _context;

        public FilmSearchService(CinemaContext context)
        {
            _context = context;
        }




        private IOrderedQueryable<Film> Sort<T>(
            IQueryable<Film> query,
            Expression<Func<Film, T>> selector,
            SortDirection direction
        )
        {
            if (direction == SortDirection.Ascending)
                return query.OrderBy(selector).ThenBy(f => f.Id);
            return query.OrderByDescending(selector).ThenBy(f => f.Id);
        }

        private IOrderedQueryable<Film> ApplySorting(
            IQueryable<Film> query, 
            SortDirection direction, 
            FilmSortBy sortBy
        )
        {
            switch (sortBy)
            {
                case FilmSortBy.Title:
                    return Sort(query, f => f.Title, direction);
                case FilmSortBy.Description:
                    return Sort(query, f => f.Description, direction);
                case FilmSortBy.Year:
                    return Sort(query, f => f.Year, direction);
                case FilmSortBy.Rating:
                    return Sort(query, f => f.Rating, direction);
                case FilmSortBy.Genre:
                    return Sort(query, f => f.Genre, direction);
                case FilmSortBy.Country:
                    return Sort(query, f => f.Country, direction);
                default:
                    return query.OrderByDescending(f => f.Year)
                        .ThenBy(f => f.Title)
                        .ThenBy(f => f.Id);
            }
        }



        private IQueryable<Film> ApplyFilters(IQueryable<Film> query,
            FilmSearchDto filters)
        {
            if (!string.IsNullOrWhiteSpace(filters.Title))
            {
                string title = filters.Title.Trim();
                query = query.Where(f =>
                    CinemaContext.GetTitleSimilarity(
                        EF.Functions.Collate(f.Title, "Latin1_General_100_CI_AS"),
                        EF.Functions.Collate(title, "Latin1_General_100_CI_AS")
                    ) >= 80);
            }

            if (!string.IsNullOrWhiteSpace(filters.Description))
            {
                string description = filters.Description.Trim();
                query = query.Where(f => f.Description.Contains(description));
            }

            if (filters.YearFrom.HasValue)
            {
                int year = filters.YearFrom.Value;
                query = query.Where(f => f.Year >= year);
            }

            if (filters.YearTo.HasValue)
            {
                int year = filters.YearTo.Value;
                query = query.Where(f => f.Year <= year);
            }

            if (filters.MinRating.HasValue)
            {
                double rating = filters.MinRating.Value;
                query = query.Where(f => f.Rating >= rating);
            }

            if (!string.IsNullOrWhiteSpace(filters.Genre))
            {
                string genre = filters.Genre.Trim();
                query = query.Where(f => string.Equals(f.Genre, genre));
            }

            if (!string.IsNullOrWhiteSpace(filters.Country))
            {
                string country = filters.Country.Trim();
                query = query.Where(f => string.Equals(f.Country, country));
            }

            return query;
        }



        public async Task<FilmSearchResultDto> SearchAsync(
            FilmSearchDto filters, 
            CancellationToken cancellationToken = default)
        {
            IQueryable<Film> query = _context.Films.AsNoTracking();

            query = ApplyFilters(query, filters);

            int totalCount = await query.CountAsync(cancellationToken);

            query = ApplySorting(query, filters.Direction, filters.SortBy);

            List<Film> items = await query
                .Skip((filters.Page - 1) * filters.PageSize) //Пропускає певну кількість записів, що відповідає розміру сторінок
                .Take(filters.PageSize) //Отримує сторінку

                .Include(f => f.Trailers)
                .Include(f => f.Participations)
                    .ThenInclude(p => p.Participant)

                .AsSplitQuery() //Розбиває великий запит на підзапитиі
                .ToListAsync(cancellationToken);

            return new FilmSearchResultDto
            {
                Items = items,
                TotalCount = totalCount,
                Page = filters.Page,
                PageSize = filters.PageSize
            };
        }
    }
}

namespace Domain.DTOs
{
    public class FilmSearchDto
    {
        public string? Title { get; set; }
        public string? Description { get; set; }
        public int? Year { get; set; }

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}

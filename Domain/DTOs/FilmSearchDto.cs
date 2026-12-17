using Domain.Enums;
using System.ComponentModel.DataAnnotations;

public class FilmSearchDto : IValidatableObject
{
    [MaxLength(250)]
    public string? Title { get; set; }

    public string? Description { get; set; }

    [MaxLength(250)]
    public string? Genre { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? Country { get; set; } = string.Empty;

    [Range(1, 9999)]
    public int? YearFrom { get; set; }

    [Range(1, 9999)]
    public int? YearTo { get; set; }

    [Range(0.0, 10.0)]
    public double? MinRating { get; set; }

    [EnumDataType(typeof(FilmSortBy))]
    public FilmSortBy SortBy { get; set; } = FilmSortBy.Year;

    [EnumDataType(typeof(SortDirection))]
    public SortDirection Direction { get; set; }
        = SortDirection.Descending;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (YearFrom.HasValue && YearTo.HasValue
            && YearFrom.Value > YearTo.Value)
        {
            yield return new ValidationResult(
                "YearFrom cannot be greater than YearTo.",
                new[] { nameof(YearFrom), nameof(YearTo) }
            );
        }

        if (PageSize > 0 &&
            ((long)Page - 1) * PageSize > int.MaxValue)
        {
            yield return new ValidationResult(
                "Pagination offset is too large.",
                new[] { nameof(Page), nameof(PageSize) }
            );
        }
    }
}


using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Defines the available search, filtering,
/// sorting and pagination parameters.
/// </summary>
public class CaseSearchRequestDto : IValidatableObject
{
    [StringLength(500)]
    public string? Search { get; set; }

    [Range(1, int.MaxValue)]
    public int? ModuleId { get; set; }

    [StringLength(100)]
    public string? ErpVersion { get; set; }

    [StringLength(20)]
    public string? SortBy { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;


    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        // Validate sorting options.

        if (!string.IsNullOrWhiteSpace(SortBy))
        {
            var sort = SortBy.Trim().ToLowerInvariant();

            if (sort is not (
                "relevance" or
                "newest" or
                "oldest" or
                "title"))
            {
                yield return new ValidationResult(
                    "SortBy must be relevance, newest, " +
                    "oldest or title.",
                    new[] { nameof(SortBy) });
            }
        }


        // Prevent pagination offset overflow.

        var offset = ((long)Page - 1) * PageSize;

        if (offset > int.MaxValue)
        {
            yield return new ValidationResult(
                "The requested page is too large.",
                new[] { nameof(Page) });
        }
    }
}

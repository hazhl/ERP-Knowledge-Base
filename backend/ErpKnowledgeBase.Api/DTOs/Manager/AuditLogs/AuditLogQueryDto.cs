
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Manager.AuditLogs;

/// <summary>
/// Defines search, filtering, sorting and pagination
/// parameters for manager audit log retrieval.
/// </summary>
public class AuditLogQueryDto : IValidatableObject
{
    // General search

    [MaxLength(200)]
    public string? Search { get; set; }


    // Specific filters

    [MaxLength(450)]
    public string? ActorUserId { get; set; }

    [MaxLength(100)]
    public string? Action { get; set; }

    [MaxLength(100)]
    public string? TargetType { get; set; }

    [MaxLength(100)]
    public string? TargetId { get; set; }

    [MaxLength(50)]
    public string? Outcome { get; set; }


    // UTC date range

    public DateTimeOffset? FromUtc { get; set; }

    public DateTimeOffset? ToUtc { get; set; }


    // Sorting

    [MaxLength(20)]
    public string SortBy { get; set; } = "newest";


    // Pagination

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;


    // Custom validation

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        // Validate the date range.

        if (FromUtc.HasValue &&
            ToUtc.HasValue &&
            FromUtc.Value >= ToUtc.Value)
        {
            yield return new ValidationResult(
                "FromUtc must be earlier than ToUtc.",
                new[]
                {
                    nameof(FromUtc),
                    nameof(ToUtc)
                });
        }


        // Validate sorting.

        var normalizedSort =
            SortBy?.Trim().ToLowerInvariant();

        if (normalizedSort is not
            ("newest" or "oldest"))
        {
            yield return new ValidationResult(
                "SortBy must be newest or oldest.",
                new[] { nameof(SortBy) });
        }


        // Prevent pagination offset overflow.

        var offset =
            ((long)Page - 1) * PageSize;

        if (offset < 0 || offset > int.MaxValue)
        {
            yield return new ValidationResult(
                "The requested page is too large.",
                new[]
                {
                    nameof(Page),
                    nameof(PageSize)
                });
        }
    }
}

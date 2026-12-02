
using System.ComponentModel.DataAnnotations;

namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents the documentation submitted by an employee
/// when creating a new ERP case.
/// </summary>
public class CreateCaseRequestDto : IValidatableObject
{
    // Required documentation fields

    [Required]
    [MaxLength(300)]
    public string Title { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int ModuleId { get; set; }

    [Required]
    [MaxLength(20000)]
    public string ProblemDescription { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(20000)]
    public string TroubleshootingSteps { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(20000)]
    public string Solution { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(20000)]
    public string VerificationSteps { get; set; }
        = string.Empty;


    // Optional documentation fields

    [MaxLength(10000)]
    public string? ErrorMessage { get; set; }

    [MaxLength(20000)]
    public string? RootCause { get; set; }

    [MaxLength(100000)]
    public string? SqlScript { get; set; }

    [MaxLength(20000)]
    public string? CodeExplanation { get; set; }

    [MaxLength(100)]
    public string? ErpVersion { get; set; }

    [MaxLength(10000)]
    public string? WarningsAndRisks { get; set; }


    // Search keywords

    [Required]
    [MinLength(1)]
    [MaxLength(30)]
    public List<string> Keywords { get; set; } = new();


    // Optional related cases

    [MaxLength(50)]
    public List<int>? RelatedCaseIds { get; set; }


    // Custom validation rules

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        // Validate individual keywords.

        if (Keywords != null)
        {
            var normalizedKeywords =
                new HashSet<string>(StringComparer.Ordinal);

            foreach (var keyword in Keywords)
            {
                if (string.IsNullOrWhiteSpace(keyword))
                {
                    yield return new ValidationResult(
                        "Keywords cannot be empty.",
                        new[] { nameof(Keywords) });

                    continue;
                }

                var trimmedKeyword = keyword.Trim();
                var normalizedKeyword =
                    trimmedKeyword.ToUpperInvariant();

                if (trimmedKeyword.Length > 200 ||
                    normalizedKeyword.Length > 200)
                {
                    yield return new ValidationResult(
                        "Each keyword must not exceed 200 characters.",
                        new[] { nameof(Keywords) });
                }

                if (!normalizedKeywords.Add(normalizedKeyword))
                {
                    yield return new ValidationResult(
                        "Duplicate keywords are not allowed.",
                        new[] { nameof(Keywords) });
                }
            }
        }

        // Validate related case IDs.

        if (RelatedCaseIds != null)
        {
            if (RelatedCaseIds.Any(id => id <= 0))
            {
                yield return new ValidationResult(
                    "Related case IDs must be positive integers.",
                    new[] { nameof(RelatedCaseIds) });
            }

            if (RelatedCaseIds.Count !=
                RelatedCaseIds.Distinct().Count())
            {
                yield return new ValidationResult(
                    "Duplicate related case IDs are not allowed.",
                    new[] { nameof(RelatedCaseIds) });
            }
        }
    }
}

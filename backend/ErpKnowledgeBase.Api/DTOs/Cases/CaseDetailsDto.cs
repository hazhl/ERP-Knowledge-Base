
using System.Text.Json.Serialization;

namespace ErpKnowledgeBase.Api.DTOs.Cases;

/// <summary>
/// Represents the complete documentation of
/// a case's current published revision.
/// </summary>
public class CaseDetailsDto
{
    // Case and revision information

    public int CaseId { get; set; }

    public int RevisionId { get; set; }

    public int VersionNumber { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime PublishedAtUtc { get; set; }

    public bool IsOwner { get; set; }


    // Module information

    public int ModuleId { get; set; }

    public string ModuleName { get; set; } = string.Empty;

    public string? ModuleArabicName { get; set; }


    // Complete case documentation

    public string Title { get; set; } = string.Empty;

    public string ProblemDescription { get; set; }
        = string.Empty;

    public string? ErrorMessage { get; set; }

    public string? RootCause { get; set; }

    public string TroubleshootingSteps { get; set; }
        = string.Empty;

    public string Solution { get; set; }
        = string.Empty;

    public string VerificationSteps { get; set; }
        = string.Empty;

    public string? SqlScript { get; set; }

    public string? CodeExplanation { get; set; }

    public string? ErpVersion { get; set; }

    public string? WarningsAndRisks { get; set; }


    // Keywords, related cases and attachments

    public List<string> Keywords { get; set; } = new();

    public List<RelatedCaseDto> RelatedCases { get; set; }
        = new();

    public List<AttachmentMetadataDto> Attachments { get; set; }
        = new();


    // Manager-only original authorship information

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorUserId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AuthorEmail { get; set; }


    // Manager-only current revision authorship information

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubmittedByUserId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubmittedByName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubmittedByEmail { get; set; }
}

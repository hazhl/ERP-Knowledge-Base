
using ErpKnowledgeBase.Api.DTOs.Cases;

namespace ErpKnowledgeBase.Api.DTOs.EditRequests;

/// <summary>
/// Represents a complete revision snapshot.
/// Supports both published and unpublished revisions.
/// </summary>
public class RevisionSnapshotDto
{
    // Revision information

    public int RevisionId { get; set; }

    public int? PublishedVersionNumber { get; set; }

    public DateTime? PublishedAtUtc { get; set; }

    public DateTime SubmittedAtUtc { get; set; }


    // Module information

    public int ModuleId { get; set; }

    public string ModuleName { get; set; }
        = string.Empty;

    public string? ModuleArabicName { get; set; }


    // Complete documentation

    public string Title { get; set; }
        = string.Empty;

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

    public List<string> Keywords { get; set; }
        = new();

    public List<RelatedCaseDto> RelatedCases { get; set; }
        = new();

    public List<AttachmentMetadataDto> Attachments { get; set; }
        = new();
}

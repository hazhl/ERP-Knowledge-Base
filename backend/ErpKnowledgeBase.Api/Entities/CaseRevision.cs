namespace ErpKnowledgeBase.Api.Entities;

public class CaseRevision
{
    public int RevisionId { get; set; }

    public int CaseId { get; set; }
    public Case Case { get; set; } = null!;

    public string SubmittedByUserId { get; set; } = string.Empty;
    public User SubmittedBy { get; set; } = null!;

    public DateTime SubmittedAtUtc { get; set; }
        = DateTime.UtcNow;

    public int? PublishedVersionNumber { get; set; }
    public DateTime? PublishedAtUtc { get; set; }

    // Documentation fields
    public string Title { get; set; } = string.Empty;

    public int ModuleId { get; set; }
    public Module Module { get; set; } = null!;

    public string ProblemDescription { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public string? RootCause { get; set; }

    public string Solution { get; set; } = string.Empty;
    public string TroubleshootingSteps { get; set; } = string.Empty;

    public string? SqlScript { get; set; }
    public string? CodeExplanation { get; set; }
    public string? ErpVersion { get; set; }

    public string VerificationSteps { get; set; } = string.Empty;
    public string? WarningsAndRisks { get; set; }

    public ICollection<CaseRevisionKeyword> Keywords { get; set; }
    = new List<CaseRevisionKeyword>();

    public ICollection<CaseRevisionRelatedCase> RelatedCases { get; set; }
        = new List<CaseRevisionRelatedCase>();

    public ICollection<Attachment> Attachments { get; set; }
    = new List<Attachment>();
}
namespace ErpKnowledgeBase.Api.Entities;

public class CaseRevisionKeyword
{
    public int RevisionId { get; set; }

    public CaseRevision Revision { get; set; } = null!;

    public string NormalizedKeyword { get; set; } = string.Empty;

    public string? DisplayKeyword { get; set; }
}
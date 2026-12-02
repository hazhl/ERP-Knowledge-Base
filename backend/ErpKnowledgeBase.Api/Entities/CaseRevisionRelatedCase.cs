namespace ErpKnowledgeBase.Api.Entities;

public class CaseRevisionRelatedCase
{
    public int RevisionId { get; set; }

    public CaseRevision Revision { get; set; } = null!;

    public int RelatedCaseId { get; set; }

    public Case RelatedCase { get; set; } = null!;
}
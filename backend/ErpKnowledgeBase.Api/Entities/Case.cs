namespace ErpKnowledgeBase.Api.Entities;

public class Case
{
    public int CaseId { get; set; }

    public string AuthorUserId { get; set; } = string.Empty;
    public User Author { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public int? CurrentPublishedRevisionId { get; set; }

    public CaseRevision? CurrentPublishedRevision { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public ICollection<CaseRevision> Revisions { get; set; }
        = new List<CaseRevision>();
}
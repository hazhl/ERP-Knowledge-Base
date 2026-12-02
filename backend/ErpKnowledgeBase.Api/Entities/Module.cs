namespace ErpKnowledgeBase.Api.Entities;

public class Module
{
    public int ModuleId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? ArabicName { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<CaseRevision> CaseRevisions { get; set; }
        = new List<CaseRevision>();
}

namespace ErpKnowledgeBase.Api.Entities;

/// <summary>
/// Represents a language-independent ERP
/// or technical search concept.
/// </summary>
public class SearchConcept
{
    public int ConceptId { get; set; }

    public string ConceptKey { get; set; }
        = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;


    // Timestamps

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }


    // Associated Arabic and English search terms

    public ICollection<SearchTerm> Terms { get; set; }
        = new List<SearchTerm>();
}


namespace ErpKnowledgeBase.Api.Entities;

/// <summary>
/// Represents a translation, equivalent expression,
/// or synonym associated with a search concept.
/// </summary>
public class SearchTerm
{
    public int SearchTermId { get; set; }


    // Associated search concept

    public int ConceptId { get; set; }

    public SearchConcept Concept { get; set; }
        = null!;


    // Search terminology

    public string Term { get; set; }
        = string.Empty;

    public string NormalizedTerm { get; set; }
        = string.Empty;

    public string LanguageCode { get; set; }
        = string.Empty;


    // Distinguishes equivalent terms from
    // lower-priority synonyms.

    public bool IsSynonym { get; set; }


    // Term availability

    public bool IsActive { get; set; } = true;


    // Timestamps

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }
}

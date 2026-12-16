
namespace ErpKnowledgeBase.Api.Services.Search.Models;

/// <summary>
/// Defines supported case search sorting options.
/// </summary>
public static class CaseSearchSort
{
    public const string Relevance = "relevance";

    public const string Newest = "newest";

    public const string Oldest = "oldest";

    public const string Title = "title";


    public static string Resolve(
        string? sortBy,
        bool hasSearchTerms)
    {
        if (string.IsNullOrWhiteSpace(sortBy))
        {
            return hasSearchTerms
                ? Relevance
                : Newest;
        }

        var normalizedSort =
            sortBy.Trim().ToLowerInvariant();

        // Relevance has no meaning without search terms.

        if (normalizedSort == Relevance &&
            !hasSearchTerms)
        {
            return Newest;
        }

        return normalizedSort switch
        {
            Relevance => Relevance,
            Newest => Newest,
            Oldest => Oldest,
            Title => Title,

            _ => throw new ArgumentException(
                "Unsupported sorting option.",
                nameof(sortBy))
        };
    }
}

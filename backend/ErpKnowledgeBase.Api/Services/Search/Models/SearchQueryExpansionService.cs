
using ErpKnowledgeBase.Api.Data;
using ErpKnowledgeBase.Api.Services.Search.Models;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Services.Search;

/// <summary>
/// Expands normalized search expressions using
/// the database-driven bilingual ERP dictionary.
/// </summary>
public class SearchQueryExpansionService
{
    private readonly ApplicationDbContext _dbContext;

    public const int MaxQueryLength = 500;

    public const int MaxQueryTokens = 20;

    public const int MaxExpandedTermsPerGroup = 12;

    public const int MaxTotalExpandedTerms = 60;

    public SearchQueryExpansionService(
        ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }


    public async Task<ExpandedSearchQuery> ExpandAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        // 1. Validate and normalize the search input.

        var originalQuery = search ?? string.Empty;

        if (originalQuery.Length > MaxQueryLength)
        {
            throw new ArgumentException(
                $"Search cannot exceed {MaxQueryLength} characters.",
                nameof(search));
        }

        var normalizedQuery =
            SearchTextNormalizer.Normalize(originalQuery);

        var result = new ExpandedSearchQuery
        {
            OriginalQuery = originalQuery,
            NormalizedQuery = normalizedQuery
        };

        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            return result;
        }


        // 2. Split the normalized query into tokens.

        var tokens = normalizedQuery.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries);

        if (tokens.Length > MaxQueryTokens)
        {
            throw new ArgumentException(
                $"Search cannot exceed {MaxQueryTokens} tokens.",
                nameof(search));
        }


        // 3. Retrieve active bilingual terminology.

        var dictionary = await _dbContext.SearchTerms

            .AsNoTracking()

            .Where(t =>
                t.IsActive &&
                t.Concept.IsActive)

            .Select(t => new DictionaryTerm
            {
                ConceptId = t.ConceptId,

                NormalizedTerm = t.NormalizedTerm,

                LanguageCode = t.LanguageCode,

                IsSynonym = t.IsSynonym
            })

            .ToListAsync(cancellationToken);


        // 4. Build dictionary lookup collections.

        var termsByExpression = dictionary
            .ToLookup(
                t => t.NormalizedTerm,
                StringComparer.Ordinal);

        var termsByConcept = dictionary
            .ToLookup(t => t.ConceptId);


        // Determine the longest expression available
        // in our active terminology dictionary.

        var maxPhraseLength = dictionary

            .Select(t => t.NormalizedTerm.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries)
                .Length)

            .DefaultIfEmpty(1)

            .Max();


        // 5. Detect phrases, starting with the longest
        // possible matching expression.

        var position = 0;

        while (position < tokens.Length)
        {
            var matchedExpression = tokens[position];

            var matchedConceptIds = new List<int>();

            var consumedTokens = 1;

            var availableLength = Math.Min(
                maxPhraseLength,
                tokens.Length - position);


            for (var length = availableLength;
                 length >= 1;
                 length--)
            {
                var candidate = string.Join(
                    " ",
                    tokens.Skip(position).Take(length));

                var matchingTerms =
                    termsByExpression[candidate].ToList();

                if (matchingTerms.Count == 0)
                {
                    continue;
                }

                matchedExpression = candidate;

                matchedConceptIds = matchingTerms

                    .Select(t => t.ConceptId)

                    .Distinct()

                    .OrderBy(id => id)

                    .ToList();

                consumedTokens = length;

                break;
            }


            // 6. Create a group containing the original
            // expression and its dictionary equivalents.

            var group = new SearchTermGroup
            {
                OriginalTerm = matchedExpression,

                ConceptIds = matchedConceptIds
            };

            group.Terms.Add(new ExpandedSearchTerm
            {
                NormalizedTerm = matchedExpression,

                IsOriginal = true,

                Weight = 1.0m
            });


            foreach (var conceptId in matchedConceptIds)
            {
                foreach (var term in termsByConcept[conceptId])
                {
                    if (string.Equals(
                        term.NormalizedTerm,
                        matchedExpression,
                        StringComparison.Ordinal))
                    {
                        continue;
                    }

                    group.Terms.Add(new ExpandedSearchTerm
                    {
                        NormalizedTerm =
                            term.NormalizedTerm,

                        LanguageCode =
                            term.LanguageCode,

                        IsOriginal = false,

                        IsSynonym =
                            term.IsSynonym,

                        Weight =
                            term.IsSynonym
                                ? 0.8m
                                : 0.9m
                    });
                }
            }


            // 7. Remove duplicate expanded expressions.
            // Preserve the highest applicable weight.

            group.Terms = group.Terms

                .GroupBy(
                    t => t.NormalizedTerm,
                    StringComparer.Ordinal)

                .Select(g => g

                    .OrderByDescending(t => t.Weight)

                    .ThenByDescending(t => t.IsOriginal)

                    .First())

                .OrderByDescending(t => t.Weight)

                .ThenBy(
                    t => t.NormalizedTerm,
                    StringComparer.Ordinal)

                .ToList();


            // 8. Merge repeated expressions or identical
            // concept sets without losing original terms.

            var existingGroup = result.Groups
                .FirstOrDefault(existing =>
                    string.Equals(
                        existing.OriginalTerm,
                        group.OriginalTerm,
                        StringComparison.Ordinal)

                    ||

                    (
                        group.ConceptIds.Count > 0 &&

                        existing.ConceptIds.SequenceEqual(
                            group.ConceptIds)
                    ));

            if (existingGroup == null)
            {
                result.Groups.Add(group);
            }
            else
            {
                existingGroup.Terms = existingGroup.Terms

                    .Concat(group.Terms)

                    .GroupBy(
                        t => t.NormalizedTerm,
                        StringComparer.Ordinal)

                    .Select(g => g

                        .OrderByDescending(t => t.Weight)

                        .ThenByDescending(t => t.IsOriginal)

                        .First())

                    .OrderByDescending(t => t.Weight)

                    .ThenBy(
                        t => t.NormalizedTerm,
                        StringComparer.Ordinal)

                    .ToList();
            }

            position += consumedTokens;
        }



        // 9. Limit expansion complexity without discarding
        // any original search expressions.

        foreach (var group in result.Groups)
        {
            // Protect original search expressions
            // before limiting expanded terms.

            if (group.Terms.Count(t => t.IsOriginal)
                > MaxExpandedTermsPerGroup)
            {
                throw new ArgumentException(
                    "Too many original expressions refer to " +
                    "the same search concept.",
                    nameof(search));
            }


            // Prioritize original terms and higher-weight
            // dictionary equivalents.

            group.Terms = group.Terms

                .OrderByDescending(t => t.IsOriginal)

                .ThenByDescending(t => t.Weight)

                .ThenBy(
                    t => t.NormalizedTerm,
                    StringComparer.Ordinal)

                .Take(MaxExpandedTermsPerGroup)

                .ToList();
        }



        // Reject excessively complex expanded queries.

        var totalExpandedTerms = result.Groups
            .Sum(g => g.Terms.Count);

        if (totalExpandedTerms > MaxTotalExpandedTerms)
        {
            throw new ArgumentException(
                "The expanded search query is too complex. " +
                "Please use fewer or more specific search terms.",
                nameof(search));
        }

        return result;
    }


    private sealed class DictionaryTerm
    {
        public int ConceptId { get; set; }

        public string NormalizedTerm { get; set; }
            = string.Empty;

        public string LanguageCode { get; set; }
            = string.Empty;

        public bool IsSynonym { get; set; }
    }
}

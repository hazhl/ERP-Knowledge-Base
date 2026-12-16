
using System.Linq.Expressions;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.Services.Search.Models;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Services.Search;

/// <summary>
/// Builds database-side relevance scoring expressions
/// for current published case documentation.
/// </summary>
public static class CaseRelevanceService
{
    private const string SearchCollation =
        "Latin1_General_100_BIN2";


    public static IQueryable<RankedCase> ApplyRanking(
        IQueryable<Case> query,
        ExpandedSearchQuery expandedQuery)
    {
        if (!expandedQuery.HasSearchTerms)
        {
            return query.Select(c => new RankedCase
            {
                Case = c,
                Score = 0m
            });
        }

        var parameter =
            Expression.Parameter(typeof(Case), "c");

        Expression totalScore =
            Expression.Constant(0m);


        // Add the best weighted match for each field
        // within every distinct search group.

        foreach (var group in expandedQuery.Groups)
        {
            var terms = group.Terms

                .Where(t => !string.IsNullOrWhiteSpace(
                    t.NormalizedTerm))

                .ToList();


            // Title: exact = 100, partial = 70.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.Title,
                    terms, parameter, 70m, 100m));


            // Keywords: exact = 60, partial = 40.

            totalScore = Expression.Add(
                totalScore,
                BuildKeywordScore(terms, parameter));


            // Error message: 35.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.ErrorMessage,
                    terms, parameter, 35m));


            // Problem description: 25.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.ProblemDescription,
                    terms, parameter, 25m));


            // Root cause: 20.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.RootCause,
                    terms, parameter, 20m));


            // Solution: 20.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.Solution,
                    terms, parameter, 20m));


            // SQL script: 20.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.SqlScript,
                    terms, parameter, 20m));


            // Troubleshooting steps: 15.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.TroubleshootingSteps,
                    terms, parameter, 15m));


            // Code explanation: 15.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.CodeExplanation,
                    terms, parameter, 15m));


            // Verification steps: 5.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.VerificationSteps,
                    terms, parameter, 5m));


            // Warnings and risks: 5.

            totalScore = Expression.Add(
                totalScore,
                BuildTextFieldScore(
                    c => c.CurrentPublishedRevision!.WarningsAndRisks,
                    terms, parameter, 5m));
        }


        // Build the SQL-translatable RankedCase projection.

        var projection = Expression.MemberInit(

            Expression.New(typeof(RankedCase)),

            Expression.Bind(
                typeof(RankedCase).GetProperty(
                    nameof(RankedCase.Case))!,
                parameter),

            Expression.Bind(
                typeof(RankedCase).GetProperty(
                    nameof(RankedCase.Score))!,
                totalScore));


        var selector =
            Expression.Lambda<Func<Case, RankedCase>>(
                projection,
                parameter);

        return query.Select(selector);
    }


    /// <summary>
    /// Builds scoring conditions for one documentation field.
    /// </summary>
    private static Expression BuildTextFieldScore(
        Expression<Func<Case, string?>> field,
        IReadOnlyList<ExpandedSearchTerm> terms,
        ParameterExpression parameter,
        decimal partialWeight,
        decimal? exactWeight = null)
    {
        var candidates =
            new List<ScoreCandidate>();

        foreach (var term in terms)
        {
            var value = term.NormalizedTerm;


            // Partial match.

            Expression<Func<string?, bool>> partialMatch =
                text => EF.Functions.Collate(
                    SearchDatabaseFunctions.NormalizeSearchText(text),
                    SearchCollation)
                .Contains(value);

            candidates.Add(new ScoreCandidate(
                partialWeight * term.Weight,
                BindTextPredicate(
                    field, partialMatch, parameter)));


            // Exact match, where supported.

            if (exactWeight.HasValue)
            {
                Expression<Func<string?, bool>> exactMatch =
                    text => EF.Functions.Collate(
                        SearchDatabaseFunctions.NormalizeSearchText(text),
                        SearchCollation) == value;

                candidates.Add(new ScoreCandidate(
                    exactWeight.Value * term.Weight,
                    BindTextPredicate(
                        field, exactMatch, parameter)));
            }
        }

        return BuildBestScore(candidates);
    }


    /// <summary>
    /// Scores matching keywords without counting
    /// repeated keywords or translations multiple times.
    /// </summary>
    private static Expression BuildKeywordScore(
        IReadOnlyList<ExpandedSearchTerm> terms,
        ParameterExpression parameter)
    {
        var candidates =
            new List<ScoreCandidate>();

        foreach (var term in terms)
        {
            var value = term.NormalizedTerm;


            Expression<Func<Case, bool>> exactMatch =
                c => c.CurrentPublishedRevision!.Keywords.Any(k =>

                    EF.Functions.Collate(
                        SearchDatabaseFunctions.NormalizeSearchText(
                            k.DisplayKeyword ??
                            k.NormalizedKeyword),
                        SearchCollation) == value);


            Expression<Func<Case, bool>> partialMatch =
                c => c.CurrentPublishedRevision!.Keywords.Any(k =>

                    EF.Functions.Collate(
                        SearchDatabaseFunctions.NormalizeSearchText(
                            k.DisplayKeyword ??
                            k.NormalizedKeyword),
                        SearchCollation)
                    .Contains(value));


            candidates.Add(new ScoreCandidate(
                60m * term.Weight,
                Replace(
                    exactMatch.Body,
                    exactMatch.Parameters[0],
                    parameter)));

            candidates.Add(new ScoreCandidate(
                40m * term.Weight,
                Replace(
                    partialMatch.Body,
                    partialMatch.Parameters[0],
                    parameter)));
        }

        return BuildBestScore(candidates);
    }


    /// <summary>
    /// Returns the highest applicable score.
    /// Equal-score conditions are combined using OR.
    /// </summary>
    private static Expression BuildBestScore(
        List<ScoreCandidate> candidates)
    {
        Expression result =
            Expression.Constant(0m);


        // Build from lowest to highest score.
        // Higher scores become the outer conditions.

        foreach (var scoreGroup in candidates

            .GroupBy(c => c.Score)

            .OrderBy(g => g.Key))
        {
            Expression condition =
                Expression.Constant(false);

            foreach (var candidate in scoreGroup)
            {
                condition = Expression.OrElse(
                    condition,
                    candidate.Predicate);
            }

            result = Expression.Condition(
                condition,
                Expression.Constant(scoreGroup.Key),
                result);
        }

        return result;
    }


    private static Expression BindTextPredicate(
        Expression<Func<Case, string?>> field,
        Expression<Func<string?, bool>> predicate,
        ParameterExpression parameter)
    {
        var fieldBody = Replace(
            field.Body,
            field.Parameters[0],
            parameter);

        return Replace(
            predicate.Body,
            predicate.Parameters[0],
            fieldBody);
    }


    private static Expression Replace(
        Expression body,
        ParameterExpression source,
        Expression replacement)
    {
        return new ReplaceExpressionVisitor(
            source, replacement)
            .Visit(body)!;
    }


    private sealed record ScoreCandidate(
        decimal Score,
        Expression Predicate);


    private sealed class ReplaceExpressionVisitor
        : ExpressionVisitor
    {
        private readonly ParameterExpression _source;

        private readonly Expression _replacement;


        public ReplaceExpressionVisitor(
            ParameterExpression source,
            Expression replacement)
        {
            _source = source;
            _replacement = replacement;
        }


        protected override Expression VisitParameter(
            ParameterExpression node)
        {
            return node == _source
                ? _replacement
                : base.VisitParameter(node);
        }
    }
}

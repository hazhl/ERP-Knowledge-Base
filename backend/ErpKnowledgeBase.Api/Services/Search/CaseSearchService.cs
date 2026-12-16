
using System.Linq.Expressions;
using ErpKnowledgeBase.Api.Entities;
using ErpKnowledgeBase.Api.DTOs.Cases;
using ErpKnowledgeBase.Api.Services.Search.Models;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Services.Search;

/// <summary>
/// Builds database-side search conditions for
/// current published case documentation.
/// </summary>
public class CaseSearchService
{
    private const string SearchCollation =
        "Latin1_General_100_BIN2";


    public IQueryable<Case> ApplyFilters(
        IQueryable<Case> query,
        CaseSearchRequestDto request)
    {
        // Filter by ERP module.

        if (request.ModuleId.HasValue)
        {
            var moduleId = request.ModuleId.Value;

            query = query.Where(c =>
                c.CurrentPublishedRevision!.ModuleId
                    == moduleId);
        }


        // Filter by ERP version.

        if (!string.IsNullOrWhiteSpace(request.ErpVersion))
        {
            var version = SearchTextNormalizer.Normalize(
                request.ErpVersion);

            query = query.Where(c =>
                EF.Functions.Collate(
                    SearchDatabaseFunctions.NormalizeSearchText(
                        c.CurrentPublishedRevision!.ErpVersion),
                    SearchCollation)
                == version);
        }

        return query;
    }


    public IQueryable<Case> ApplySearch(
        IQueryable<Case> query,
        ExpandedSearchQuery expandedQuery)
    {
        if (!expandedQuery.HasSearchTerms)
        {
            return query;
        }


        // Every search group must match.
        // Multiple Where conditions create AND logic.

        foreach (var group in expandedQuery.Groups)
        {
            Expression<Func<Case, bool>> groupPredicate =
                c => false;


            // At least one equivalent term in each
            // group must match a searchable field.

            foreach (var term in group.Terms)
            {
                if (string.IsNullOrWhiteSpace(
                    term.NormalizedTerm))
                {
                    continue;
                }

                var termPredicate =
                    BuildTermPredicate(term.NormalizedTerm);

                groupPredicate = CombineOr(
                    groupPredicate,
                    termPredicate);
            }

            query = query.Where(groupPredicate);
        }

        return query;
    }


    private static Expression<Func<Case, bool>>
        BuildTermPredicate(string term)
    {
        return c =>

            // Case title

            EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.Title),
                SearchCollation)
            .Contains(term)


            // Problem description

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.ProblemDescription),
                SearchCollation)
            .Contains(term)


            // Error message

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.ErrorMessage),
                SearchCollation)
            .Contains(term)


            // Root cause

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.RootCause),
                SearchCollation)
            .Contains(term)


            // Solution

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.Solution),
                SearchCollation)
            .Contains(term)


            // Troubleshooting steps

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.TroubleshootingSteps),
                SearchCollation)
            .Contains(term)


            // SQL scripts

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.SqlScript),
                SearchCollation)
            .Contains(term)


            // Code explanation

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.CodeExplanation),
                SearchCollation)
            .Contains(term)


            // Verification steps

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.VerificationSteps),
                SearchCollation)
            .Contains(term)


            // Warnings and risks

            || EF.Functions.Collate(
                SearchDatabaseFunctions.NormalizeSearchText(
                    c.CurrentPublishedRevision!.WarningsAndRisks),
                SearchCollation)
            .Contains(term)


            // Case keywords

            || c.CurrentPublishedRevision!.Keywords.Any(k =>
                EF.Functions.Collate(
                    SearchDatabaseFunctions.NormalizeSearchText(
                        k.DisplayKeyword ?? k.NormalizedKeyword),
                    SearchCollation)
                .Contains(term));
    }


    /// <summary>
    /// Combines two predicates without Expression.Invoke,
    /// keeping the resulting expression suitable
    /// for EF Core SQL translation.
    /// </summary>
    private static Expression<Func<T, bool>> CombineOr<T>(
        Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        var parameter = left.Parameters[0];

        var visitor = new ReplaceParameterVisitor(
            right.Parameters[0],
            parameter);

        var rightBody = visitor.Visit(right.Body)!;

        return Expression.Lambda<Func<T, bool>>(
            Expression.OrElse(left.Body, rightBody),
            parameter);
    }


    private sealed class ReplaceParameterVisitor
        : ExpressionVisitor
    {
        private readonly ParameterExpression _source;

        private readonly ParameterExpression _target;


        public ReplaceParameterVisitor(
            ParameterExpression source,
            ParameterExpression target)
        {
            _source = source;
            _target = target;
        }


        protected override Expression VisitParameter(
            ParameterExpression node)
        {
            return node == _source
                ? _target
                : base.VisitParameter(node);
        }
    }
}

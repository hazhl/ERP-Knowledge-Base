
namespace ErpKnowledgeBase.Api.Services.Search;

/// <summary>
/// Provides mappings to SQL Server search functions.
/// These methods are intended for EF Core queries only.
/// </summary>
public static class SearchDatabaseFunctions
{
    public static string NormalizeSearchText(string? text)
    {
        throw new NotSupportedException(
            "This function must be executed in SQL Server.");
    }
}

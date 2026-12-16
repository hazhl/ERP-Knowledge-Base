
using ErpKnowledgeBase.Api.Entities;

namespace ErpKnowledgeBase.Api.Services.Search.Models;

/// <summary>
/// Internal projection used to rank published cases.
/// </summary>
public class RankedCase
{
    public Case Case { get; set; } = null!;

    public decimal Score { get; set; }
}

using Microsoft.AspNetCore.Identity;
using ErpKnowledgeBase.Api.Enums;

namespace ErpKnowledgeBase.Api.Entities;

public class User : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    public AccountStatus AccountStatus { get; set; }
        = AccountStatus.Pending;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;
}
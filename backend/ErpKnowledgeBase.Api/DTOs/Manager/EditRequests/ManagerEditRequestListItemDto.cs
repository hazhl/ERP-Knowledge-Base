
using ErpKnowledgeBase.Api.DTOs.EditRequests;

namespace ErpKnowledgeBase.Api.DTOs.Manager.EditRequests;

/// <summary>
/// Represents an edit request summary with
/// manager-only authorship and requester information.
/// </summary>
public class ManagerEditRequestListItemDto
    : EditRequestListItemDto
{
    // Original case author

    public string AuthorUserId { get; set; }
        = string.Empty;

    public string AuthorName { get; set; }
        = string.Empty;

    public string? AuthorEmail { get; set; }


    // Employee who submitted the proposal

    public string RequestedByUserId { get; set; }
        = string.Empty;

    public string RequestedByName { get; set; }
        = string.Empty;

    public string? RequestedByEmail { get; set; }


    // Proposed ERP module

    public int ModuleId { get; set; }

    public string ModuleName { get; set; }
        = string.Empty;

    public string? ModuleArabicName { get; set; }


    // Reviewing manager, if already reviewed

    public string? ReviewedByUserId { get; set; }

    public string? ReviewedByName { get; set; }

    public string? ReviewedByEmail { get; set; }


    // Available review actions

    public bool CanApprove { get; set; }

    public bool CanReject { get; set; }
}
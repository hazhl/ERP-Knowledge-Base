# ERP Knowledge Base — API Design

**Baseline:** Milestone 10, 15 December 2026  
**Status:** Development API; manager review implementation locally tested (developer-reported), pending source-control verification.

## 1. Purpose and conventions

This document describes the desktop client's HTTP contract. See [System Design](System-Design.md) for architecture, [Database Design](Database-Design.md) for persistence, and [Testing](Testing.md) for verification. Controller routes and DTO definitions are authoritative for exact serialization and validation; keep generated OpenAPI aligned with them.

- Local development base URL: `http://localhost:5267`. Shared deployment must use the configured HTTPS API URL.
- JSON request bodies use `Content-Type: application/json`; examples use camelCase. Dates are UTC; statuses are strings. Case, revision and request IDs are positive integers; Identity user IDs are strings.
- Send `Authorization: Bearer <accessToken>` for protected operations. The login endpoint issues ASP.NET Core Identity bearer tokens (opaque, not JWTs). Do not log credentials or tokens. Obtain fresh credentials after expiry or invalidation. A refresh or logout endpoint is not documented as implemented.
- `ActiveStaffRole` permits active employees or managers; `ManagerOnly` requires an active manager. Employee proposal and personal request endpoints exclude managers, including dual-role managers. Resource ownership is derived from the authenticated principal.
- Employee responses must not reveal other contributors' or reviewers' identities; manager-specific responses may include authorized identities. Do not expose password hashes, security stamps or attachment bytes in case responses.

### Pagination

Case list, personal requests and manager pending queue accept `page` (default 1) and `pageSize` (default 20, range 1–100). Invalid values or offsets beyond `Int32.MaxValue` return 400. Responses contain `items`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasPreviousPage`, `hasNextPage`. Empty pages are valid. Counts and items can differ briefly during concurrent changes. Personal requests are newest-first; manager pending requests oldest-first, using request ID as a tie-breaker.

## 2. Endpoint catalog

`Staff` = ActiveStaffRole; `Employee` = active employee excluding managers; `Manager` = ManagerOnly. Success codes below describe the current implementation contract; local Milestone 10 code is based on the agreed implementation rather than a remote source inspection.

| Method | Route | Access | Success | Purpose |
|---|---|---|---|---|
| POST | `/api/auth/register` | Anonymous | 202 | Submit registration |
| POST | `/api/auth/login` | Anonymous | 200 | Obtain bearer credentials |
| GET | `/api/auth/me` | Staff | 200 | Current user profile |
| GET | `/api/manager/registrations/pending` | Manager | 200 | Pending registration queue |
| POST | `/api/manager/registrations/{id}/approve` | Manager | 200 | Approve registration |
| POST | `/api/manager/registrations/{id}/reject` | Manager | 200 | Reject registration |
| GET | `/api/manager/users` | Manager | 200 | Employee accounts |
| GET | `/api/manager/users/{id}` | Manager | 200 | Employee account details |
| POST | `/api/manager/users/{id}/deactivate` | Manager | 200 | Deactivate employee |
| POST | `/api/manager/users/{id}/reactivate` | Manager | 200 | Reactivate approved employee |
| GET | `/api/modules` | Staff | 200 | Active ERP modules |
| POST | `/api/cases` | Staff | 201 | Create and publish case |
| GET | `/api/cases` | Staff | 200 | List published cases |
| GET | `/api/cases/{id}` | Staff | 200 | Current published documentation |
| PUT | `/api/cases/{id}` | Staff, resource rules | 200 | Direct edit and publish |
| GET | `/api/cases/{id}/revisions` | Staff | 200 | Published revision history |
| GET | `/api/cases/{id}/revisions/{revisionId}` | Staff | 200 | Published revision details |
| POST | `/api/cases/{id}/edit-requests` | Employee, non-owner | 201 | Submit unpublished proposal |
| GET | `/api/edit-requests/my` | Employee | 200 | Personal request history |
| GET | `/api/edit-requests/{id}` | Employee, requester only | 200 | Personal request details |
| GET | `/api/manager/edit-requests/pending` | Manager | 200 | Review queue |
| GET | `/api/manager/edit-requests/{id}` | Manager | 200 | Full review details |
| POST | `/api/manager/edit-requests/{id}/approve` | Manager | 200 | Publish proposal |
| POST | `/api/manager/edit-requests/{id}/reject` | Manager | 200 | Reject proposal |

## 3. Authentication and account management

Registration accepts `fullName`, `email`, `password`. Validate the configured work email domain and Identity password policy; duplicate email returns 409. Success returns `status: Pending` and a message. Login accepts `email`, `password`; invalid credentials, unavailable accounts or unauthorized roles return 401. `/api/auth/me` returns `id` (not `userId`), `fullName`, `email`, `accountStatus`, `roles`.

Registration queue returns request ID, requester ID, full name, email, submitted time and status. Approve needs no body; reject accepts `decisionNote`. Decision returns registration request ID, status, account status and message. Only pending registrations may be decided; approval assigns Employee role atomically with the decision and audit event.

Employee account reads return `id`, `fullName`, `email`, `accountStatus`, `createdAtUtc`; managers are excluded. Deactivation/reactivation require no body, preserve history, update the security stamp and return prior/new status, ID, name and message. Self-management and manager targets are prohibited; reactivation requires prior approval. Missing targets return 404; invalid transitions return 409.

Modules return `moduleId`, `name`, `arabicName` for active modules ordered by name.

## 4. Case documentation contract

Create, direct update and proposal submission share the documentation payload:

| JSON field | Required | Validation |
|---|---|---|
| `title` | Yes | 300 characters max |
| `moduleId` | Yes | Positive, active module |
| `problemDescription`, `troubleshootingSteps`, `solution`, `verificationSteps` | Yes | 20,000 characters each |
| `rootCause`, `codeExplanation` | No | 20,000 each |
| `errorMessage`, `warningsAndRisks` | No | 10,000 each |
| `sqlScript` | No | 100,000; text only, never executed |
| `erpVersion` | No | 100 |
| `keywords` | Yes | 1–30 nonblank unique terms, max 200 characters each; trimmed and normalized for uniqueness |
| `relatedCaseIds` | No | Up to 50 unique positive IDs referencing published cases; no self-reference |
| `baseRevisionId` | Update/proposal only | Positive ID of revision originally opened |

Example create body:

```json
{
  "title": "Invoice total mismatch",
  "moduleId": 1,
  "problemDescription": "Displayed total differs from expected total.",
  "troubleshootingSteps": "Compare line totals and payment totals.",
  "solution": "Correct the verified configuration issue.",
  "verificationSteps": "Recalculate and confirm matching totals.",
  "keywords": ["Invoice", "Totals"],
  "relatedCaseIds": []
}
```

Use an actual active module ID from `/api/modules`. For updates and proposals include the complete documentation and `baseRevisionId`; this is not a partial PATCH contract.

Case creation returns case ID, revision ID, title, version number, publication time, ownership flag and message; Location identifies the case details route. List items include current revision identity, title, module, problem summary, version, timestamps, ownership and keywords. Details include full documentation, related published cases and attachment metadata. Manager reads can expose authorship; employee reads do not expose other authors. History and individual revision reads expose published revisions only, including for managers.

Direct edits are allowed for owners and eligible managers. A manager editing another user's case must first resolve any pending request; owners may still edit. The base must equal the current revision; successful edits create a new published snapshot, preserve ownership and prior history, and notify the owner when another manager edits their case. A stale base returns 409.

## 5. Employee edit requests

`POST /api/cases/{id}/edit-requests` accepts the full update payload. Only non-owner employees may submit; the case must have no pending proposal and the base must be current. Returns 201 with `editRequestId`, `caseId`, `baseRevisionId`, `proposedRevisionId`, status and a Location pointing to the requester's detail route. No publication occurs.

`GET /api/edit-requests/my` optionally accepts `status=Pending|Approved|Rejected` (case-insensitive) plus pagination. Invalid status returns 400. The detail route returns 404 for another employee's request or a nonexistent request. Both routes exclude managers.

Common summary fields: `editRequestId`, `caseId`, `currentCaseTitle`, `proposedTitle`, `baseRevisionId`, `baseVersionNumber`, `proposedRevisionId`, `currentRevisionId`, `currentVersionNumber`, `status`, `isOutdated`, `submittedAtUtc`, `reviewedAtUtc`, `decisionNote`. `isOutdated` is true only when Pending and the base differs from the current revision. Review time and feedback may be null.

Details add `baseRevision` and `proposedRevision` snapshots. Each includes revision ID, nullable publication version/time, submission time, module information, complete documentation, keywords, related cases and attachment metadata (`attachmentId`, `displayFileName`, `contentType`, `sizeBytes`, `uploadedAtUtc`). Related case titles/modules reflect current publication; historical association IDs are retained. No binary data or contributor identity is present in these snapshots.

## 6. Manager review (Milestone 10)

The pending queue returns common request summary fields plus author, requester and reviewer user IDs/names/emails, proposed module fields, `canApprove` and `canReject`. Reviewer fields are null for pending records. The detail route accepts any request status and adds base/current contributor identity fields and `baseRevision`, `proposedRevision`, `currentRevision` snapshots.

| State | `isOutdated` | `canApprove` | `canReject` |
|---|---|---|---|
| Pending, base current | false | true | true |
| Pending, base stale | true | false | true |
| Approved or Rejected | false | false | false |

These flags are advisory, not authorization or a guarantee of success. Decision endpoints revalidate all conditions in the write transaction; an inactive proposed module can also block approval. Separate snapshot queries may observe concurrent changes; clients should reload after a conflict.

Approval accepts `{}` or an object with optional `decisionNote` (maximum 2,000 characters). Blank approval feedback becomes null. Rejection requires a nonblank `decisionNote` of at most 2,000 characters. Send a JSON object even for approval without feedback.

```json
{"decisionNote":"The revised troubleshooting steps require further verification."}
```

Approval publishes the existing proposed snapshot, increments its published version and advances the case pointer without changing original ownership. Rejection preserves the current pointer and leaves the proposal unpublished. Both operations record the reviewer, UTC decision timestamp, feedback, exactly one requester notification and one successful audit event atomically. Only Pending can transition to a terminal state. Outdated requests must be rejected, not approved or reopened.

Decision response fields: `editRequestId`, `caseId`, `status`, `baseRevisionId`, `proposedRevisionId`, `currentRevisionId`, `currentVersionNumber`, `publishedRevisionId`, `publishedVersionNumber`, `publishedAtUtc`, `reviewedAtUtc`, `decisionNote`, `notificationId`, `message`. Publication fields are null on rejection (serialization may omit nulls depending on configuration).

## 7. Errors and client recovery

| HTTP | Meaning / client behavior |
|---|---|
| 400 | Invalid input; show field validation or message |
| 401 | Missing/expired/invalid authentication; sign in again |
| 403 | Authenticated but forbidden by role, account or resource policy |
| 404 | Missing or intentionally inaccessible resource; unpublished revisions excluded from ordinary history |
| 409 | Business or concurrency conflict; reload current state before deciding whether to retry |
| 500 | Unexpected failure; show a safe generic message, inspect protected server logs |

Validation errors may use ASP.NET Core validation problem details; application errors commonly contain `message` and sometimes `code`. Do not assume every response includes a code. Known conflict codes:

| Code | Meaning |
|---|---|
| `CASE_EDIT_REQUEST_PENDING` | Pending proposal already exists; manager direct-edit conflict may include `pendingEditRequestId`, employee response must not |
| `CONCURRENT_OPERATION_CONFLICT` | Concurrent write interrupted operation, including SQL deadlock |
| `DATABASE_RECORD_CONFLICT` | Database uniqueness conflict |
| `EDIT_REQUEST_ALREADY_REVIEWED` | Request already decided |
| `EDIT_REQUEST_OUTDATED` | Manager approval blocked by changed base |
| `CASE_REVISION_INCONSISTENT` | Required revision missing or invalid |
| `PROPOSED_REVISION_ALREADY_PUBLISHED` | Proposal already published unexpectedly |
| `MODULE_INACTIVE` | Proposed module is inactive |
| `REVISION_VERSION_LIMIT` | Published version cannot be incremented |

A failed write must not be assumed successful. Reload before retrying; never blindly replay a decision after an ambiguous transport failure. SQL deadlock/uniqueness handling is specific to known conflicts; unrelated errors must not be disguised as 409.

## 8. Scope and remaining work

Notification records are created, but personal notification list/count/read endpoints are Milestone 11. Search/filtering, attachment upload/download, manager audit querying, and final security validation remain upcoming. PDF export is subject to scope approval. No unimplemented route is advertised here. Exact Milestone 10 contracts should be checked against the committed controller and OpenAPI after the push.

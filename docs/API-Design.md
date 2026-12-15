# ERP Knowledge Base — API Design

**Baseline:** Milestone 11, 15 December 2026  
**Status:** Development API; notification implementation and integration tests completed locally (developer-reported); Milestone 11 commit pending.

## 1. Purpose and conventions

This document describes the desktop client's HTTP contract. See [System Design](System-Design.md) for architecture, [Database Design](Database-Design.md) for persistence, and [Testing](Testing.md) for verification. Controller routes and DTO definitions are authoritative for exact serialization and validation; keep generated OpenAPI aligned with them.

- Local development base URL: `http://localhost:5267`. Shared deployment must use the configured HTTPS API URL.
- JSON request bodies use `Content-Type: application/json`; examples use camelCase. Dates are UTC; statuses are strings. Case, revision and request IDs are positive integers; Identity user IDs are strings.
- Send `Authorization: Bearer <accessToken>` for protected operations. The login endpoint issues ASP.NET Core Identity bearer tokens (opaque, not JWTs). Do not log credentials or tokens. Obtain fresh credentials after expiry or invalidation. A refresh or logout endpoint is not documented as implemented.
- `ActiveStaffRole` permits active employees or managers; `ManagerOnly` requires an active manager. Employee proposal and personal request endpoints exclude managers, including dual-role managers. Resource ownership is derived from the authenticated principal.
- Employee responses must not reveal other contributors' or reviewers' identities; manager-specific responses may include authorized identities. Do not expose password hashes, security stamps or attachment bytes in case responses.

### Pagination

Case list, personal requests, manager pending queue and notifications accept `page` (default 1) and `pageSize` (default 20, range 1–100). Invalid values or offsets beyond `Int32.MaxValue` return 400. Responses contain `items`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasPreviousPage`, `hasNextPage`. Empty pages are valid. Counts and items can differ briefly during concurrent changes. Personal requests are newest-first; manager pending requests oldest-first, using request ID as a tie-breaker.

## 2. Endpoint catalog

`Staff` = ActiveStaffRole; `Employee` = active employee excluding managers; `Manager` = ManagerOnly. Success codes below describe the current implementation contract; Milestone 11 contracts reflect the agreed local implementation and developer-reported tests.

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
| GET | `/api/notifications` | Staff, recipient only | 200 | Personal notification inbox |
| GET | `/api/notifications/unread-count` | Staff, recipient only | 200 | Total unread count |
| PATCH | `/api/notifications/{id}/read` | Staff, recipient only | 200 | Mark one notification read |
| PATCH | `/api/notifications/read-all` | Staff, recipient only | 200 | Mark all personal notifications read |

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

## 7. Personal notifications

All four endpoints require `ActiveStaffRole`. Every query and update is scoped to the authenticated recipient ID, including for managers. No recipient ID is accepted from the client. Another user's notification and a missing notification both return 404 on the individual read endpoint. Anonymous calls return 401; valid tokens for deactivated accounts are denied by the active-account policy.

### Inbox and unread count

`GET /api/notifications?page=1&pageSize=20&unreadOnly=false` returns the standard pagination envelope plus `unreadCount`. `unreadOnly` defaults to false; true filters to rows with null `readAtUtc`. Invalid Boolean values or pagination return 400. Order is descending `createdAtUtc`, then descending `notificationId`. `totalCount` counts matching records; `unreadCount` counts all unread personal records independent of pagination. Separate queries may briefly disagree during concurrent activity.

`NotificationDto` fields:

| Field | Type / meaning |
|---|---|
| `notificationId` | Integer, notification identifier |
| `type` | Stable string event type |
| `title`, `message` | Standard English display text generated by API |
| `caseTitle` | Nullable historical associated revision title |
| `decisionNote` | Nullable original manager feedback |
| `caseId`, `editRequestId`, `revisionId` | Nullable integer navigation references |
| `publishedVersionNumber` | Nullable integer associated published version |
| `createdAtUtc` | UTC creation timestamp |
| `readAtUtc` | Nullable UTC read timestamp |
| `isRead` | Boolean derived from non-null read timestamp |

No author, reviewer or recipient identity fields are exposed. Free-text feedback is not automatically anonymized. The desktop client can localize standard messages using `type`; preserve original feedback. Historical titles come from the proposed revision or the manager-published revision, not the latest case title.

| Type | Navigation target | Reference contract |
|---|---|---|
| `EditRequestApproved` | `GET /api/edit-requests/{editRequestId}` | Case and request IDs, published version, optional note; revision ID null |
| `EditRequestRejected` | `GET /api/edit-requests/{editRequestId}` | Case and request IDs, required feedback; revision ID and published version null |
| `CaseUpdatedByManager` | `GET /api/cases/{caseId}/revisions/{revisionId}` | Case and published revision IDs, version; edit request ID and note null |

`GET /api/notifications/unread-count` returns `{"unreadCount": 3}` (illustrative). Zero is a valid result. This lightweight endpoint supports future polling; no push transport is implemented.

### Read operations

Both PATCH operations require no request body. `PATCH /api/notifications/{id}/read` returns 400 for nonpositive integer IDs, 404 for missing or foreign records, and 200 for an owned record regardless of previous read status.

```json
{"notificationId":6,"readAtUtc":"2026-12-15T12:30:00Z","isRead":true,"unreadCount":2}
```

`PATCH /api/notifications/read-all` returns the number of rows newly marked read and a separately queried remaining unread count:

```json
{"updatedCount":2,"unreadCount":0}
```

Both use atomic conditional SQL updates through EF Core `ExecuteUpdateAsync`, scoped to the recipient and `ReadAtUtc IS NULL`. Previously read timestamps are preserved; concurrent individual reads return the same stored timestamp. Bulk updates share a UTC timestamp for newly updated rows. Repeating bulk read returns zero updated rows if no new unread records exist. New arrivals can change the returned count; do not assume it must be zero. Read operations do not generate audit events. No deletion or mark-unread endpoint exists. Decision notification creation remains transactional with the originating case operation.

## 8. Errors and client recovery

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

## 9. Scope and remaining work

Personal notification list/count/read endpoints are implemented through Milestone 11. Search/filtering, attachment upload/download, manager audit querying, and final security validation remain upcoming. PDF export is subject to scope approval. No unimplemented route is advertised here. Check the committed Milestone 11 controller and OpenAPI after the push.

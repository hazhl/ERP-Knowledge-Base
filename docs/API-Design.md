# ERP Knowledge Base — API Design

**Baseline:** Milestone 15, 16 December 2026  
**Status:** Development API; search, attachment, audit and dashboard implementation/build developer-reported. Comprehensive runtime and security verification deferred.

## 1. Purpose and conventions

This document describes the desktop client's HTTP contract. See [System Design](System-Design.md) for architecture, [Database Design](Database-Design.md) for persistence, and [Testing](Testing.md) for verification. Controller routes and DTO definitions are authoritative for exact serialization and validation; keep generated OpenAPI aligned with them.

- Local development base URL: `http://localhost:5267`. Shared deployment must use the configured HTTPS API URL.
- JSON request bodies use `Content-Type: application/json`; examples use camelCase. Dates are UTC; statuses are strings. Case, revision and request IDs are positive integers; Identity user IDs are strings.
- Send `Authorization: Bearer <accessToken>` for protected operations. The login endpoint issues ASP.NET Core Identity bearer tokens (opaque, not JWTs). Do not log credentials or tokens. Obtain fresh credentials after expiry or invalidation. A refresh or logout endpoint is not documented as implemented.
- `ActiveStaffRole` permits active employees or managers; `ManagerOnly` requires an active manager. Employee proposal and personal request endpoints exclude managers, including dual-role managers. Resource ownership is derived from the authenticated principal.
- Employee responses must not reveal other contributors' or reviewers' identities; manager-specific responses may include authorized identities. Do not expose password hashes, security stamps or attachment bytes in case responses.

### Pagination

Case list, personal requests, manager pending queue, notifications and manager audit logs accept `page` (default 1) and `pageSize` (default 20, range 1–100). Invalid values or offsets beyond `Int32.MaxValue` return 400. Responses contain `items`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasPreviousPage`, `hasNextPage`. Empty pages are valid. Counts and items can differ briefly during concurrent changes. Personal requests are newest-first; manager pending requests oldest-first, using request ID as a tie-breaker.

## 2. Endpoint catalog

`Staff` = ActiveStaffRole; `Employee` = active employee excluding managers; `Manager` = ManagerOnly. Success codes below describe the current implementation contract; Milestone 11 notification tests are developer-reported; Milestones 12, 13 and 15 contracts reflect the local implementation, pending comprehensive verification.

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
| POST | `/api/cases` | Staff | 201 | Create and publish case; JSON or multipart |
| GET | `/api/cases` | Staff | 200 | Browse and search current published cases; filter, rank, sort and paginate |
| GET | `/api/cases/{id}` | Staff | 200 | Current published documentation |
| PUT | `/api/cases/{id}` | Staff, resource rules | 200 | Direct edit and publish; JSON or multipart |
| GET | `/api/cases/{id}/revisions` | Staff | 200 | Published revision history |
| GET | `/api/cases/{id}/revisions/{revisionId}` | Staff | 200 | Published revision details |
| POST | `/api/cases/{id}/edit-requests` | Employee, non-owner | 201 | Submit unpublished proposal; JSON or multipart |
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
| GET | `/api/attachments/{id}/download` | Staff, revision access | 200 | Download file |
| GET | `/api/attachments/{id}/preview` | Staff, revision access | 200 | Preview approved image |
| GET | `/api/manager/audit-logs` | Manager | 200 | Search, filter and paginate audit events |
| GET | `/api/manager/audit-logs/{id}` | Manager | 200 | Individual audit event with metadata |
| GET | `/api/manager/dashboard` | Manager | 200 | Administrative statistics and recent activity |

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

### Bilingual case search and filtering (Milestone 12)

`GET /api/cases` extends the existing list route; no separate search route is required. All query parameters are optional.

| Parameter | Default | Validation / behavior |
|---|---|---|
| `search` | null | Maximum 500 characters and 20 normalized whitespace-separated tokens |
| `moduleId` | null | Positive integer; matches the current revision's module |
| `erpVersion` | null | Maximum 100 characters; normalized exact comparison when nonblank |
| `sortBy` | Automatic | `relevance`, `newest`, `oldest`, `title` (trimmed, case-insensitive; maximum 20 characters) |
| `page` | 1 | Positive integer; calculated offset must fit Int32 |
| `pageSize` | 20 | Integer from 1 to 100 |

Examples (URL-encode query values in the client):

```http
GET /api/cases
GET /api/cases?search=invoice&moduleId=1
GET /api/cases?search=cost%20center&sortBy=relevance&page=1&pageSize=20
GET /api/cases?erpVersion=10.0&sortBy=oldest
```

Arabic, English and mixed-language queries are normalized and expanded using active `SearchConcepts` and `SearchTerms`. The initial seeded vocabulary contains 108 concepts and 518 terms. This is a curated terminology dictionary, not an automatic translator or AI search service. Normalization preserves original stored documentation; it removes selected Arabic diacritics and tatweel, standardizes Alef variants, collapses whitespace and normalizes capitalization. Unknown expressions remain literal search terms. Longest known whitespace-delimited phrases are matched first; repeated expressions and identical nonempty concept sets are merged. Ambiguous dictionary expressions expand across their associated active concepts.

Distinct search groups use AND matching; alternatives and searchable fields within a group use OR. Different groups may match different fields. Searchable fields are title, keywords, problem description, error message, root cause, solution, troubleshooting steps, SQL script, code explanation, verification steps and warnings/risks. Matching is designed as normalized literal substring comparison, including punctuation and SQL identifiers; wildcard behavior requires runtime verification. Version filtering uses normalized equality, not substring matching. Module and version filters are combined with search using AND. Only the current published revision of each case is considered; historical, pending and rejected revisions are excluded for both roles.

Expansion prioritizes original expressions, then higher-weight equivalents, then ordinal term order. Each group is limited to 12 alternatives (including originals); excess dictionary alternatives may be omitted. More than 12 distinct original expressions in one group, or more than 60 total retained terms across groups, results in HTTP 400. Invalid query parameters also return 400. Empty normalized input browses without dictionary expansion. A nonexistent positive module ID or a nonmatching version yields an empty result set rather than a resource lookup error.

#### Relevance and ordering

| Field | Exact score | Partial score |
|---|---:|---:|
| Title | 100 | 70 |
| Keyword | 60 | 40 |
| Error message | — | 35 |
| Problem description | — | 25 |
| Root cause, solution, SQL script (each) | — | 20 |
| Troubleshooting steps, code explanation (each) | — | 15 |
| Verification steps, warnings/risks (each) | — | 5 |

Multiply base scores by 1.0 for original expressions, 0.9 for dictionary equivalents, or 0.8 for alternative synonyms. Sum the highest weighted match per field per distinct group; repeated occurrences, multiple equivalent matches and exact/partial matches within the same field/group do not contribute multiple times. Keyword matches are capped at the best keyword contribution per group. The resulting decimal score is a ranking value, not a percentage.

Default ordering is relevance when normalized search groups exist, otherwise newest publication. Explicit relevance without search falls back to newest. Relevance sorts by descending score, publication timestamp and case ID. Newest sorts by descending publication timestamp and case ID; oldest sorts by ascending publication timestamp and case ID; title sorts by stored title under the database collation, then ascending case ID. Count matching cases before pagination. Filtering, ranking, sorting and pagination are designed to execute in SQL Server via EF Core, using the mapped `dbo.NormalizeSearchText` function; actual translation and query performance remain to be verified. Separate count and page queries can observe concurrent changes.

#### Search response

The existing pagination envelope is retained. Additional response properties are `search` (trimmed original input or null), `moduleId`, `erpVersion` (trimmed original filter or null), `sortBy` (effective ordering) and `isSearchApplied` (whether normalized groups exist). Case list items add `relevanceScore` when searching, omitted during ordinary browsing. No match returns HTTP 200 with an empty `items` array, zero `totalCount` and `totalPages`. Out-of-range pages return an empty array with the applicable count metadata.

Authorization remains `ActiveStaffRole`. Employee responses omit manager-only author ID, name and email; managers receive authorized author information. Search results do not contain attachment bytes or unpublished revision content. Original free-text content is not automatically anonymized. The client should use URL-encoded parameters, reset pagination when criteria change and handle HTTP 400 validation responses. AI search is excluded until explicitly approved in the future.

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

Personal notification list/count/read endpoints are implemented through Milestone 11. Milestone 12 search/filtering and ranking implementation is reported complete locally; comprehensive runtime, authorization, SQL translation and performance tests (12.10) remain pending. Attachment submission and retrieval implementation is complete locally; attachment runtime/security verification remains pending. Manager audit retrieval and dashboard implementation/build are developer-reported through Milestone 15.7; integration verification (15.9) and final security validation remain pending. PDF export (Milestone 14) is deferred until after MVP by the decision dated 2026-12-16; PDF attachments remain supported. AI search remains excluded until further notice. Verify the committed Milestone 13 code and generated OpenAPI after the push; this document does not certify runtime behavior.

## Milestone 13 - Attachment management (2026-12-16)

### Submission contract

`POST /api/cases`, `PUT /api/cases/{id}` and `POST /api/cases/{id}/edit-requests` accept `application/json` (no new files) or `multipart/form-data`. Multipart form fields: `documentation` (JSON string representing the existing request DTO) and `files` (zero or more repeated file parts). The client lets its HTTP library generate the boundary. Both content types share business rules and transaction logic. Existing role, ownership, pending-proposal and base-revision checks remain applicable.

For update/proposal requests, `retainedAttachmentIds` is optional: omitted/null retains all base attachments, `[]` retains none, and an array of distinct positive IDs retains precisely those base files. IDs from other revisions are invalid. Final limits: 10 attachments, 10 MiB each and 50 MiB combined. Multipart request limit: 60 MiB including documentation and framing; verify hosting/form limits. New files use server-derived MIME type, basic content validation and SHA-256. Invalid uploads or selection return HTTP 400 (`INVALID_ATTACHMENT` or `INVALID_ATTACHMENT_SELECTION` where applicable); malformed documentation also returns 400. Oversized requests may be rejected by hosting infrastructure before controller execution. Create and update responses include `attachmentCount`; proposal response remains unchanged. No standalone upload or delete route.

### Retrieval contract

- `GET /api/attachments/{id}/download`: authorized file bytes, `application/octet-stream`, attachment content disposition with display filename.
- `GET /api/attachments/{id}/preview`: authorized PNG, JPEG or WebP bytes with matching server-assigned image MIME type and inline content disposition.

Both require active staff and revision-level access. Current/historical published files are available to all active staff. Pending/rejected proposals are requester/manager only. Return 404 for missing or inaccessible files, 400 for nonpositive IDs, 401/403 for authentication/policy failure, 415 for unsupported inline formats, and 500 for detected stored size inconsistency. Responses use `Cache-Control: private, no-store` and `X-Content-Type-Options: nosniff`. The client fetches bytes using bearer authorization (not query-string tokens) and revokes temporary preview object URLs when no longer needed. Existing metadata DTOs contain no bytes or uploader ID. No additional metadata endpoint is required.

OpenAPI must represent both request media types for each shared method/path. Verify generator support for content-type-specific actions; consolidate request-body descriptions or adjust API explorer configuration if duplicate operation conflicts occur. Checksum is generated on upload but not revalidated during retrieval. Basic signature checks are not malware scanning.

## Milestone 15 - Manager audit logs and dashboard (2026-12-16)

All three GET routes require `ManagerOnly` (active manager, valid bearer authentication) and return `Cache-Control: private, no-store` on successful controller responses. No request body, write routes, export routes or audit-on-read behavior. Anonymous/invalid authentication returns 401; valid but unauthorized accounts return 403. Actor identities are restricted to authorized manager responses. Render metadata as inert text, not HTML.

### Audit list: GET /api/manager/audit-logs

| Query parameter | Default | Validation and behavior |
|---|---|---|
| `search` | null | Up to 200 characters; literal substring across action, target type/ID, actor name/email |
| `actorUserId` | null | Up to 450 characters; equality filter |
| `action`, `targetType`, `targetId` | null | Each up to 100 characters; equality filters |
| `outcome` | null | Up to 50 characters; equality filter |
| `fromUtc` | null | DateTimeOffset; inclusive lower bound |
| `toUtc` | null | DateTimeOffset; exclusive upper bound; must be later than fromUtc if both supplied |
| `sortBy` | newest | newest or oldest; trimmed, case-insensitive, max 20 characters |
| `page` | 1 | Positive integer; offset must fit Int32 |
| `pageSize` | 20 | 1–100 |

Blank optional strings are ignored; nonblank values are trimmed. Specific filters combine with AND; general search uses OR across its fields. Comparisons follow SQL Server collation; no bilingual expansion or relevance ranking. Send explicit UTC or offset-aware dates and URL-encode query parameters. Invalid parameters return 400. Newest sorts by OccurredAtUtc descending, then AuditLogId descending; oldest reverses both. Empty or out-of-range pages return 200 with empty items. Separate count/page queries may differ briefly under concurrent activity.

Response: standard pagination envelope plus normalized `search`, `actorUserId`, `action`, `targetType`, `targetId`, `outcome`, UTC-converted `fromUtc`, `toUtc`, and effective `sortBy`. Each item contains `auditLogId` (Int64), nullable `actorUserId`, `actorName`, `actorEmail`, `action`, `targetType`, `targetId` (string), `outcome`, and `occurredAtUtc` (UTC). No metadata in list items. Actor details reflect current account values. For JavaScript clients, review precision handling if IDs ever exceed the safe integer range.

Known action strings: `InitialManagerProvisioned`, `RegistrationSubmitted`, `RegistrationApproved`, `RegistrationRejected`, `AccountDeactivated`, `AccountReactivated`, `CaseCreated`, `CaseUpdated`, `CaseUpdatedByManager`, `EditRequestSubmitted`, `EditRequestApproved`, `EditRequestRejected`. Filters are not restricted to this list. Existing records use `Success`; future outcomes may be supported. Login, failed attempts and routine reads are not currently audited.

### Audit details: GET /api/manager/audit-logs/{id}

Positive Int64 ID; 400 for nonpositive IDs, 404 for nonexistent IDs (nonmatching route values may also return 404). Returns the same item fields plus nullable `metadata` (plain text, not a JSON object). No credentials, tokens or file bytes may be included in metadata.

### Dashboard: GET /api/manager/dashboard

No query parameters required. Response fields:

| Field | Contract |
|---|---|
| `generatedAtUtc` | UTC timestamp captured at request start |
| `summary` | `activeEmployees`, `deactivatedEmployees`, `pendingRegistrations`, `publishedCases` |
| `editRequests` | `pending`, `approved`, `rejected`, `outdatedPending`, `total` (sum of the three statuses) |
| `casesByModule` | Array of `moduleId`, `moduleName`, nullable `moduleArabicName`, `caseCount` |
| `dailyActivity` | Seven entries: `date` (YYYY-MM-DD, UTC), `casesCreated`, `casesUpdated`, `editRequestsSubmitted`, `editRequestsApproved`, `editRequestsRejected` |
| `recentActivity` | Up to ten audit list items, newest first, no metadata |

Employee counts require Employee role and exclude Manager role even for dual-role accounts. Pending registrations are counted independently. Published cases have a current revision with both publication fields populated; count once per case under its current module. Module counts are descending by count then name and ID; omit zero-count modules. Edit request counts are all-time current statuses; outdated pending is the subset with base revision different from current pointer. Daily activity uses successful audit events from today and the prior six UTC calendar days through request start, ascending dates, zero-filled. Direct case updates combine `CaseUpdated` and `CaseUpdatedByManager`; approval is a separate series. Recent activity includes any recorded outcome through request start, ordered by time/ID descending. Summary counts and activity queries are separate and may observe concurrent changes. No real-time push or date-range customization in this MVP endpoint.

Runtime SQL translation, authorization, accuracy and performance must be tested independently before deployment. Frontend charts remain planned.

# ERP Knowledge Base — Database Design

**Status** · Finalized and Proposed for MVP
**Database** · Microsoft SQL Server  
**Data access** · ASP.NET Core API and Entity Framework Core  
**Related document** · [System Design](System-Design.md)

## 1. Overview

`Users` stores both employee and manager accounts. Role assignments determine who can review registrations, directly edit other users' cases, review employee proposals, and view author identities. ASP.NET Core Identity manages authentication and credentials. Configure its Entity Framework Core mapping to use the SQL table name `Users` for the user entity.

`Cases` gives each case a permanent ID. `CaseRevisions` stores the documentation from the case form. The case's current published revision determines which version employees see when they open it.

## 2. Entity relationship diagrams

In these diagrams, `||` means exactly one, `o|` means zero or one, `o{` means zero or many, and `|{` means one or many.

### Accounts and registration approvals

```mermaid
erDiagram
    Users ||--o{ AspNetUserRoles : "has assignments"
    AspNetRoles ||--o{ AspNetUserRoles : "is assigned through"
    Users ||--o{ RegistrationRequests : "submits"
    Users o|--o{ RegistrationRequests : "reviews"
```


### Cases, revisions, and edit requests

```mermaid
erDiagram
    Users ||--o{ Cases : "creates"
    Users ||--o{ CaseRevisions : "submits"
    Cases ||--|{ CaseRevisions : "has history"
    Cases o|--o| CaseRevisions : "points to current version"
    Cases ||--o{ CaseEditRequests : "receives"
    CaseRevisions ||--o{ CaseEditRequests : "is the base for"
    CaseRevisions ||--o| CaseEditRequests : "is proposed by"
    Users ||--o{ CaseEditRequests : "requests"
    Users o|--o{ CaseEditRequests : "reviews"
    CaseEditRequests o|--o| Notifications : "produces decision alert"
    CaseRevisions o|--o{ Notifications : "references manager update"
    Users ||--o{ Notifications : "receives"
```


### Documentation details and audit events

```mermaid
erDiagram
    Modules ||--o{ CaseRevisions : "categorizes"
    CaseRevisions ||--|{ CaseRevisionKeywords : "has keywords"
    CaseRevisions ||--o{ Attachments : "has files"
    CaseRevisions ||--o{ CaseRevisionRelatedCases : "links through"
    Cases ||--o{ CaseRevisionRelatedCases : "is linked to"
    Users ||--o{ Attachments : "uploads"
    Users o|--o{ AuditLogs : "performs action"
```


The current-version pointer can be empty while the case and its first revision are being written in the same transaction. Every committed case in the MVP has a current published revision.

## 3. Accounts and approvals

**PK** means primary key and **FK** means foreign key.

| Table | Columns and keys |
|---|---|
| `Users` | `Id` (PK), `Email` (Identity-managed work email), `NormalizedEmail` (unique for work-email accounts), `FullName`, `AccountStatus`, `CreatedAtUtc`, and credential fields managed by Identity. |
| `AspNetRoles` | `Id` (PK), `Name`, and Identity-managed role fields. The application uses `Employee` and `Manager`. |
| `AspNetUserRoles` | `UserId` (FK to `Users.Id`), `RoleId` (FK to `AspNetRoles.Id`). Together they form the PK. |
| `RegistrationRequests` | `RegistrationRequestId` (PK), `RequesterUserId` (FK to `Users.Id`), `Status`, `SubmittedAtUtc`, nullable `ReviewedByUserId` (FK to `Users.Id`), nullable `ReviewedAtUtc`, `DecisionNote`. |

| Record | States |
|---|---|
| User account | `Pending`, `Active`, `Rejected`, `Deactivated` |
| Registration request | `Pending`, `Approved`, `Rejected` |

1. Registration creates a pending account and a pending request.
2. An active manager approves or rejects the pending request. The API records the decision, reviewer, and time.
3. Approval activates the account and assigns the Employee role. Rejection leaves the account blocked.
4. Deactivation blocks protected access and preserves case history, audit records, and the original registration decision.

Leave the reviewer and review timestamp empty while the request is pending. Require both when recording a decision. Update the request only if its status is still Pending, so only one manager can decide it.

Write the registration decision, account status change, any role assignment, and the audit event in one transaction. Managers use the same account fields as employees. Provision the first manager through the controlled setup described in the system design.

## 4. Cases and documentation

### `Cases`

| Column | Purpose |
|---|---|
| `CaseId` | PK. Permanent ID used in case links and related cases. |
| `AuthorUserId` | FK to `Users.Id`. Identifies the original author for ownership checks. |
| `CreatedAtUtc` | When the case was created. |
| `CurrentPublishedRevisionId` | Identifies the current published revision of this case. |
| `RowVersion` | SQL Server `rowversion` used to detect concurrent updates. |

### `CaseRevisions`

| Column | Purpose |
|---|---|
| `RevisionId` | PK. Identifies one submitted version of the documentation. |
| `CaseId` | FK to `Cases.CaseId`. |
| `SubmittedByUserId` | FK to `Users.Id`. Identifies who submitted this revision. |
| `SubmittedAtUtc` | When the version was submitted. |
| `PublishedVersionNumber` | Version number within the case. Empty until publication. |
| `PublishedAtUtc` | Publication timestamp. Empty until publication. |

Each revision holds a complete snapshot of the case form.

| Form field | Required? | Storage |
|---|---|---|
| Title | Yes | `Title` |
| ERP module | Yes | `ModuleId` (FK to `Modules`) |
| Problem description | Yes | `ProblemDescription` |
| Error message | No | `ErrorMessage` |
| Root cause | No | `RootCause` |
| Solution | Yes | `Solution` |
| Troubleshooting steps | Yes | `TroubleshootingSteps` |
| SQL query or script | No | `SqlScript` |
| Explanation of the code | No | `CodeExplanation` |
| ERP version | No | `ErpVersion` |
| Verification steps | Yes | `VerificationSteps` |
| Warnings or risks | No | `WarningsAndRisks` |
| Keywords | At least one | One row per term in `CaseRevisionKeywords` |
| Attachments | No | One row per file in `Attachments` |
| Related cases | No | One row per link in `CaseRevisionRelatedCases` |

Use Unicode text for Arabic and English content. Long fields such as `SqlScript` can use `nvarchar(max)`. The application displays SQL snippets as text for reading and copying.

### Supporting tables

| Table | Columns and keys |
|---|---|
| `Modules` | `ModuleId` (PK), `Name`, optional `ArabicName`, `IsActive`. New submissions select an active module. Historical revisions retain their module reference. |
| `CaseRevisionKeywords` | `RevisionId` (FK), `NormalizedKeyword`, optional `DisplayKeyword`. PK is (`RevisionId`, `NormalizedKeyword`). |
| `CaseRevisionRelatedCases` | `RevisionId` (FK), `RelatedCaseId` (FK to `Cases`). Both columns form the PK. The API rejects self-links and validates that the target is published. |

Employees enter at least one keyword. The API trims and normalizes terms before saving them. A voucher case could use `cash sales voucher`, `zero total`, and `ACC_VOU_Vouchers`. Search also matches case content such as the title, error message, or problem description. Automatic keyword generation is outside this draft.

### Bilingual search terminology

The terminology dictionary is independent of case and revision ownership. It groups equivalent ERP expressions under language-independent concepts. The approved model is configured in EF Core; migration and initial seed application were reported complete in Milestone 12 (108 concepts, 518 terms).

```mermaid
erDiagram
    SearchConcepts ||--o{ SearchTerms : "groups equivalents"
```

| Table | Column | SQL Server type / constraint |
|---|---|---|
| `SearchConcepts` | `ConceptId` | int, PK |
| | `ConceptKey` | nvarchar(100), required, unique |
| | `Description` | nvarchar(500), nullable |
| | `IsActive` | bit, required |
| | `CreatedAtUtc` | datetime2, required |
| | `UpdatedAtUtc` | datetime2, nullable |
| `SearchTerms` | `SearchTermId` | int, PK |
| | `ConceptId` | int, required FK to SearchConcepts |
| | `Term` | nvarchar(200), required, original term |
| | `NormalizedTerm` | nvarchar(200), required, canonical lookup value |
| | `LanguageCode` | varchar(10), required, ar or en |
| | `IsSynonym` | bit, required, lower-priority synonym flag |
| | `IsActive` | bit, required |
| | `CreatedAtUtc` | datetime2, required |
| | `UpdatedAtUtc` | datetime2, nullable |

- `UX_SearchConcepts_ConceptKey`: unique concept key.
- `UX_SearchTerms_Concept_Language_Term`: unique (ConceptId, LanguageCode, NormalizedTerm).
- `IX_SearchTerms_NormalizedTerm`: lookup index for query expansion.
- `CK_SearchConcepts_ConceptKey`, `CK_SearchTerms_Term`, `CK_SearchTerms_NormalizedTerm`: reject empty or ordinary space-only strings. Application validation also rejects other whitespace-only values.
- `CK_SearchTerms_LanguageCode`: restricts MVP language codes to ar and en. FK deletion is restricted; disable terms/concepts via IsActive instead of routine deletion.
- Application initialization sets active status and UTC creation timestamps. Normalization and dictionary validation are application responsibilities. SQL collation determines database equality behavior; verify it against canonical term matching before seeding.
- One concept may contain multiple translations, plurals and phrases; a normalized term can belong to more than one concept when genuinely ambiguous. `IsSynonym` distinguishes lower-priority related expressions from equivalents.
- Controlled dictionary seeding must be repeatable and must not silently overwrite manually maintained terms. No changes to case revision content, ownership or current pointers are required for dictionary maintenance.
- Search applies only to current published revisions, using compatible normalized searchable text and literal matching. Milestone 12 uses the mapped SQL scalar function `dbo.NormalizeSearchText` for compatible normalization; SQL translation, normalization parity and performance remain to be verified. Existing text is preserved. No attachment bytes or private feedback are searched.

## 5. Edit requests and publication

An employee proposing an edit to another user's case creates an unpublished revision. An edit request records who proposed it and how the manager decided. An original author may directly publish a new revision even while a request is pending. An active manager may directly edit another user's case only if no request is pending; another manager's approval is not required. Manager owners retain ownership privileges. Direct edits preserve the original `AuthorUserId` and previous snapshots, and record the editor in `SubmittedByUserId`.

| `CaseEditRequests` column | Purpose |
|---|---|
| `EditRequestId` | PK. |
| `CaseId` | FK to the case being edited. |
| `RequestedByUserId` | FK to `Users.Id`. Identifies the person submitting the proposal. |
| `BaseRevisionId` | Identifies the published revision the proposal started from. |
| `ProposedRevisionId` | Identifies the proposed snapshot. Unique across requests. |
| `Status` | `Pending`, `Approved`, or `Rejected`. |
| `SubmittedAtUtc` | When the request was submitted. |
| `ReviewedByUserId` | FK to `Users.Id`. Identifies the reviewing manager. |
| `ReviewedAtUtc` | review timestamp. |
| `DecisionNote` | Manager feedback. Required and nonblank on rejection, optional on approval. |

### In-app review and notifications

The manager queue queries pending `CaseEditRequests`. **Review request** loads `BaseRevisionId` and `ProposedRevisionId` for the side-by-side comparison. A stale base blocks approval. The outdated request remains pending until a manager rejects it with explanatory feedback.

| `Notifications` column | Purpose |
|---|---|
| `NotificationId` | PK. |
| `RecipientUserId` | Required FK to `Users.Id`. The edit requester for a decision; the original case owner for a direct manager update. |
| `Type` | Required `nvarchar(50)`. `EditRequestApproved`, `EditRequestRejected`, or `CaseUpdatedByManager`. |
| `EditRequestId` | Nullable int FK to `CaseEditRequests.EditRequestId`. Required for decision types only. |
| `RevisionId` | Nullable int FK to `CaseRevisions.RevisionId`. Required for manager-update notifications only; identifies the newly published revision. |
| `CreatedAtUtc` | Required UTC timestamp when the notification was created. |
| `ReadAtUtc` | Optional timestamp set when the recipient marks it as read. |

The SQL Server check constraint `CK_Notifications_TypeReference` enforces the following combinations:

| Type | EditRequestId | RevisionId |
|---|---|---|
| `EditRequestApproved` | NOT NULL | NULL |
| `EditRequestRejected` | NOT NULL | NULL |
| `CaseUpdatedByManager` | NULL | NOT NULL |

Use a filtered unique index on `EditRequestId` (`WHERE [EditRequestId] IS NOT NULL`) to enforce at most one decision notification per edit request while permitting multiple manager-update notifications. Index `RevisionId` for its FK and (`RecipientUserId`, `CreatedAtUtc`) for inbox queries. All three notification FKs restrict deletion. The API enforces that the recipient and type match the actual decision or manager update; the check constraint alone cannot enforce cross-table business rules.

Use the stored request status and `DecisionNote` to display the outcome and rejection feedback. Manager-update messages are generated from the type and associated published revision and use a generic manager label. Only the recipient can retrieve or mark a notification as read. The API requires a nonblank rejection note, and a database check enforces the same invariant for rejected requests. Write the decision, notification, audit event, and any publication change in one transaction. A rejected proposal remains unpublished.

For a direct manager edit of another user's case, publish the revision, copy retained attachments, update the current pointer, insert the `CaseUpdatedByManager` audit event, and insert the owner notification in one transaction. The notification references the new revision, not an edit request. Own-case edits and failed updates create no manager-update notification.

### Walkthrough 

| Action | What the database records | What employees see |
|---|---|---|
| Hala publishes **Voucher total shows zero** | One case row and one revision row for version 1. The case points to version 1. | Version 1 |
| Hala updates her own solution | The case points to a newly published version 2. | Version 2. Version 1 remains in history. |
| A colleague proposes a clearer SQL explanation | A pending request links version 2 as the base to a new revision containing the proposed documentation. | Version 2 |
| A manager approves while version 2 is still current | The proposal becomes published version 3. The current pointer, review decision, notification, and audit event are written in one transaction. | Version 3 |
| A manager directly corrects the case | A new version 4 records the manager as submitter, preserves the original owner, and creates a manager-update audit event and owner notification referencing version 4. | Version 4; the owner receives a private notification. |

Rejection records the feedback, notifies the requester, preserves the proposed revision for authorized review and leaves the published version available. If the published version changes while a request is pending, the API blocks approval. After rejection with feedback, the requester can submit an updated proposal based on the current version.

### Database and API rules

- Enforce same-case references for the current, base, and proposed revisions using composite FKs to the alternate key (`CaseId`, `RevisionId`).
- Use a filtered unique index on (`CaseId`, `PublishedVersionNumber`) for rows with a published version number.
- Preserve the submitted content, keywords, related links, and attachment associations as a snapshot. Publication updates the revision's publication fields.
- Conditionally update the edit request only if its status is still Pending. If the update affects zero rows, roll back the decision transaction. Approval also checks the base revision and uses the case’s `RowVersion` to protect publication. Direct edits by owners and managers compare the submitted base revision with the current revision and use the same case concurrency protection. An original author's direct edit can make a pending proposal stale. Non-owner manager edits are blocked while pending; stale requests must be rejected with feedback before another proposal can be submitted.
- Read current case content through `CurrentPublishedRevisionId`. Search only current published revisions. Published history includes earlier published versions.
- Restrict deletes where user, case, and revision references preserve history. Store timestamps in UTC.

## 6. Attachments, anonymity, and auditing

### Attachments

`Attachments` stores `AttachmentId` (PK), `RevisionId` (FK to `CaseRevisions`.`RevisionId`), `FileContent` VARBINARY(MAX), `DisplayFileName`, `ContentType`, `SizeBytes`, `UploadedByUserId` (FK to `Users.Id`), `UploadedAtUtc`, and an optional checksum.

SQL Server stores the file bytes and metadata together in each attachment row. When a new revision carries forward an existing attachment, the API copies its bytes and metadata into a new row linked to the new revision. The earlier revision keeps its own attachment row. SQL Server backups include both the file bytes and metadata.

Case details and revision snapshots return attachment metadata; search/list responses do not return file bytes. When an employee opens a case, the app automatically fetches authorized image attachments for inline display. The API checks access to the associated revision before serving each file.

### Author anonymity

The API checks `AuthorUserId` to determine ownership. Direct editing is permitted to the original owner or an active manager when no request is pending on another user's case; employees cannot directly edit another user's case. Employee case responses omit author and contributor names, emails, and user IDs, including when a manager contributed a revision. The rule applies to case lists, search, published history, and attachment metadata. Employees can see whether they own a case. Authorized managers can access identities for review and auditing.

### Audit logs

`AuditLogs` stores `AuditLogId` (PK), optional `ActorUserId` (FK to `Users.Id`), `Action`, `TargetType`, `TargetId`, `Outcome`, `OccurredAtUtc`, and optional safe metadata. `TargetType` and `TargetId` identify the affected record.

Audit registrations, account decisions, deactivations, case publications, edit proposals, reviews, and relevant administrative changes. Use `CaseUpdated` for own-case edits and `CaseUpdatedByManager` for a manager's direct edit of another user's case. Restrict audit access to authorized managers. Exclude credentials, tokens, and file contents from audit metadata.

### Audit retrieval and dashboard aggregation (Milestone 15)

Reuse the existing `AuditLogs` table: `AuditLogId` is a bigint primary key; `ActorUserId` is nullable with restricted FK deletion; `Action`, `TargetType` and `TargetId` are required strings up to 100 characters; `Outcome` is required up to 50 characters; `Metadata` is nullable nvarchar(max). The existing `OccurredAtUtc` index supports chronological reads. Query with no tracking, project authorized actor details through the nullable user relationship, and order by timestamp and ID in the same direction. Names/emails are current user values, not historical snapshots. List queries exclude metadata; details retrieve it. No application update/delete operation is exposed for audit logs.

Dashboard aggregates use existing tables: `Users` joined through Identity role assignments for active/deactivated employees excluding managers; `RegistrationRequests` for pending registrations; `Cases` joined to the current published `CaseRevisions` and `Modules` for case totals/distribution; `CaseEditRequests` for status counts and pending base/current mismatch; `AuditLogs` for successful activity grouped by UTC date and action, and the latest ten events. Published counts require a current pointer and both publication fields; modules without published cases are omitted. Outdated requests are counted within Pending. Daily counts combine direct owner and manager case edits, separately from proposal decisions. Fill missing dates with zeros in the API. Separate reads are not a consistent database snapshot under concurrent writes.

No new table, column, index or migration is required for this milestone. Assess actual query plans and performance before introducing composite indexes or precomputed summaries. Protect audit storage from unauthorized privileged access; retention and backup requirements remain deployment decisions.

## 7. MVP verification

- [ ] A pending account has no protected access. An active manager can approve or reject its registration.
- [ ] A deactivated account loses protected access while its history remains available to authorized users.
- [ ] Publishing a case creates version 1. A direct author or manager edit creates a new published version and preserves the earlier one.
- [ ] A manager's edit of another user's case preserves `AuthorUserId`, records the manager as revision submitter, and creates an audit event and owner notification atomically.
- [ ] Notification type/reference constraints and the filtered unique edit-request index prevent invalid references and duplicate decision notifications.
- [ ] Own-case edits and failed edits create no manager-update notification.
- [ ] Pending and rejected proposals stay out of normal search and published history.
- [ ] Approval publishes a proposal only when its base remains current.
- [ ] A request can be decided once. Rejection requires feedback, and the notification is private to the requester and displays that feedback.
- [ ] Concurrent edits cannot silently overwrite a newer revision or publish duplicate version numbers.
- [ ] Historical revisions show their own keywords, related cases, and attachments.
- [ ] Case, history, search, and attachment responses preserve author anonymity for employees.
- [ ] Arabic text and SQL snippets display correctly. Downloads follow revision permissions.
- [ ] Manager audit pages and details match stored records, with no employee access or read-side mutations.
- [ ] Dashboard counts match authoritative tables; module totals reconcile and outdated pending counts never exceed pending totals.

## Additional database decisions — pending-request protection (2026-12-07)

- EF Core configures UX_CaseEditRequests_Pending as a filtered unique index on CaseId with filter [Status] = 'Pending'. Approved and rejected request history is unaffected. The migration must be included with the backend changes.
- Submission writes the proposed revision (PublishedVersionNumber and PublishedAtUtc both NULL), keywords, related links, copied attachment bytes and metadata, pending request and EditRequestSubmitted audit event in a single serializable transaction. Failure rolls back all writes and leaves CurrentPublishedRevisionId unchanged.
- Non-owner manager edits check for pending requests within their publication transaction. Original authors retain direct editing rights. Outdated requests remain Pending until rejected with feedback. IsOutdated is calculated by comparing BaseRevisionId with CurrentPublishedRevisionId for pending requests; no extra persisted status or column is required.
- Employee request listing scopes by RequestedByUserId, optionally filters Status, and sorts by SubmittedAtUtc descending then EditRequestId descending before pagination. Published historical detail validates both CaseId and RevisionId and excludes unpublished revisions. Related-case associations retain historical IDs; their displayed titles and modules are current.
- Verification includes the filtered unique index, cross-employee and simultaneous submissions, no orphan revisions on failure, attachment byte preservation, blocked manager edits, owner edits during pending requests, stale rejection and private request retrieval.

## Milestone 9 completion - snapshot retrieval and transaction integrity (2026-12-08)

- Retrieve private request details by the authenticated `RequestedByUserId` together with `EditRequestId`. Join the stored `BaseRevisionId` and `ProposedRevisionId` references to obtain both documentation snapshots; do not substitute the current published revision for either reference. Return attachment metadata only, excluding `FileContent` and uploader identities.
- Proposed publication fields remain NULL until approval. The reusable snapshot DTO uses nullable publication fields, not new database columns. `IsOutdated` is calculated only for Pending requests by comparing the base ID with `Cases.CurrentPublishedRevisionId`.
- Keep `UX_CaseEditRequests_Pending`, the filtered unique index on `CaseId` where `[Status] = 'Pending'`, as the database-level invariant. Serializable submission transactions and direct-edit checks remain necessary to enforce the business rules across tables.
- SQL Server error 1205 indicates a deadlock victim whose transaction has been rolled back by SQL Server. The API inspects nested SQL exceptions and returns HTTP 409. For duplicate key/unique constraint errors 2601 and 2627, the API explicitly rolls back the transaction and returns HTTP 409. No partial revision, copied attachment, edit request, or successful submission audit may survive a failed transaction. Identity value gaps after rollback are valid and do not indicate orphan records.
- Concurrent submissions must commit at most one pending request and its proposed revision per case, without modifying the published pointer. A successful proposal has exactly one `EditRequestSubmitted` audit event with the requester as actor; carried-forward attachment bytes and metadata must match the base snapshot. No schema migration is required for the Milestone 9 detail endpoint or deadlock-handling fix.
- Developer-reported Milestone 9 verification is complete. Manager decision transactions, actual approval/rejection publication behavior and notification creation remain upcoming. Database constraints and manual integration tests do not substitute for future automated regression tests.

## Milestone 13 - Attachment management (2026-12-16)

No attachment schema migration is required. Reuse `Attachments` with the existing revision and uploader foreign keys, revision index and VARBINARY(MAX) file storage. New uploads store server-derived MIME type, sanitized display filename, actual byte length, authenticated uploader, UTC upload time and a 64-character hexadecimal SHA-256 checksum (fits existing nullable 128-character column). No staging entity or table is introduced. Existing retained files preserve their metadata, original uploader/time and checksum, including legacy null checksums.

Create the revision and new attachment rows in the existing serializable submission transaction. For updates/proposals, validate retained IDs against the current base revision and enforce final count and combined size before writes. Copy only selected existing attachment rows inside SQL Server using parameterized statements, preserving bytes and metadata but assigning new attachment IDs and the new revision ID. Omitted/null retention means all base files; an empty array means none. Previous snapshots remain immutable. A failed submission rolls back new revisions, attachments, pointer changes and applicable workflow/audit/notification records. Proposal approval publishes its existing revision and attachments without another copy; rejection leaves its snapshot private.

Limits are enforced by the application, not additional database check constraints. Verify byte counts and hashes in SQL Server during integration tests. Monitor database/log/backup growth and rehearse restoration with attachments.

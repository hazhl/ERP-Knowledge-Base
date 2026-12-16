# ERP Knowledge Base — Project Requirements

## 1. Project scope

The ERP Knowledge Base will let employees record and find reusable ERP problem-solving cases. Managers will control account access, directly edit eligible published cases, review employee-proposed changes, and monitor activity.

The first release (MVP) should be a practical, usable knowledge base. It will focus on essential documentation, access control, review, and discovery rather than enterprise integrations or advanced automation.

## 2. MVP definition

### Included in the MVP

| Feature | MVP scope |
|---|---|
| Employee registration | Employees can register using their work email and submit an access request. |
| Manager account approval | A manager can approve or reject pending registration requests. |
| Login and logout | Approved users can securely sign in and out. |
| Employee and manager roles | Access and available actions depend on the user's role. |
| Create documentation | Active employees and managers can create and publish new cases to the knowledge base. |
| Edit own documentation | Employees and managers can edit cases they created; each edit publishes a new revision and preserves history, even while a proposal is pending. |
| Manager direct editing | Managers can directly edit eligible published cases without approval when no request is pending on another user's case. The original owner remains unchanged, and the manager is recorded as the revision submitter. |
| Request edits to another employee's documentation | Employees can submit proposed changes for review; the proposal remains unpublished until approval. Only one pending request per case is allowed. |
| Manager review | Managers open pending requests in an in-app review queue and compare the published version the employee started from with the proposed version side by side. Approval publishes the proposal as a new version. Rejection requires written feedback. | 
| In-app notifications | The requester receives an approval or rejection notification, including rejection feedback when rejected. The original case owner receives a notification when a manager directly edits their case; editing one's own case does not create this notification. |
| Search | Users can search current published documentation in Arabic, English or mixed-language queries, including titles, keywords, errors, descriptions, solutions and SQL/code text. A database-driven ERP dictionary expands equivalent Arabic and English terms; results are ranked by relevance. |
| Filters and categories | Users can filter cases by ERP module/category and ERP version, combine filters with search, and browse paginated results. |
| SQL and code blocks | Cases can include formatted SQL queries or scripts and an explanation of the code. |
| Audit logs | Active managers can search, filter, paginate and inspect read-only records of significant account, case and approval activity. |
| Manager dashboard | Active managers can view summary counts, edit-request status and outdated requests, case distribution by ERP module, recent activity and seven-day activity charts. |
| Arabic and English | The application supports both languages. Arabic screens should support right-to-left layout. |
| Basic attachments | Users can attach relevant files to a case. |

### Out of scope for the MVP

- AI-powered, semantic and vector search; postponed until further notice. External translation/search services are not required for the MVP.
- ERP system integrations
- Advanced notification features
- PDF export of documentation and reports (Milestone 14 deferred until after MVP, decision dated 2026-12-16). Uploading and downloading PDF attachments remains in scope.

In-app edit decision and manager case-update notifications are included in the MVP. Direct messages and email alerts are outside the MVP.

## 3. User roles and permissions

### Employee

- Register and request access.
- Sign in and out after account approval.
- Search and view cases.
- Create cases and edit cases they created.
- Submit an edit request for a case created by someone else.
- Add relevant attachments to cases.

### Manager

- Approve or reject employee registration requests.
- Directly edit eligible published cases without another manager's approval; resolve any pending request before editing another user's case. Preserve original ownership and earlier revisions; notify the original owner when editing someone else's case.
- Open **Review request** from the in-app review queue, compare both versions side by side, and approve or reject. Enter feedback before rejecting.
- View, search and filter audit logs and inspect event details.
- View the manager dashboard to monitor account and review workload, documentation coverage and recent activity.
- Deactivate accounts.
- Use employee capabilities where applicable.

## 4. User stories

### Employee stories

- As an employee, I want to register using my work email so that I can request access to the application.
- As an employee, I want to search documented cases so that I can find solutions to similar problems.
- As an employee, I want to document a problem and its solution so that the team can reuse my knowledge.
- As an employee, I want to include SQL queries or scripts with explanations so that others understand how the solution works.
- As an employee, I want to edit my own documentation so that I can correct or improve it.
- As an employee, I want to request changes to documentation created by others so that I can suggest improvements without changing the published case.
- As an employee, I want to search using error messages and keywords so that I can find relevant cases quickly.
- As an employee, I want to receive a private notification when a manager updates my case so that I can review the newly published version.

### Manager stories

- As a manager, I want to approve or reject registration requests so that only authorized employees can access the knowledge base.
- As a manager, I want to review employee edit requests before changes are applied so that shared documentation remains accurate.
- As a manager, I want to directly correct eligible published cases so that urgent or necessary documentation changes do not require another manager's approval.
- As a manager, I want to view audit logs so that I can understand important activity in the knowledge base.
- As a manager, I want to deactivate accounts so that access can be removed when needed.
- As a manager, I want a dashboard with pending registrations, request outcomes, published case counts and activity charts so that I can prioritize reviews and monitor documentation coverage.

## 5. Case documentation form

When an employee selects **Add New Case**, the form should contain:

| Field | Required? |
|---|---|
| Case title | Yes |
| ERP module | Yes |
| Problem description | Yes |
| Error message | No |
| Root cause | No |
| Solution | Yes |
| Troubleshooting steps | Yes |
| SQL query / script | No |
| Explanation of code | No |
| Keywords | Yes |
| ERP version | No |
| Verification steps | Yes |
| Warnings / risks | No |
| Attachments | No |
| Related cases | No |

SQL queries and scripts must be displayed as code, separate from their explanatory text. Attachments are optional and limited to basic file attachment functionality in the MVP.

## 6. Core requirements

1. Registration requests must remain pending until a manager approves them; rejected or pending users cannot use approved-user functionality.
2. The application must enforce employee and manager permissions for protected actions.
3. Employees must be able to create cases and edit their own cases.
4. An employee's proposed change to another person's case must go through manager review. The proposal must not change the published case before approval.
5. Search must support Arabic, English and mixed-language documentation, expand known bilingual ERP terminology in both directions, and allow filtering by ERP module and version. Only current published revisions are searchable; employee anonymity remains mandatory.
6. Case fields marked required above must be provided before a case can be submitted.
7. Important actions, including account decisions, case creation and edits, edit-request decisions, and account deactivation, must be recorded in audit logs.
8. The interface must be usable in English and Arabic, including right-to-left presentation for Arabic.
9. An active manager may directly edit eligible published cases without another manager's approval unless another user's case has a pending request. Direct edits create new published revisions without changing original ownership or overwriting history.
10. A direct manager edit of another user's case must create a private in-app notification for the original owner. Publication, audit logging and notification creation must succeed or roll back together. Own-case edits do not create a manager-update notification.
11. Publishing a new version of an existing case must check the base revision and protect against concurrent updates. An outdated edit or proposal cannot overwrite a newer published revision.

12. Only active managers may retrieve audit records or dashboard statistics. Audit records cannot be edited or deleted through the application; metadata must not include passwords, tokens or file contents.
13. Dashboard current-state counts must come from authoritative business records, not historical audit totals. Outdated requests remain a subset of Pending. Activity trends use recorded audit events.

## Edit request workflow

1. An employee opens another user's published case, edits the documentation, and submits a complete proposed revision for review.
2. The manager opens **Review request** from the in-app queue. The review screen shows the original published version used for the proposal in one pane and the edited version in the other.
3. Approval publishes the edited version and retains the previous version in history. If the published case changed after submission, approval is blocked; reject the outdated request with feedback before a fresh proposal is submitted.
4. Rejection requires a note explaining the decision. The current published version remains available.
5. The requester receives a private in-app notification for either decision. The rejection notification displays the manager’s feedback.

## Manager direct editing workflow

1. An active manager opens their own case or a published case without a pending request and submits updated documentation based on its current revision.
2. The API validates the edit, including the base revision and concurrency rules, and publishes a new revision without requiring another manager's approval.
3. The original owner and earlier revisions are preserved. The manager is recorded as the revision submitter and audit actor.
4. If the manager is not the original owner, the API creates a private notification for the owner referencing the new revision in the same transaction. The inbox uses a generic manager label rather than exposing the manager's identity.
5. If the base revision is outdated or the update fails, no revision, audit success event or notification is committed. An owner edit may make a pending proposal outdated; it must be rejected with feedback before a fresh proposal can be submitted.

### Bilingual search requirements

- Search all current published titles, keywords, problem descriptions, error messages, root causes, solutions, troubleshooting steps, SQL scripts, code explanations, verification steps and warnings/risks. SQL identifiers are searchable as literal text; scripts are never executed by search.
- Users can find Arabic-only cases using Arabic queries and English-only cases using English queries. A maintained ERP terminology dictionary supports bidirectional cross-language matching, including common variants, plurals and recognized multi-word phrases (e.g. فاتورة / invoice; مركز تكلفة / cost center). Unknown terms retain ordinary text matching; arbitrary sentence translation is not guaranteed.
- Apply compatible normalization to input and searchable content, including case-insensitive Latin matching, Arabic Alef variants, diacritics and tatweel handling. Preserve original documentation and SQL text unchanged.
- Match all distinct query concepts, with any equivalent term satisfying its concept. Recognize known phrases before individual terms. Combine matches with optional module and ERP version filters; rank results by relevance and support deterministic pagination and sorting. Empty search permits filter-only browsing; no matches return an empty collection.
- Do not search unpublished proposals, superseded revisions, private decision feedback, author identities or attachment file contents. Employees must not receive protected identities in search results. Managers retain existing authorized authorship access.
- Search must execute filtering, scoring, sorting and pagination server-side. Dictionary maintenance uses controlled database seeding/updates in the MVP; an administration UI is deferred.
- AI search remains outside the MVP until explicitly approved. Acceptance requires representative Arabic-only, English-only, cross-language and mixed-language cases, literal SQL identifier matching, filter combinations, privacy checks and realistic performance validation.

## 7. MVP success criteria

- An employee can request an account, receive manager approval, sign in, and sign out.
- An approved employee can create a case, find it through search or filters, and edit it.
- An employee can propose a change to another employee's case, and a manager can approve or reject it without losing the published version before approval.
- A manager can review registration requests, deactivate accounts, inspect and filter audit activity, and view accurate dashboard statistics; employees cannot access these administrative views.
- A manager can directly edit another user's case without approval when no request is pending; ownership and history remain intact, and the original owner receives a private notification.
- Employees cannot directly edit other users' cases, and failed or stale edits do not publish changes or create notifications.
- Users can document and read and write cases in English or Arabic, including optional code and attachments.

## Additional MVP requirements — edit-request protection and tracking (2026-12-07)

- Only one pending edit request is allowed per case, regardless of requester or base revision. New employee proposals and non-owner manager direct edits are blocked until the pending request is resolved. Original authors, including manager owners, retain direct editing rights subject to ordinary validation and concurrency checks.
- An owner edit may make a pending proposal outdated. It remains pending and cannot be approved; a manager must reject it with a nonblank explanatory note. Approval or rejection releases the pending restriction.
- The UI must explain a pending-request conflict without identifying the requester to employees. Managers may navigate to the existing request for review. Frontend popups and proactive pending-state controls are planned, not implemented.
- Employees can track only their own requests, with status filters, pagination, outdated indicators and decision feedback. Employees can open their own request to compare the complete base and proposed snapshots, including attachment metadata. Manager review endpoints remain subsequent work.
- Published history and historical detail contain published revisions only. Employee responses omit protected author and submitter identities. Historical documentation and attachments remain intact.
- Verification covers cross-employee and concurrent submissions, owner edits during pending requests, blocked manager edits and private request visibility. Outdated rejection and decision notifications remain to be verified in Milestone 10.

## Milestone 9 completion - employee request details (2026-12-08)

- Active employees can open any of their own submitted requests, regardless of Pending, Approved or Rejected status, and compare the original base documentation with their proposed documentation. The original case owner cannot access another employee's unpublished proposal merely by owning the case.
- Both snapshots include all documentation fields, module information, keywords, related cases and attachment metadata. File bytes require separate authorized attachment access. Employees must not receive author, contributor, requester, reviewer or uploader identity fields. Free-text decision feedback must not disclose protected identities.
- A successful submission returns HTTP 201 and a Location header pointing to the newly created private request. An authenticated employee receives the same 404 response for a nonexistent request or one belonging to another employee. Managers use separate review endpoints.
- Expected concurrent submission or uniqueness conflicts return HTTP 409 rather than an unhandled HTTP 500. A failed submission must not publish documentation, leave an orphaned revision, or record a successful audit event. The UI should support reloading the case and displaying the relevant conflict message.
- Milestone 9 manual integration tests were reported complete by the developer. Manager approval, rejection, decision notifications and testing actual approved/rejected records remain upcoming; this does not mark those features implemented.

## Milestone 13 - Attachment management (2026-12-16)

Attachments are optional. Users may add files at case creation, direct editing or edit-request submission. Maximum 10 files per revision, 10 MiB per file and 50 MiB combined (including retained files). Supported extensions: PNG, JPG, JPEG, WebP, PDF, TXT, SQL, DOCX and XLSX. TXT/SQL uploads use valid UTF-8 text; SQL files are never executed by the application. Empty and disallowed files are rejected.

Editing may retain all, retain selected, or remove all previous attachments from the new revision, and add new files. Previous published revisions and their attachments remain unchanged. Approval publishes the proposed snapshot; rejection keeps the current published snapshot unchanged. No standalone upload, deletion of published files, server-side draft storage or resumable upload is in MVP scope.

Active staff may access published attachments, including history. Unpublished pending and rejected proposal files are accessible only to the requester and active managers. Other staff, including the case owner, cannot access these private files. Images support inline preview; other formats are downloads. Attachment metadata excludes uploader identities and binary data. Staff must avoid identifying or sensitive content in file names and file contents. Malware scanning and comprehensive authorization verification are mandatory before shared deployment.

## Milestone 15 - Manager audit logs and dashboard (2026-12-16)

Managers can browse audit events by actor, action, target type, target ID, outcome and date range; search actor name/email and action/target text; sort chronologically; and open individual details. The event actor may be absent for system activity. Actor names and emails reflect current account information, not historical identity snapshots. Audit records cover significant successful business operations and initial manager provisioning; ordinary reads, searches, failed attempts and login activity are not covered by this MVP audit trail. This is not a tamper-proof security monitoring system. Preserve audit history; formal retention and privileged-access controls require company approval before deployment.

The dashboard displays active/deactivated employees (excluding managers), pending registrations, currently published cases, pending/approved/rejected edit requests and the outdated pending subset, case counts by current ERP module, seven UTC calendar days of activity including zero-count days, and up to ten recent audit events. The UI presents summary cards, status and module charts, activity trends and recent activity. Frontend charts remain planned. Current counts are calculated from business tables and may change while the dashboard is loading. No advanced analytics, audit export or new reporting infrastructure is required for MVP.

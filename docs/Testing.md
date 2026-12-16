# ERP Knowledge Base — Testing and Verification

**Baseline:** Milestone 15, 16 December 2026  
**Execution status:** Earlier manual checks are developer-reported; Milestone 12 comprehensive search, Milestone 13 attachment runtime/security verification and Milestone 15 audit/dashboard integration verification are deferred. No CI certification is claimed.

## 1. Strategy and environment

Verify API contracts, authorization, resource privacy, transaction atomicity, immutable revision history and database constraints. Use disposable test data in the local SQL Server development database, not production or customer records. Run the ASP.NET Core API on `http://localhost:5267` and execute PowerShell requests from a separate terminal. Inspect SQL Server with SSMS using read-only verification queries. Use an active manager, three active employees, a pending account and deactivation/reactivation scenarios. Keep tokens and passwords out of source control and test evidence.

Before a run, build from the repository root:

```powershell
 dotnet build backend/ErpKnowledgeBase.Api/ErpKnowledgeBase.Api.csproj
```

Use fresh authentication headers and verify `/api/auth/me` for each active account. Its identity field is `id`, not `userId`. Capture the HTTP status and response body for every operation. Use `-ErrorAction Stop`; abort dependent tests after a failure. Initialize response variables to null before requests and check required IDs/content explicitly. PowerShell can retain an old variable after a failed assignment, and `$null -eq $null` is true: neither proves success.

## 2. Regression matrix — Milestones 1–8

These are baseline regression scenarios drawn from the implemented behavior and previous development checks. Historical raw transcripts are not bundled; rerun for release qualification.

| ID | Scenario | Expected outcome |
|---|---|---|
| BASE-01 | Build and initialize database | Build succeeds; reviewed migrations applied; roles/modules available |
| AUTH-01 | Valid work email registration | 202; pending user, request and audit event |
| AUTH-02 | Invalid domain, duplicate email, invalid password | 400 or 409 as applicable; no partial account creation |
| AUTH-03 | Login active staff; invalid credentials/pending/rejected/deactivated | 200 with token for active staff; 401 otherwise |
| AUTH-04 | Manager registration approval/rejection | One decision; approval activates Employee role; rejection does not grant access |
| AUTH-05 | Employee accesses manager endpoint; anonymous protected call | 403 and 401 respectively |
| AUTH-06 | Deactivate and reactivate approved employee | Historical data retained; old token denied; fresh active token works |
| AUTH-07 | Attempt manager/self management or invalid state transition | Denied; no unauthorized status change |
| CASE-01 | List active modules, create valid case | 200 module list; 201 case with published version 1 |
| CASE-02 | Invalid case fields, inactive module, invalid related references | 400; no partial case |
| CASE-03 | Case list/details/history as employee and manager | Published data; only manager receives authorized contributor identities |
| CASE-04 | Owner direct edit | New published snapshot, incremented version, original owner/history preserved |
| CASE-05 | Non-owner employee direct edit | 403; no publication |
| CASE-06 | Eligible non-owner manager direct edit | New revision, original owner preserved, private notification and audit event |
| CASE-07 | Stale direct edit or manager edit while pending | 409; no partial revision, notification or success audit |

## 3. Milestone 9 — Employee proposal regression suite

**Recorded status:** Developer reported all local tests passed. The concurrency incident below was discovered during this milestone and corrected.

| ID | Scenario | Expected result |
|---|---|---|
| ER-01 | Non-owner employee submits valid proposal | 201; unpublished snapshot and pending request, pointer unchanged |
| ER-02 | Owner, manager or anonymous submits | 403, 403, 401 respectively |
| ER-03 | Invalid payload, IDs, keywords, related cases or base | 400/404 or stale-base 409 as appropriate |
| ER-04 | Another proposal while pending | 409; no requester identity disclosed |
| ER-05 | Two employees submit simultaneously | One 201, one 409; no orphan revision or duplicate pending request |
| ER-06 | Follow creation Location as requester | 200; correct private request details |
| ER-07 | List/filter/paginate personal requests; other requester attempts access | Correct scoped results; other requester 404 |
| ER-08 | Ordinary history/detail of unpublished proposal | 404 for all roles, including managers |
| ER-09 | Compare copied attachments | Same byte length and SHA-256 hash; distinct attachment rows |
| ER-10 | Inspect submission audit and transaction integrity | Exactly one successful submission audit; no orphan snapshot; pointer unchanged |
| ER-11 | Deactivated account uses old token; reactivate and sign in | Protected requests denied (403 for tested valid old token); fresh token works |

### KB-BUG-001 — Concurrent submission returned HTTP 500

**Observed:** Two concurrent employee submissions produced one 201 and one 500. SQL Server deadlock error 1205 was wrapped by EF Core (`InvalidOperationException` → `DbUpdateException` → `SqlException`). Existing immediate-inner-exception matching missed it.

**Resolution:** Traverse nested exceptions and inspect SQL error collections. Map deadlocks to 409 `CONCURRENT_OPERATION_CONFLICT` and uniqueness violations 2601/2627 to 409 `DATABASE_RECORD_CONFLICT`; preserve handling of explicit pending conflicts and optimistic concurrency. SQL Server rolls back deadlock victims; failed writes must not leave partial records. Do not blindly enable retries around manually managed transactions.

**Regression:** ER-05, ER-10 and the decision races below. Developer reported the retest passed. Exact logs and machine-executed evidence are not bundled.

## 4. Milestone 10 — Manager review and decision tests

**Recorded status:** All seven implementation/verification steps reported complete by the developer. Tables below record intended assertions, not fabricated automated test output.

| ID | Scenario | Expected result |
|---|---|---|
| MR-01 | Manager pending queue | 200; pending only, oldest-first, correct pagination and identities |
| MR-02 | Queue/detail authorization and invalid inputs | Employee 403, anonymous 401; invalid page/ID 400; missing request 404 |
| MR-03 | Outdated request details | Base differs from current; approve false, reject true; three correct snapshots |
| MR-04 | Fresh request details | Base equals current; both actions enabled |
| MR-05 | Attachment metadata and visibility | No binary bytes; unpublished proposal not exposed through ordinary history |
| MR-06 | Approval authorization, invalid body, missing ID | 403/401/400/404 as appropriate |
| MR-07 | Approve outdated request | 409; remains pending; no decision side effects |
| MR-08 | Approve eligible request | 200; existing proposal published as next version, pointer advances, ownership preserved |
| MR-09 | Read approved case and historical revisions | Solution matches proposal; original and newly published revisions accessible |
| MR-10 | Duplicate approval | 409; one notification and decision audit; absent from pending queue |
| MR-11 | Reject with missing/null/empty/blank/oversized feedback | 400; request remains pending |
| MR-12 | Reject outdated proposal with feedback | 200; proposal stays unpublished, case and version unchanged |
| MR-13 | Reject fresh proposal | 200; same preservation guarantees as outdated rejection |
| MR-14 | Repeat rejection or attempt opposite decision | 409; terminal state unchanged |
| MR-15 | Employee filters Approved/Rejected and opens own request | Correct decision and feedback; no author/reviewer identity |
| MR-16 | Cross-employee decision access | 404 |
| MR-17 | Notification/audit integration | Exactly one matching notification and successful decision audit per completed request; none for pending |
| MR-18 | Submit new proposal after rejection | 201 against current base; previous request remains rejected |
| MR-19 | Concurrent double approval | One 200, one 409; exactly one publication and decision |
| MR-20 | Concurrent approval versus rejection | One 200, one 409; winner determines final state and publication |
| MR-21 | Concurrent owner edit versus approval | One 200, one 409; owner win makes proposal outdated, approval win publishes proposal |
| MR-22 | Final database invariants | All violation queries in section 6 return zero rows |

### Recorded observations and test-harness corrections

- Approval fixture: request 3, case 3, base revision 10, proposed revision 12. An initial verification compared two null revision IDs and falsely returned true. SQL confirmed the request was still Pending, and the initial SQL query had used revision ID 12 instead of request ID 3. The developer subsequently reported successful approval and all checks passed. This is a test-harness issue; the original reason the approval did not execute successfully was not established.
- Request 1 was used for outdated rejection and request 3 for approval; developer reported notification/audit and personal decision access checks passed.
- MR-21 evidence supplied on 15 December: owner direct edit returned 409; manager approval returned 200 for request 7, case 6, base 18, proposal/current 19, version 2, notification 6. This is a valid winning approval outcome. The exact losing conflict code was not captured. Remaining final checks were reported passed.
- Repeated 401 responses during testing were handled by obtaining fresh credentials; token expiry was suspected, not independently diagnosed. Missing PowerShell functions and stale variables are harness problems, not automatically backend defects.

## 5. Reproducible concurrency procedure

Create a fresh case as Employee 1 and a valid full proposal as Employee 2 for each race. Capture the returned case ID, edit request ID, base revision ID and proposed revision ID. Use separate PowerShell jobs to send requests at a common future UTC instant. Record both statuses and bodies, then reload manager details and published case content. Do not reuse decided fixtures. Use a new fixture for each repeat.

| Race | Operation A | Operation B |
|---|---|---|
| ER-05 | Employee 2 POST proposal | Employee 3 POST proposal |
| MR-19 | Manager POST approve | Manager POST approve |
| MR-20 | Manager POST approve | Manager POST reject (nonblank note) |
| MR-21 | Owner PUT case (original base) | Manager POST approve |

For proposals expect 201/409; for decision races expect 200/409. Check winner-specific publication state, request status, notification recipient/type, audit actor/action, and no duplicate published versions. A pair of successful conflicting writes, unexpected 500, or inconsistent state fails the test. Concurrent HTTP starts increase likelihood of overlap but do not guarantee it; repeat races with fresh fixtures. Tests using the same manager token exercise transaction races, not distinct-manager identity isolation. Multi-manager, repeated-load and deliberate fault-injection testing remain release recommendations.

### Example safe assertion after approval

```powershell
if ($null -eq $beforeApproval -or $null -eq $approvalResult) {
    throw 'Missing approval test data.'
}
if ($approvalResult.status -ne 'Approved' -or
    $approvalResult.publishedRevisionId -le 0) {
    throw 'Approval not confirmed.'
}
$published = Invoke-RestMethod `
    -Uri "$baseUrl/api/cases/$($approvalResult.caseId)" `
    -Headers $employeeHeaders -ErrorAction Stop
if ($null -eq $published.revisionId -or
    $published.revisionId -ne $beforeApproval.proposedRevisionId -or
    [string]::IsNullOrWhiteSpace($published.solution) -or
    $published.solution -cne $beforeApproval.proposedRevision.solution) {
    throw 'Published content does not match the proposal.'
}
```

## 6. Database integrity checks

Run these read-only queries after the race tests. Each result set must contain zero rows. Run against the development database.

```sql
-- Duplicate pending requests
SELECT CaseId, COUNT(*) AS PendingCount
FROM dbo.CaseEditRequests WHERE Status = 'Pending'
GROUP BY CaseId HAVING COUNT(*) > 1;

-- Duplicate published version numbers
SELECT CaseId, PublishedVersionNumber, COUNT(*) AS RevisionCount
FROM dbo.CaseRevisions WHERE PublishedVersionNumber IS NOT NULL
GROUP BY CaseId, PublishedVersionNumber HAVING COUNT(*) > 1;

-- Incorrect proposal publication state or case association
SELECT E.EditRequestId, E.Status, R.RevisionId
FROM dbo.CaseEditRequests E
LEFT JOIN dbo.CaseRevisions R ON R.RevisionId = E.ProposedRevisionId
WHERE R.RevisionId IS NULL OR R.CaseId <> E.CaseId
   OR (E.Status = 'Approved' AND
       (R.PublishedVersionNumber IS NULL OR R.PublishedAtUtc IS NULL))
   OR (E.Status IN ('Pending','Rejected') AND
       (R.PublishedVersionNumber IS NOT NULL OR R.PublishedAtUtc IS NOT NULL));

-- Invalid current revision pointer
SELECT C.CaseId, C.CurrentPublishedRevisionId
FROM dbo.Cases C LEFT JOIN dbo.CaseRevisions R
 ON R.RevisionId = C.CurrentPublishedRevisionId AND R.CaseId = C.CaseId
WHERE R.RevisionId IS NULL OR R.PublishedVersionNumber IS NULL
   OR R.PublishedAtUtc IS NULL;

-- Orphan unpublished snapshot
SELECT R.RevisionId, R.CaseId
FROM dbo.CaseRevisions R LEFT JOIN dbo.CaseEditRequests E
 ON E.ProposedRevisionId = R.RevisionId
WHERE R.PublishedVersionNumber IS NULL AND R.PublishedAtUtc IS NULL
  AND E.EditRequestId IS NULL;

-- Missing/duplicate decision notifications
SELECT E.EditRequestId, E.Status, COUNT(N.NotificationId) AS NotificationCount
FROM dbo.CaseEditRequests E LEFT JOIN dbo.Notifications N
 ON N.EditRequestId = E.EditRequestId
GROUP BY E.EditRequestId, E.Status
HAVING (E.Status IN ('Approved','Rejected') AND COUNT(N.NotificationId) <> 1)
    OR (E.Status = 'Pending' AND COUNT(N.NotificationId) <> 0);

-- Wrong notification type, recipient or reference
SELECT E.EditRequestId, N.NotificationId
FROM dbo.CaseEditRequests E JOIN dbo.Notifications N
 ON N.EditRequestId = E.EditRequestId
WHERE N.RecipientUserId <> E.RequestedByUserId OR N.RevisionId IS NOT NULL
   OR (E.Status = 'Approved' AND N.Type <> 'EditRequestApproved')
   OR (E.Status = 'Rejected' AND N.Type <> 'EditRequestRejected');

-- Missing/duplicate successful decisions
SELECT E.EditRequestId, E.Status, COUNT(A.AuditLogId) AS DecisionCount
FROM dbo.CaseEditRequests E LEFT JOIN dbo.AuditLogs A
 ON A.TargetType = 'CaseEditRequest'
 AND A.TargetId = CONVERT(NVARCHAR(50), E.EditRequestId)
 AND A.Action IN ('EditRequestApproved','EditRequestRejected')
 AND A.Outcome = 'Success'
GROUP BY E.EditRequestId, E.Status
HAVING (E.Status IN ('Approved','Rejected') AND COUNT(A.AuditLogId) <> 1)
    OR (E.Status = 'Pending' AND COUNT(A.AuditLogId) <> 0);

-- Incorrect decision actor/action
SELECT E.EditRequestId, A.AuditLogId
FROM dbo.CaseEditRequests E JOIN dbo.AuditLogs A
 ON A.TargetType = 'CaseEditRequest'
 AND A.TargetId = CONVERT(NVARCHAR(50), E.EditRequestId)
 AND A.Action IN ('EditRequestApproved','EditRequestRejected')
 AND A.Outcome = 'Success'
WHERE A.ActorUserId IS NULL OR E.ReviewedByUserId IS NULL
   OR A.ActorUserId <> E.ReviewedByUserId
   OR (E.Status = 'Approved' AND A.Action <> 'EditRequestApproved')
   OR (E.Status = 'Rejected' AND A.Action <> 'EditRequestRejected');
```

Attachment regression: compare `DATALENGTH(FileContent)` and `HASHBYTES('SHA2_256', FileContent)` for corresponding copied attachments on base/proposed revisions; verify fixture actually contains attachments. Identity gaps following rolled-back inserts are normal and are not by themselves evidence of orphan records.

## 7. Milestone 11 — Notifications

**Result:** All seven steps and final 13 checks reported passed by the developer on 15 December 2026. Local manual PowerShell/SSMS verification; raw transcripts and automated CI results are not included. Use fresh tokens, a stable development database and existing test accounts. Create fresh approval/rejection fixtures for write/concurrency tests; never reset production notification timestamps.

| ID | Scenario | Expected result |
|---|---|---|
| NOT-01 | Personal inbox, pagination, ordering | 200; only owned rows, newest first, stable ID tie-breaker |
| NOT-02 | Unread filter and count | Only unread rows; filtered total and global unread count agree when stable |
| NOT-03 | Invalid pagination/Boolean filter | 400; no overflow or invalid paging |
| NOT-04 | Count endpoint, all four accounts | 200; each count agrees with SQL and personal inbox; empty inbox returns zero |
| NOT-05 | Individual read | 200; stored timestamp set, unread count decreases once |
| NOT-06 | Repeat individual read | 200; original timestamp and count preserved |
| NOT-07 | Foreign ID, missing ID, nonpositive ID | 404, 404, 400 respectively; no foreign changes |
| NOT-08 | Bulk read, mixed read/unread baseline | 200; updated count equals prior unread count in stable DB; existing timestamps preserved |
| NOT-09 | Bulk repeat and other account snapshots | Zero updated rows when no new arrivals; other inboxes unchanged |
| NOT-10 | Approved/rejected navigation | Personal request endpoint opens correct request, historical title/version and feedback match |
| NOT-11 | Manager update navigation | Published revision endpoint opens exact historical revision; no request reference |
| NOT-12 | Message/DTO allowlist | Nonblank titles/messages; no extra identity fields (not a free-text anonymization test) |
| NOT-13 | Anonymous access to all four endpoints | 401 for each |
| NOT-14 | Deactivated employee with previously valid token | All four endpoints denied (403 for valid token); reactivate fixture and verify fresh token works |
| NOT-15 | Concurrent individual reads | Both 200; same non-null timestamp, count decreases once |
| NOT-16 | Concurrent individual and bulk reads | Both 200; stored timestamp matches individual response; no unread rows in stable DB |
| NOT-17 | End-to-end rejection lifecycle | Decision creates notification, count increases by one, navigation/feedback match, marking read restores count |
| NOT-18 | Database integrity | No invalid timestamps, duplicate/missing decision notifications or invalid references; per-user counts match API |

### Reproduction procedure

1. Verify `/api/auth/me` for Employee 1, Employee 2, Employee 3 and Manager. Capture each inbox and count before mutations; retrieve every page if more than 100 records exist. Confirm fixtures are nonempty when required.
2. Use the fixture procedure in Section 5 to create a case owned by Employee 1, submit as Employee 2, and approve or reject as Manager. Capture `notificationId` from the decision response; do not substitute a revision or edit request ID.
3. Call `PATCH /api/notifications/{id}/read` as other employees and manager before the owner reads it; expect 404 and unchanged state. Then call as owner twice; compare non-null timestamps and unread counts. Compare filtered and full inboxes.
4. Capture mixed read/unread inboxes for all accounts; call `PATCH /api/notifications/read-all` as Employee 2; compare counts, existing timestamps, and other users' complete snapshots. Repeat with no new arrivals; expect zero updated rows. Verify manager operation is scoped to manager's own inbox.
5. Test all routes without authorization. Deactivate Employee 3 using the manager account; verify previously valid token is denied on every notification route. Restore the account even if a test fails, obtain a new token, and verify access. An expired token returning 401 alone does not establish deactivation enforcement.
6. For concurrency, use a fresh unread notification per scenario and the concurrent request procedure in Section 5, with PATCH requests and no required body. Require two actual 200 results before comparing stored timestamps. For individual versus bulk, either can win, but neither may overwrite an existing timestamp. Recheck SQL and counts after operations settle.
7. For end-to-end rejection, capture count before creation; reject fresh proposal with known feedback, find the returned notification in the unread inbox, follow its request reference, compare feedback, mark it read, verify restored count. Repeat navigation checks for approved and manager-update notifications.

### Additional SQL checks (read-only)

The first two queries should return zero rows; also rerun decision notification and audit checks in Section 6. Verify actual fixture records exist before interpreting zero rows as success.

```sql
SELECT NotificationId, CreatedAtUtc, ReadAtUtc
FROM dbo.Notifications
WHERE ReadAtUtc IS NOT NULL AND ReadAtUtc < CreatedAtUtc;

SELECT N.NotificationId, N.Type
FROM dbo.Notifications N
LEFT JOIN dbo.CaseEditRequests E ON E.EditRequestId = N.EditRequestId
LEFT JOIN dbo.CaseRevisions R ON R.RevisionId = N.RevisionId
LEFT JOIN dbo.Cases C ON C.CaseId = R.CaseId
WHERE (N.Type IN ('EditRequestApproved','EditRequestRejected') AND
       (E.EditRequestId IS NULL OR N.RevisionId IS NOT NULL
        OR N.RecipientUserId <> E.RequestedByUserId
        OR (N.Type = 'EditRequestApproved' AND E.Status <> 'Approved')
        OR (N.Type = 'EditRequestRejected' AND E.Status <> 'Rejected')))
   OR (N.Type = 'CaseUpdatedByManager' AND
       (N.EditRequestId IS NOT NULL OR R.RevisionId IS NULL
        OR R.PublishedVersionNumber IS NULL OR R.PublishedAtUtc IS NULL
        OR C.CaseId IS NULL OR N.RecipientUserId <> C.AuthorUserId));

SELECT U.Id, U.Email, COUNT(N.NotificationId) AS TotalNotifications,
       COUNT(CASE WHEN N.ReadAtUtc IS NOT NULL THEN N.NotificationId END) AS ReadCount,
       COUNT(CASE WHEN N.ReadAtUtc IS NULL THEN N.NotificationId END) AS UnreadCount
FROM dbo.Users U LEFT JOIN dbo.Notifications N ON N.RecipientUserId = U.Id
GROUP BY U.Id, U.Email ORDER BY U.Email;
```

Compare the final summary with the API count for each account. Count comparisons assume no intervening activity. Concurrent HTTP tests do not guarantee overlapping SQL execution. The read timestamp check also assumes consistent server clocks; concurrent arrival timing and clock skew warrant additional testing before deployment.

### Test-harness observation

During Step 11.5, all four accounts returned 401 while capturing the baseline. Authentication headers were refreshed, failed baseline variables cleared, and testing restarted. The developer subsequently reported all tests passed. Expiry/invalidation was the suspected cause, not independently established. Do not treat failed or stale captures as valid evidence. No notification code fix was reported.

## 8. Evidence and release gates

Record future runs with date, Git commit, environment, test ID, fixture IDs, expected/actual result and sanitized evidence. A test is passed only when its prerequisites and assertions succeed; empty output is valid only for an explicitly zero-row assertion. Keep failures and regression fixes traceable through Git or issue records.

Milestones 10 and 11 completion is developer-reported. Milestone 10 controller was subsequently observed on remote main; Milestone 11 local controller and post-commit build remain to be independently verified. No automated suite or CI coverage percentage is claimed. Before shared deployment, add repeatable integration tests on SQL Server (not just an in-memory provider), multi-manager and deactivated-manager tests, fault-injection rollback tests, notification concurrency under sustained load, attachment authorization/malware controls, search/localization checks, backup/restore rehearsal and end-to-end desktop tests. Notification read/list/count testing was completed manually in Milestone 11. Do not mark future features verified until implemented and tested.

## 9. Milestone 12 — Bilingual search and filtering

### Implementation and verification status

Steps 12.1–12.9 are reported implementation-complete by the developer. The dictionary migration, seeding (108 concepts, 518 terms), idempotency, bilingual coverage, duplicate checks and normalization development checks were reported successful. The developer confirmed the normalization integration step and successful builds after search implementation corrections. Raw execution evidence is not bundled here. Step 12.5 onward comprehensive functional testing and the 12.10 security/integration suite are deferred until desktop UI development; do not record these as passed. Compilation is not proof of SQL translation, runtime behavior or performance.

### Deferred verification matrix

All scenarios below are pending unless independently rerun and recorded. Use disposable fixtures with known fields, publication states and ownership; verify IDs, not just result counts. Exercise the HTTP API independently of the desktop UI.

| ID | Scenario | Expected outcome |
|---|---|---|
| SEARCH-01 | English query against English and Arabic fixtures | Both known equivalent forms match |
| SEARCH-02 | Arabic query against Arabic and English fixtures | Both known equivalent forms match |
| SEARCH-03 | Mixed-language query; groups in different fields | Every distinct group matches; missing group excludes case |
| SEARCH-04 | Known multi-word terminology | Longest known phrase recognized |
| SEARCH-05 | Alef, diacritics, tatweel, whitespace and capitalization | C#, SQL and stored dictionary normalization agree for supported inputs |
| SEARCH-06 | Unknown Arabic word and unknown technical identifier | Literal matching preserved |
| SEARCH-07 | Percent, underscore, brackets and apostrophe | Literal matching; no wildcard or injection behavior |
| SEARCH-08 | Repeated words and identical bilingual concept groups | Merge groups; preserve original weights |
| SEARCH-09 | Inactive term or concept | Exclude from expansion; literal search still possible |
| SEARCH-10 | Module filter, including nonexistent positive ID | Matching current modules only; empty result for nonexistent ID |
| SEARCH-11 | Version filter | Normalized exact match; nonmatching versions excluded |
| SEARCH-12 | Combined filters and search | All conditions enforced |
| SEARCH-13 | Ranking fixtures with controlled matching fields | Approved base scores and multipliers applied |
| SEARCH-14 | Multiple occurrences/equivalents or exact and partial match | Highest weighted match per field and group only |
| SEARCH-15 | All sort modes and relevance ties | Deterministic publication/title and ID ordering; effective sort metadata |
| SEARCH-16 | Pagination across stable fixtures | Correct count, items and page metadata; no overlaps across pages |
| SEARCH-17 | Null, blank and normalization-empty search | Ordinary browsing; no relevanceScore |
| SEARCH-18 | No matches or page beyond result range | HTTP 200 and empty items; correct counts |
| SEARCH-19 | Invalid module, sort, page, pageSize, offset or overlong input | HTTP 400 |
| SEARCH-20 | Token and expansion boundaries | 500 characters, 20 tokens, 12 terms/group, 60 overall; original preservation and 400 where exceeded |
| SEARCH-21 | Unique marker in historical published revision only | Not returned in ordinary search |
| SEARCH-22 | Unique markers in pending and rejected proposals | Not returned to either role in ordinary search |
| SEARCH-23 | Employee response serialization | No protected author identity fields or file bytes |
| SEARCH-24 | Active manager search | Authorized author information; same publication restriction |
| SEARCH-25 | Anonymous or expired token | HTTP 401 |
| SEARCH-26 | Valid token for deactivated account | Protected search denied (403); verify reactivation with fresh token |
| SEARCH-27 | EF Core generated SQL and execution | Matching, ranking, ordering and pagination translated and executed in SQL Server |
| SEARCH-28 | Representative documentation volume and worst permitted expansion | Record latency, CPU, reads, query plans and errors; assess query complexity |
| SEARCH-29 | Long SQL script and Unicode at end of field | No unintended truncation; literal matching works |
| SEARCH-30 | Previous API routes and write workflows | Regression checks pass; no publication or notification changes from search |

### Reproduction and release gates

- Seed a disposable development database with the reviewed dictionary script; rerun to confirm no unintended duplicates. Compare all stored normalized terms against the C# and SQL normalizers using ordinal/byte equality. Record actual collation and SQL Server version. Include Unicode and long-text cases; do not assume all Unicode casing rules are identical between platforms.
- Create published cases with unique Arabic/English markers, known module/version filters, and controlled field contents. Create historical and unpublished revisions with distinct markers; confirm the expected fixtures exist before asserting exclusion. Verify search does not mutate data. Test inactive terminology in an isolated database and restore the prior state.
- Compute expected relevance independently from the approved field scores and term multipliers. Compare exact decimal scores, ties, and all sort modes; verify the API's effective sorting and omission of relevance during browsing. For expansion limits confirm no original term is silently dropped, and document dictionary alternatives omitted by the cap.
- Capture generated SQL and execute the real HTTP requests against SQL Server, including large query shapes. Check literal special-character semantics, binary comparisons, parameterization, server-side translation and SQL expression complexity. Investigate errors rather than treating a successful build or an empty result as a pass.
- Benchmark empty browsing, common terms, mixed phrases, no-match searches, long fields and maximum allowed expansion with representative data volumes. Record execution plans, elapsed time, logical reads and CPU; establish an agreed latency target before claiming performance readiness. Evaluate persisted normalized fields, revised query shapes, caching or indexes only where justified by measurements. Ordinary indexes do not solve arbitrary substring search.
- Run security, database integration and backend regression tests independently of UI tests before shared deployment. Verify authorization for each account state using fresh credentials and known valid tokens for deactivation checks. Preserve evidence using Section 8's procedure.

Milestone 12.10 remains open. AI search is out of scope until further notice. No automated test coverage, measured performance improvement or production readiness is claimed.

## Milestone 13 - Attachment management (2026-12-16)

Implementation through 13.8 and successful local builds were reported by the developer. Step 13.9 is source/design review and documentation, not executed integration testing. Step 13.10 is deferred. Test with disposable data and fresh credentials; exercise real SQL Server and actual multipart HTTP requests.

| ID | Scenario | Expected outcome |
|---|---|---|
| ATT-01 | JSON create/edit/proposal | Existing workflows remain compatible |
| ATT-02 | Multipart create with allowed files | 201; metadata and bytes correct |
| ATT-03 | Multipart update with retained and new files | 200; new immutable snapshot |
| ATT-04 | Multipart proposal with retained and new files | 201; current revision unchanged |
| ATT-05 | Omitted/null retention | All base files retained |
| ATT-06 | Empty retained list | No base files copied |
| ATT-07 | Duplicate/nonpositive/foreign retained ID | 400; no writes |
| ATT-08 | Empty file or unsupported extension | 400 |
| ATT-09 | Mismatched signature, spoofed MIME or invalid UTF-8 | Reject invalid content; do not trust client MIME |
| ATT-10 | Office macro/oversized archive structures | Reject detected prohibited structures |
| ATT-11 | File size at/over 10 MiB | Boundary accepted/rejected appropriately |
| ATT-12 | Total at/over 50 MiB | Include retained and new bytes; enforce boundary |
| ATT-13 | Attachment count at/over 10 | Enforce combined count |
| ATT-14 | Oversized HTTP body and form values | Safe rejection; verify hosting limits |
| ATT-15 | Malformed JSON or missing required fields | 400; same validation as JSON submission |
| ATT-16 | Unsafe filename and header injection | Reject/sanitize safely |
| ATT-17 | Published current and historical downloads | Active staff receive correct bytes |
| ATT-18 | Image preview | Correct MIME and inline headers |
| ATT-19 | Non-image preview | 415 for authorized file |
| ATT-20 | Pending proposal access | Requester/manager only; others 404 |
| ATT-21 | Rejected proposal access | Requester/manager only; others 404 |
| ATT-22 | Approval | Proposed files become published; no extra copy |
| ATT-23 | Anonymous/inactive user | 401/403 with valid test prerequisites |
| ATT-24 | Missing or inaccessible ID | Indistinguishable 404 |
| ATT-25 | File bytes and checksum | SQL DATALENGTH and HASHBYTES match source |
| ATT-26 | Metadata anonymity | No uploader identity or bytes |
| ATT-27 | Failed or concurrent submission | No partial revision/files/audit; existing conflicts preserved |
| ATT-28 | Download and cache headers | Forced downloads; no-store and nosniff |
| ATT-29 | OpenAPI generation | Each shared operation supports both media types |
| ATT-30 | Concurrent large uploads and downloads | Measure memory, temporary buffering, DB/log growth |
| ATT-31 | Malware scanning and malformed files | Company-approved security controls verified before deployment |
| ATT-32 | Backup/restore | File bytes and revision relationships preserved |
| ATT-33 | Regression | Search, review, notification and history behavior preserved |

Basic signatures do not establish safe or fully valid files. Verify image decoding limits, Office package handling, download filename safety, malicious content controls and sensitive content guidance. Check actual stored byte length and SHA-256; copied legacy files can have null checksums. Verify rollback with actual failure injection and no orphan rows. Run backend security and database tests independently of the desktop UI before shared deployment. Record results and evidence using Section 8. No test pass, performance target or release readiness is claimed for this matrix.

## Milestone 15 - Manager audit logs and dashboard (2026-12-16)

Implementation and local builds through 15.7 were reported complete by the developer. Step 15.8 is documentation/design review; 15.9 integration testing remains pending. The developer provided a SQL aggregate showing 45 successful audit records across 12 distinct actions, including InitialManagerProvisioned. This is a historical development snapshot, not a fixed fixture or proof that retrieval endpoints work. No HTTP tests are recorded as passed for this milestone.

| ID | Scenario | Expected outcome |
|---|---|---|
| AUD-01 | Active manager list | 200; records match database |
| AUD-02 | Active manager details | 200; matching record and metadata |
| AUD-03 | Anonymous all three routes | 401 |
| AUD-04 | Active employee all three routes | 403 |
| AUD-05 | Inactive manager with otherwise valid token | 403; restore test account safely |
| AUD-06 | Expired or malformed token | 401 |
| AUD-07 | Search actor name/email | Matching records only; nullable actor handled |
| AUD-08 | Search action, target type and ID | Matching literal substrings; no metadata search |
| AUD-09 | Actor and action equality filters | Correct stored matches |
| AUD-10 | Target type, target ID and outcome filters | Correct matches; unknown values empty |
| AUD-11 | Combined filters and blank optional strings | AND across filters; blanks ignored |
| AUD-12 | UTC date boundaries and equivalent offset inputs | Inclusive from, exclusive to; correct UTC conversion |
| AUD-13 | Invalid dates/range, length, sort and pagination | 400, including offset overflow |
| AUD-14 | Newest/oldest with tied timestamps | Deterministic ID tie-breaker |
| AUD-15 | Stable pagination and out-of-range page | Correct count/pages; no overlap; empty page allowed |
| AUD-16 | Invalid or missing audit ID | 400 for nonpositive; 404 for missing |
| AUD-17 | DTO fields and UTC serialization | No metadata in list; no secrets; UTC timestamps |
| AUD-18 | InitialManagerProvisioned and future action strings | Available through generic filters |
| AUD-19 | Cache control and read-only behavior | No-store; no audit or business mutations on reads |
| AUD-20 | Parameterization, literal special characters, SQL execution | No injection; expected collation semantics; queries execute on SQL Server |
| DASH-01 | Active/deactivated employees, including dual role | Match Identity role/status queries; managers excluded |
| DASH-02 | Pending registrations | Match actual pending request rows |
| DASH-03 | Published count and module distribution | Current published revisions only; sum matches total; omit zero-count modules |
| DASH-04 | Pending/approved/rejected counts | Match current request statuses and sum |
| DASH-05 | Owner update makes pending proposal outdated | Subset changes without double-counting; reject resolves pending |
| DASH-06 | Seven-day UTC window and zero-filled days | Exactly seven ascending dates; correct boundaries |
| DASH-07 | Activity action aggregation | Direct edits combined; approval separate; successful events only |
| DASH-08 | Recent activity | At most ten; timestamp/ID descending; no metadata |
| DASH-09 | Empty database fixtures and concurrent updates | Zero counts/empty arrays where appropriate, seven zero days; no crash; document transient differences |
| DASH-10 | Performance, generated SQL and frontend regression | SQL grouping/projection works; measure representative volume; verify role gating, charts and localization |

Use fresh tokens and a stable disposable SQL Server database. Compare list IDs, details and dashboard counts with independently executed SQL queries, not hardcoded counts from the 45-event snapshot. For date tests use explicit offset timestamps, tied times and records at exact boundaries. Verify data unchanged after read requests. Test all three routes with active manager, employee, anonymous and a safely provisioned inactive-manager fixture; do not deactivate the only working manager. Inspect EF Core generated SQL, particularly grouped conditional outdated counts and module joins. If translation fails, correct the query before declaring the endpoint ready. Review stored metadata for secrets and test inert rendering of untrusted text. Run backend authorization and SQL integration verification independently of UI development and before shared deployment; record evidence per Section 8.

Milestone 14 PDF export is deferred until after MVP; no export test or endpoint is required now. PDF attachment tests remain mandatory. Final backend security review (Milestone 16) remains upcoming.

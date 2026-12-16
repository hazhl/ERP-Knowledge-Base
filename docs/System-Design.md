# ERP Knowledge Base — System Design

| Document information | Details |
|---|---|
| Purpose | Architecture and high-level technical design |
| Status | MVP architecture baseline; implementation in progress |
| Revision date | 2026-12-16 |
| Target platform | Windows desktop |
| Deployment | Local development, followed by centralized company hosting after approval |
| Companion documents | [Requirements](Requirements.md), [Database Design](Database-Design.md) |

## 1. Purpose and scope

The ERP Knowledge Base is an internal application for the implementation team to capture, find and maintain solutions to ERP-related issues. It provides a shared repository of technical documentation, preserves revision history, protects employee authorship information and supports manager-controlled review of proposed changes.

This document describes the architecture, component responsibilities, interaction boundaries, cross-cutting concerns and significant design decisions. Detailed business requirements belong in the Requirements document; schema definitions and constraints belong in Database Design. API contracts, regression tests and implementation history should be maintained separately in API documentation, test artifacts and Git history.

### 1.1 Architectural goals

- **Security:** enforce access control and employee anonymity on the server.
- **Integrity:** preserve published documentation and prevent conflicting writes or partial workflow decisions.
- **Maintainability:** separate presentation, application behavior and persistence without unnecessary infrastructure complexity.
- **Usability:** support efficient case discovery, bilingual documentation and manager review.
- **Deployability:** use the same logical architecture locally and on approved company infrastructure.
- **Recoverability:** back up documentation, history, audit records and attachments together.

## 2. System architecture

### 2.1 Visual Architecture

The system follows a centralized client–server architecture with three logical tiers: presentation, application and data. Desktop clients communicate exclusively with the API. SQL Server is never exposed as a client-facing service.

```mermaid
flowchart TB
    E[Employee] --> UI
    M[Manager] --> UI
    subgraph P[Presentation tier — Windows workstations]
        UI[Tauri 2 desktop application<br/>React · TypeScript · Tailwind CSS]
    end
    UI -->|REST / JSON over HTTPS<br/>HTTP loopback in local development only| API
    subgraph A[Application tier — ASP.NET Core Web API]
        API[API endpoints and validation]
        AUTH[Identity and authorization]
        CORE[Case management and revision workflows]
        SUPPORT[Search · Attachments · Notifications · Auditing]
        API --> AUTH
        API --> CORE
        API --> SUPPORT
        AUTH --> EF[EF Core persistence and transactions]
        CORE --> EF
        SUPPORT --> EF
    end
    subgraph D[Data tier — restricted database access]
        DB[(SQL Server<br/>Application data · Identity · File bytes)]
    end
    EF -->|SQL connection using service identity| DB
```

*Figure 1. Target logical architecture. Application capabilities represent responsibility boundaries inside a single API deployment, not separately deployed services. Some capabilities are still planned.*

### 2.2 Major components and responsibilities

| Component | Responsibility |
|---|---|
| Tauri desktop shell | Windows application lifecycle, WebView integration and approved native capabilities. |
| React / TypeScript frontend | Case forms, published history, search, account flows, manager review, audit browsing, dashboard charts, notifications and accessible Arabic/English presentation. |
| ASP.NET Core API | REST interface, input validation, application workflows, resource permissions and consistent error responses. |
| Identity and authorization | Credential handling, authenticated sessions, roles, account lifecycle and server-side resource access checks. |
| Case and revision management | Case creation, direct publication, immutable revision content, proposal submission and manager decisions. |
| Supporting application capabilities | Module lookup, published-content search, attachment access, private notifications, audit recording/retrieval and manager dashboard aggregation. |
| EF Core | Relational mapping, parameterized queries, change tracking, migrations and transaction coordination. |
| SQL Server | Authoritative relational storage for users, cases, revisions, edit requests, attachments, notifications and audit records. |

### 2.3 Architectural styles and design patterns

| Style or pattern | Application in this system |
|---|---|
| Client–server | The desktop application consumes a central API; the server owns business rules and data access. |
| Three-tier / layered architecture | Presentation, application and persistence have distinct responsibilities. Logical tiers may share one physical host during development. |
| Single-deployable backend (monolithic architecture) | One ASP.NET Core API hosts the application's capabilities. Responsibilities are logically grouped; independent microservice deployments are not required. |
| REST-oriented resource API | Clients use HTTP resource endpoints and JSON contracts, with appropriate status codes and authenticated access. |
| DTO boundary | Explicit request and response models isolate API contracts from persistence entities and restrict identity disclosure by role. |
| Dependency injection | ASP.NET Core supplies framework services and persistence dependencies, supporting testability and separation of responsibilities. |
| Revision snapshots | Each submitted revision captures its documentation content; a current-publication pointer determines the visible case version. |
| Unit-of-work / transaction boundary | EF Core change tracking and explicit database transactions coordinate related writes as a single logical operation. |
| Optimistic concurrency and database constraints | Base-revision checks, row-version checks and database constraints prevent lost updates and invalid concurrent states. |

The design does not claim a fully implemented Clean Architecture, CQRS, event sourcing, custom repository layer or domain-driven design. Such patterns should be introduced only when a concrete maintenance or scaling need justifies them. The existing controller-based backend can evolve toward dedicated application services as workflow complexity increases.

### 2.4 Communication and trust boundaries

The client sends authenticated API requests and renders the returned data. The API validates inputs, permissions and current workflow state before querying or writing the database. Response models expose only information authorized for that caller. The client is not trusted to enforce security rules.

Production communication uses HTTPS over an approved company network path. SQL Server access is restricted to the API's service identity and authorized administrative tools. Database credentials and server secrets never belong in the desktop application. Local HTTP is permitted only on loopback for development.

### 2.5 Technology stack

| Area | Selection |
|---|---|
| Desktop | Tauri 2, Windows WebView2 |
| UI | React, TypeScript, Tailwind CSS |
| Localization | Frontend translation library; final selection pending |
| API | ASP.NET Core Web API, C# (.NET 10 development baseline) |
| Identity | ASP.NET Core Identity; bearer-token authentication |
| Persistence | Entity Framework Core, Microsoft SQL Server |
| Attachment storage | SQL Server binary content and metadata |
| Search | SQL Server and EF Core relational search with database-driven Arabic-English terminology expansion and relevance ranking |
| Version control | Git, approved GitHub/company repository |

Use supported and compatible versions and pin dependencies during implementation. Production SQL Server must be appropriately licensed; Developer Edition is for development and testing, not production.

## 3. Core application workflows

### 3.1 Account lifecycle and permissions

Employees request access using a work email. Manager approval activates an account; rejection or deactivation prevents protected access while preserving history. The first manager is provisioned through controlled administration, not public registration. Role and active-account checks are performed on the server, including requests carrying previously issued credentials.

Employees access published documentation and their own proposals. Managers additionally access identifiable authorship, review queues, audit information and administrative dashboard statistics. Employees may edit their own cases directly but propose changes to another author's case. Managers may directly edit eligible cases while retaining the original owner. Detailed permissions and acceptance criteria are maintained in Requirements.

### 3.2 Documentation lifecycle

Cases have stable identities and immutable documentation revisions. Creation publishes the first revision. Direct edits create a new published snapshot and advance the current-publication pointer without overwriting prior content. Original ownership remains unchanged.

Employees submit proposed changes against a specific published base revision. Each case permits at most one pending request. Pending proposals block further employee proposals and direct edits by managers who are not the original owner. Original owners, including manager owners, retain direct editing rights. If an owner publishes a newer revision, the pending request becomes outdated and must be rejected with feedback before the restriction is released.

```mermaid
flowchart TD
    P[Published case] --> Q[Employee submits proposal against current base]
    Q --> R[Pending review]
    R --> C{Manager decision}
    C -->|Approve; base still current| A[Publish proposal as next version]
    C -->|Reject with feedback| B[Keep existing published version]
    C -->|Attempt approval with outdated base| X[Reject operation; request remains pending]
    X --> R
    A --> N[Commit decision, audit event and private notification]
    B --> N
```

*Figure 2. Target proposal-review workflow. The API must revalidate eligibility at decision time; the UI cannot authorize a decision.*

### 3.3 Manager review and notifications

The manager review interface compares the original base, the proposed documentation and, when useful, the current published documentation. Providing the current snapshot helps explain conflicts caused by intervening owner edits. The review API is implemented through Milestone 10; the desktop review interface remains planned.

Approval publishes the proposed revision only if its base is still current. Rejection requires nonblank feedback and preserves the proposal for authorized review. Decisions, relevant publication changes, audit events and requester notifications form one atomic operation. Failed decisions produce no success notification.

A direct manager edit of another user's case also creates an audit event and a private notification to the original owner in the publication transaction. Own-case edits do not create this notification. Notification access is restricted to its recipient, including for managers. MVP delivery is through the application inbox and review queue rather than email or external messaging.

### 3.4 Search and content presentation

Ordinary search and published history exclude unpublished proposals; search additionally excludes superseded published revisions. Extend the existing `GET /api/cases` list endpoint with optional query, module and ERP version filters, relevance ordering and pagination while preserving existing client behavior.

The API contains a search normalization component and a bilingual query expansion component. SQL Server stores language-independent ERP concepts and their Arabic/English terms. The expansion component identifies known multi-word phrases first, expands active terms in both directions, preserves unmatched input and deduplicates equivalent concepts. Each distinct concept must match at least one searchable field through one of its alternatives. Ambiguous mappings are handled explicitly rather than blindly expanding unrelated meanings.

The relational query restricts candidates to current published revisions, applies filters, scores field matches and orders/paginates before projecting role-appropriate results. Original matches receive preference over translations and lower-priority synonyms; equivalent hits within a field/concept do not accumulate duplicate credit. Use parameterized literal substring matching for error strings and SQL identifiers, not executable SQL from documentation. Arabic normalization must be compatible between the query and searchable content; original revision content stays unchanged. The exact normalized-content representation, collation and query translation will be validated during implementation.

```mermaid
flowchart LR
    UI[Desktop search] --> API[Cases API]
    API --> N[Text normalization]
    N --> X[Query expansion]
    X --> T[(SearchConcepts and SearchTerms)]
    X --> Q[Filter and rank current revisions]
    Q --> DB[(SQL Server case data)]
    Q --> DTO[Role-appropriate paginated results]
```

Search components remain inside the existing single API deployment. No AI model, external translation service, vector database or independent search server is required. Full-text search is a possible future optimization, not a substitute for bilingual terminology mapping. Measure real Arabic/English queries and SQL identifiers before changing the indexing strategy.

The client supports Arabic and English labels and right-to-left layout where appropriate. Technical code and SQL remain left-to-right and are rendered as inert text, never executed. Case content supports Unicode and mixed-language documentation.

### 3.5 Attachments

All attachment access passes through authorized API operations. Files and their metadata are associated with specific revisions and stored in SQL Server. Historical attachments remain available according to revision access rules. Authorized users may retrieve proposal attachments through permitted review workflows; ordinary published-case endpoints do not expose unpublished content.

Case responses contain metadata, not file bytes. The client retrieves the binary content separately when displaying or downloading a permitted attachment. Uploads require type, size and content validation, safe filenames and company-approved scanning controls where applicable. File limits and allowlists are defined in Requirements; malware scanning and deployment validation remain release gates.

### 3.6 Manager audit and dashboard

The desktop manager area provides a read-only audit browser and a separate dashboard. The API enforces active-manager authorization independently of UI visibility. Audit responses use restricted DTOs; list views omit operational metadata until event details are requested. Sensitive administrative responses must not be cached. Employee-facing APIs remain separate and preserve contributor anonymity.

Dashboard statistics are calculated on demand from authoritative SQL Server business tables, with historical audit events supplying activity trends. The client renders summary cards, request status and module charts, seven-day activity trends and recent activity. No separate reporting database, background aggregation service or analytics deployment is needed. Independent aggregate queries can observe concurrent changes; the dashboard is an operational overview rather than a transaction-consistent financial report. Audit records are business activity history, not a substitute for diagnostic logging, security monitoring or tamper-resistant storage.

## 4. Data architecture and consistency

SQL Server is the authoritative data store. Its principal data groups are identity and registration, ERP modules, cases and revisions, proposal reviews, revision-associated keywords/related cases/attachments, private notifications and audit logs. The detailed entities, relationships, columns, indexes and constraints are defined in [Database Design](Database-Design.md).

### 4.1 Integrity guarantees

- A current-publication pointer must refer to a published revision belonging to the same case.
- Published version numbers are unique within a case; submitted documentation content remains immutable.
- A filtered database uniqueness constraint reinforces the one-pending-request policy.
- A proposed revision and its request, associated content and submission audit event are created atomically without moving the published pointer.
- Case writes and review decisions must validate the relevant base revision and current state within appropriate transaction boundaries. Direct edits use case concurrency protection; manager decision concurrency must also be enforced and verified during implementation.
- Failed operations must not leave orphan revisions, partially published changes or success audit/notification records. Expected concurrency conflicts produce controlled conflict responses; unexpected errors are not disguised as conflicts.
- Decision notifications are unique per request; manager-update notifications reference published revisions. Referential integrity preserves history when accounts are deactivated.

The database schema remains the final line of defense for invariants that can be expressed as constraints. Application-level checks provide meaningful feedback and enforce rules that span entities. Detailed isolation choices, index definitions and SQL error mappings belong in Database Design and API documentation rather than this architecture overview.

## 5. Cross-cutting concerns

| Concern | Design approach |
|---|---|
| Authentication | Identity-managed credentials and bearer access tokens. Protect refresh credentials if used; verify expiry and revocation behavior. |
| Authorization | Active-account, role and resource checks on protected API operations; employee-safe response contracts and manager-only review models. |
| Author anonymity | Do not expose other authors' names, emails or user IDs in employee responses, history, search or attachment metadata. User-entered identifying content requires content-handling guidance. |
| Session security | Keep access tokens in memory where practical; use approved OS-backed credential storage if persistence is necessary. Logout clears local credentials and revokes server-side refresh/session state where supported. Do not assume logout automatically invalidates every issued token. |
| Input security | Validate fields and referenced resources on the API; parameterize queries; escape untrusted content and sanitize any supported rich text. |
| Auditability | Record significant account and case actions, decisions, actor, target, outcome and UTC time. Restrict audit access and avoid recording secrets or unnecessary customer data. |
| Reliability | Use atomic workflow writes, explicit concurrency protection and tested recovery procedures. Clients reload current state before retrying a conflict. |
| Performance | Paginate collections, project only necessary fields, fetch attachment bytes on demand and review database indexes against representative queries. |
| Localization | Unicode storage, Arabic/English UI, locale-aware display dates, UTC persistence and LTR technical code. |
| Observability | Structured application logging, safe error responses and a basic health check before shared deployment. Operational audit records are distinct from diagnostic logs. |

Work-email validation alone does not prove ownership. Company-approved verification, invitations or administrative identity checks are required before production. Secrets, certificates and connection strings must remain outside source control and client packages. Password policy, lockout, rate limits, TLS, database least privilege and retention must be validated with company IT.

## 6. Significant design decisions and trade-offs

| Decision | Rationale | Trade-off / mitigation |
|---|---|---|
| Centralized client–server instead of direct database clients | One enforcement point for permissions, workflows and shared state. | Shared use depends on API/network availability; no offline editing in MVP. |
| Tauri with React/TypeScript instead of a browser-only UI or heavier desktop runtime | Meets the Windows desktop requirement while reusing web UI skills and native integration. | WebView2 and Windows distribution prerequisites must be tested; native capabilities require careful permission configuration. |
| One API deployment instead of microservices | Appropriate to a small internal product; simpler deployment, debugging and atomic workflows. | Components cannot scale independently; maintain logical boundaries and refactor only when justified. |
| ASP.NET Core and SQL Server with EF Core | Fits the team's technical environment and relational workflow requirements. | SQL Server licensing and operational expertise are required; inspect generated queries and migrations. |
| Full immutable snapshots rather than overwriting rows or storing only diffs | Straightforward historical reads, comparisons and recovery of prior documentation. | Repeated content and attachments consume storage; monitor growth and consider deduplication only if needed. |
| One pending proposal per case | Avoids competing review decisions and simplifies manager workflow. | Serializes employee proposals; outdated requests require prompt manager resolution. Owners retain direct editing rights. |
| Store attachment bytes in SQL Server instead of separate filesystem/object storage | Keeps content, metadata, revision associations and backup/restore in one transactional system. | Larger database, transaction logs and backups; limit upload sizes and monitor capacity. Revisit storage strategy if usage warrants. |
| Role-specific DTOs rather than returning entities | Enforces the response boundary and preserves employee anonymity. | Additional projections and tests; reuse safe common models without sharing restricted properties. |
| Database-driven bilingual relational search | Arabic and English ERP terminology can evolve without external services; preserves literal technical identifiers. | Cross-language coverage depends on maintained mappings; substring queries and scoring need realistic benchmarks. AI and dedicated search infrastructure are deferred. |
| Identity-managed authentication rather than immediate enterprise SSO | Enables local development and approved-account workflow without external integration. | Account verification and credential lifecycle remain application responsibilities; adopt enterprise SSO if company policy requires it. |

These decisions are architecture-level baselines, not an obligation to introduce every possible pattern. If a decision changes, record its context, alternatives and consequences in an ADR and update the relevant design sections. Avoid maintaining duplicate decision histories in this document.

## 7. Deployment architecture

### 7.1 Local development and controlled demonstration

```mermaid
flowchart TB
    subgraph PC[Developer Windows PC]
        UI[Tauri desktop client] -->|HTTP loopback| API[ASP.NET Core API]
        API --> DB[(Local SQL Server)]
    end
```

All three tiers run on the developer's workstation. This is a development and controlled demonstration environment, not a multi-user deployment. Use test data without unapproved customer information or production credentials. Back up data and attachment bytes before significant changes.

### 7.2 Centralized company deployment

```mermaid
flowchart TB
    subgraph W[Employee and manager Windows workstations]
        E[Employee desktop client]
        M[Manager desktop client]
    end
    subgraph C[Approved company infrastructure]
        API[Company-managed API host]
        DB[(Restricted SQL Server<br/>Data and attachments)]
        API -->|Restricted SQL access| DB
    end
    E -->|HTTPS / approved LAN or VPN| API
    M -->|HTTPS / approved LAN or VPN| API
```

The API and SQL Server may be hosted together or separately according to IT approval, capacity and security requirements. Desktop clients use an environment-configured HTTPS API address, not localhost. No database credentials are distributed to workstations. The MVP has no automatic local-to-server synchronization or offline editing.

### 7.3 Distribution and cutover

Distribute a tested Tauri executable or approved package for the pilot. Verify WebView2, runtime requirements, endpoint protection, signing and API compatibility on clean target workstations. An installer is optional subject to company policy; automatic updates are outside the MVP.

Before migration, obtain IT approval, provision licensed infrastructure and rehearse restoration. Freeze source writes, take a verified SQL Server backup, restore the database and its migration history on the target, apply only necessary reviewed migrations, configure API secrets/TLS and validate accounts, revisions, search and sample attachment downloads. Then redirect clients to the central endpoint. Preserve the source backup and plan reconciliation before rolling back any deployment that has accepted new writes. Detailed execution steps should live in a deployment runbook.

## 8. Scope, risks and validation

### 8.1 MVP exclusions

AI-generated solutions, direct ERP integrations, mobile support, offline editing, real-time collaboration, external notification channels, automatic updates, user-managed drafts and PDF export are outside the MVP. Milestone 14 PDF export was explicitly deferred on 2026-12-16; PDF attachments remain supported. Enterprise SSO is deferred unless required by company policy.

### 8.2 Risks and open decisions

| Risk or dependency | Required action |
|---|---|
| Hosting, licensing and production network access | Agree infrastructure, TLS, service identity and firewall rules with IT. |
| Authentication and employee verification | Confirm verification, session revocation, credential storage and production security policy. |
| Attachment growth and malicious uploads | Establish limits, scanning policy, capacity monitoring and backup retention. |
| Arabic/English search quality | Test realistic cases and identifiers before selecting additional search infrastructure. |
| Concurrent manager decisions | Implement and verify transactional review, stale-base rejection and competing decision handling. |
| Deployment recovery | Define recovery objectives, backup frequency, retention and restoration testing with IT. |
| UI distribution and compatibility | Verify desktop packaging, WebView2, security controls and target workstation behavior. |

### 8.3 Implementation status and verification

The backend baseline through Milestone 9 includes account approval and access checks, case creation and published history, direct editing, employee proposal submission and private request retrieval. The developer reported completion of the Milestone 9 manual tests, including concurrency, authorization and database integrity checks. These results have not been independently reproduced here.

Manager review and notifications through Milestone 11 have developer-reported manual verification. Milestones 12 and 13 implementation and compilation are developer-reported; comprehensive search and attachment verification remains deferred. Manager audit retrieval and dashboard API implementation/build through Milestone 15.7 are developer-reported; comprehensive audit/dashboard verification remains deferred. Final backend security review, desktop implementation and deployment validation remain upcoming. PDF export is deferred until after MVP; AI search remains postponed.

Architecture acceptance requires verification of server-enforced permissions and anonymity, immutable history, atomic writes, conflict handling, attachment authorization, manager-only audit/dashboard access, aggregate correctness, bilingual presentation and backup/restore. Detailed test procedures and bug history should be maintained separately; this section is not a substitute for test evidence.

## 9. Related documentation and references

- [Requirements](Requirements.md) — functional scope and business rules.
- [Database Design](Database-Design.md) — schema and data integrity.
- API contracts / OpenAPI, regression tests, deployment runbook and ADRs — separate documentation to establish or consolidate as implementation progresses.
- [Tauri configuration and bundling](https://v2.tauri.app/reference/config/)
- [Tauri Windows distribution](https://v2.tauri.app/distribute/windows-installer/)
- [ASP.NET Core Identity API authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization)
- [EF Core migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying)
- [SQL Server database restore](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/restore-a-database-to-a-new-location-sql-server)

## Milestone 13 - Attachment management (2026-12-16)

The desktop client keeps selected local files until the user submits a case, direct edit or proposal. The API accepts multipart documentation and files in one request; existing JSON submissions remain supported for requests without new files. The server validates documentation and file content before transactional persistence. Each revision owns its attachment snapshot; retaining a file copies its bytes and metadata into a new revision-specific row. The existing SQL Server storage model is sufficient. Temporary upload staging, background cleanup and separate file storage are excluded from this MVP.

Binary data is fetched only on authorized preview or download requests, separate from metadata. Published files are accessible to active staff; private proposal files are restricted to the requester and managers. Images are previewed through authenticated requests; other formats are forced downloads. The design avoids putting bearer credentials in URLs. Size limits and basic format validation reduce risk but do not replace malware scanning, resource monitoring and security verification. Repeated attachment snapshots increase database and backup size; monitor actual growth before introducing deduplication.

using ErpKnowledgeBase.Api.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ErpKnowledgeBase.Api.Services.Search;

namespace ErpKnowledgeBase.Api.Data;

/// <summary>
/// EF Core context for ASP.NET Core Identity and the ERP Knowledge Base.
/// All application relationships and SQL Server constraints are configured here.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<User>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // Application tables. Identity also configures its own supporting tables.
    public DbSet<RegistrationRequest> RegistrationRequests => Set<RegistrationRequest>();
    public DbSet<Case> Cases => Set<Case>();
    public DbSet<CaseRevision> CaseRevisions => Set<CaseRevision>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<CaseRevisionKeyword> CaseRevisionKeywords => Set<CaseRevisionKeyword>();
    public DbSet<CaseRevisionRelatedCase> CaseRevisionRelatedCases => Set<CaseRevisionRelatedCase>();
    public DbSet<CaseEditRequest> CaseEditRequests => Set<CaseEditRequest>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SearchConcept> SearchConcepts => Set<SearchConcept>();
    public DbSet<SearchTerm> SearchTerms => Set<SearchTerm>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Configure Identity keys and relationships before customizing its User table.
        base.OnModelCreating(builder);


        // ---------------------------------------------------------------------
        // SEARCH FUNCTIONS: server-side Arabic and English normalization.
        // ---------------------------------------------------------------------

        builder.HasDbFunction(
            typeof(SearchDatabaseFunctions).GetMethod(
                nameof(SearchDatabaseFunctions.NormalizeSearchText),
                new[] { typeof(string) })!)

            .HasName("NormalizeSearchText")

            .HasSchema("dbo")

            .IsNullable(false);


        // ---------------------------------------------------------------------
        // USERS: Identity-managed credentials, account state, and work email.
        // ---------------------------------------------------------------------
        builder.Entity<User>(entity =>
        {
            entity.ToTable("Users");

            entity.Property(u => u.FullName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(u => u.AccountStatus)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(u => u.CreatedAtUtc)
                .IsRequired();

            // Work email uniqueness; Identity's default username index remains.
            entity.HasIndex(u => u.NormalizedEmail)
                .IsUnique()
                .HasDatabaseName("IX_Users_NormalizedEmail")
                .HasFilter("[NormalizedEmail] IS NOT NULL");
        });
        // ---------------------------------------------------------------------
        // REGISTRATION REQUESTS: manager approval/rejection of new accounts.
        // ---------------------------------------------------------------------
        builder.Entity<RegistrationRequest>(entity =>
        {
            entity.ToTable("RegistrationRequests", table =>
            {
                // A pending request is not reviewed; a decision has a reviewer/time.
                table.HasCheckConstraint(
                    "CK_RegistrationRequests_Review",
                    @"(
                        ([Status] = 'Pending'
                            AND [ReviewedByUserId] IS NULL
                            AND [ReviewedAtUtc] IS NULL)
                        OR
                        ([Status] IN ('Approved', 'Rejected')
                            AND [ReviewedByUserId] IS NOT NULL
                            AND [ReviewedAtUtc] IS NOT NULL)
                    )");
            });

            entity.HasKey(r => r.RegistrationRequestId);

            entity.Property(r => r.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(r => r.DecisionNote)
                .HasMaxLength(1000);

            entity.HasOne(r => r.Requester)
                .WithMany()
                .HasForeignKey(r => r.RequesterUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ReviewedBy)
                .WithMany()
                .HasForeignKey(r => r.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Supports listing pending requests in submission order.
            entity.HasIndex(r => new { r.Status, r.SubmittedAtUtc });
        });

        // ---------------------------------------------------------------------
        // CASES: permanent case IDs, original authors, and current revisions.
        // ---------------------------------------------------------------------
        builder.Entity<Case>(entity =>
        {
            entity.ToTable("Cases");
            entity.HasKey(c => c.CaseId);
            // Automatically generate a unique CaseId in SQL Server.
            entity.Property(c => c.CaseId)
                .UseIdentityColumn();

            entity.Property(c => c.CreatedAtUtc)
                .IsRequired();

            // Detect competing edits/publication updates to a case.
            entity.Property(c => c.RowVersion)
                .IsRowVersion();

            entity.HasOne(c => c.Author)
                .WithMany()
                .HasForeignKey(c => c.AuthorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(c => c.Revisions)
                .WithOne(r => r.Case)
                .HasForeignKey(r => r.CaseId)
                .OnDelete(DeleteBehavior.Restrict);

            // Composite FK guarantees that the current revision belongs to this case.
            // CurrentPublishedRevisionId is nullable during initial creation.
            entity.HasOne(c => c.CurrentPublishedRevision)
                .WithMany()
                .HasForeignKey(c => new { c.CaseId, c.CurrentPublishedRevisionId })
                .HasPrincipalKey(r => new { r.CaseId, r.RevisionId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------------------------------------------------------------------
        // CASE REVISIONS: immutable content snapshots and publication details.
        // ---------------------------------------------------------------------
        builder.Entity<CaseRevision>(entity =>
        {
            entity.ToTable("CaseRevisions");
            entity.HasKey(r => r.RevisionId);

            // Principal key used by composite FKs on Cases and CaseEditRequests.
            entity.HasAlternateKey(r => new { r.CaseId, r.RevisionId });

            entity.Property(r => r.Title)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(r => r.ProblemDescription).IsRequired();
            entity.Property(r => r.Solution).IsRequired();
            entity.Property(r => r.TroubleshootingSteps).IsRequired();
            entity.Property(r => r.VerificationSteps).IsRequired();
            entity.Property(r => r.SqlScript).HasColumnType("nvarchar(max)");

            entity.HasOne(r => r.SubmittedBy)
                .WithMany()
                .HasForeignKey(r => r.SubmittedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Module)
                .WithMany(m => m.CaseRevisions)
                .HasForeignKey(r => r.ModuleId)
                .OnDelete(DeleteBehavior.Restrict);

            // Published revision numbers must be unique within each case.
            // Unpublished proposals have a NULL PublishedVersionNumber.
            entity.HasIndex(r => new { r.CaseId, r.PublishedVersionNumber })
                .IsUnique()
                .HasFilter("[PublishedVersionNumber] IS NOT NULL");
        });

       // ---------------------------------------------------------------------
        // MODULES: ERP module lookup used by case revisions.
        // ---------------------------------------------------------------------
        builder.Entity<Module>(entity =>
        {
            entity.ToTable("Modules");
            entity.HasKey(m => m.ModuleId);

            entity.Property(m => m.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(m => m.ArabicName)
                .HasMaxLength(150);

            entity.Property(m => m.IsActive)
                .IsRequired();

            entity.HasIndex(m => m.Name).IsUnique();
        });

       // ---------------------------------------------------------------------
        // REVISION KEYWORDS: searchable terms tied to a specific snapshot.
        // ---------------------------------------------------------------------
        builder.Entity<CaseRevisionKeyword>(entity =>
        {
            entity.ToTable("CaseRevisionKeywords");
            entity.HasKey(k => new { k.RevisionId, k.NormalizedKeyword });

            entity.Property(k => k.NormalizedKeyword)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(k => k.DisplayKeyword)
                .HasMaxLength(200);

            entity.HasOne(k => k.Revision)
                .WithMany(r => r.Keywords)
                .HasForeignKey(k => k.RevisionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

       // ---------------------------------------------------------------------
        // RELATED CASES: links from a revision to other documented cases.
        // ---------------------------------------------------------------------
        builder.Entity<CaseRevisionRelatedCase>(entity =>
        {
            entity.ToTable("CaseRevisionRelatedCases", table =>
            {
                // Basic ID check; the API must separately reject self-links.
                table.HasCheckConstraint(
                    "CK_CaseRevisionRelatedCases_PositiveIds",
                    "[RevisionId] > 0 AND [RelatedCaseId] > 0");
            });

            entity.HasKey(rc => new { rc.RevisionId, rc.RelatedCaseId });

            entity.HasOne(rc => rc.Revision)
                .WithMany(r => r.RelatedCases)
                .HasForeignKey(rc => rc.RevisionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(rc => rc.RelatedCase)
                .WithMany()
                .HasForeignKey(rc => rc.RelatedCaseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------------------------------------------------------------------
        // CASE EDIT REQUESTS: proposed revisions and manager decisions.
        // ---------------------------------------------------------------------
        builder.Entity<CaseEditRequest>(entity =>
        {
            entity.ToTable("CaseEditRequests", table =>
            {
                table.HasCheckConstraint(
                    "CK_CaseEditRequests_Review",
                    @"(
                        ([Status] = 'Pending'
                            AND [ReviewedByUserId] IS NULL
                            AND [ReviewedAtUtc] IS NULL)
                        OR
                        ([Status] IN ('Approved', 'Rejected')
                            AND [ReviewedByUserId] IS NOT NULL
                            AND [ReviewedAtUtc] IS NOT NULL)
                    )");

                // Rejection feedback is mandatory, including at database level.
                table.HasCheckConstraint(
                    "CK_CaseEditRequests_RejectionNote",
                    @"(
                        [Status] <> 'Rejected'
                        OR
                        ([DecisionNote] IS NOT NULL
                            AND LEN(LTRIM(RTRIM([DecisionNote]))) > 0)
                    )");
            });

           entity.HasKey(e => e.EditRequestId);

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(e => e.DecisionNote)
                .HasMaxLength(2000);

            entity.HasOne(e => e.Case)
                .WithMany()
                .HasForeignKey(e => e.CaseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.RequestedBy)
                .WithMany()
                .HasForeignKey(e => e.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ReviewedBy)
                .WithMany()
                .HasForeignKey(e => e.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Both base and proposed revisions must belong to the edit request's case.
            entity.HasOne(e => e.BaseRevision)
                .WithMany()
                .HasForeignKey(e => new { e.CaseId, e.BaseRevisionId })
                .HasPrincipalKey(r => new { r.CaseId, r.RevisionId })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ProposedRevision)
                .WithMany()
                .HasForeignKey(e => new { e.CaseId, e.ProposedRevisionId })
                .HasPrincipalKey(r => new { r.CaseId, r.RevisionId })
                .OnDelete(DeleteBehavior.Restrict);

            // A proposed revision can belong to only one edit request.
            entity.HasIndex(e => e.ProposedRevisionId).IsUnique();
            entity.HasIndex(e => new { e.Status, e.SubmittedAtUtc });


            // Allow only one pending edit request per case,
            // regardless of the employee or base revision.

            entity.HasIndex(e => e.CaseId)
                .HasDatabaseName("UX_CaseEditRequests_Pending")
                .IsUnique()
                .HasFilter("[Status] = 'Pending'");

        });
        // ---------------------------------------------------------------------
        // NOTIFICATIONS: private edit request decisions
        // and manager case update notifications.
        // ---------------------------------------------------------------------

        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications", table =>
            {
                table.HasCheckConstraint(
                    "CK_Notifications_TypeReference",
                    @"(
                (
                    [Type] IN (
                        'EditRequestApproved',
                        'EditRequestRejected'
                    )
                    AND [EditRequestId] IS NOT NULL
                    AND [RevisionId] IS NULL
                )
                OR
                (
                    [Type] = 'CaseUpdatedByManager'
                    AND [EditRequestId] IS NULL
                    AND [RevisionId] IS NOT NULL
                )
            )");
            });

            entity.HasKey(n => n.NotificationId);


            // Store enum values as readable strings.

            entity.Property(n => n.Type)
                .HasConversion<string>()
                .HasMaxLength(50)
                .IsRequired();


            // Notification recipient.

            entity.HasOne(n => n.Recipient)
                .WithMany()
                .HasForeignKey(n => n.RecipientUserId)
                .OnDelete(DeleteBehavior.Restrict);


            // Optional one-to-one edit request relationship.

            entity.HasOne(n => n.EditRequest)
                .WithOne(e => e.Notification)
                .HasForeignKey<Notification>(
                    n => n.EditRequestId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);


            // Optional published revision relationship.

            entity.HasOne(n => n.Revision)
                .WithMany()
                .HasForeignKey(n => n.RevisionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);


            // Only one decision notification per edit request.

            entity.HasIndex(n => n.EditRequestId)
                .IsUnique()
                .HasFilter("[EditRequestId] IS NOT NULL");


            // Supports retrieving a user's notifications.

            entity.HasIndex(n => new
            {
                n.RecipientUserId,
                n.CreatedAtUtc
            });
        });


        // ---------------------------------------------------------------------
        // ATTACHMENTS: file content stored in SQL Server with revision metadata.
        // ---------------------------------------------------------------------
        builder.Entity<Attachment>(entity =>
        {
            entity.ToTable("Attachments");
            entity.HasKey(a => a.AttachmentId);

            entity.Property(a => a.FileContent)
                .HasColumnType("varbinary(max)")
                .IsRequired();

            entity.Property(a => a.DisplayFileName)
                .HasMaxLength(255)
                .IsRequired();

            entity.Property(a => a.ContentType)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(a => a.SizeBytes).IsRequired();
            entity.Property(a => a.Checksum).HasMaxLength(128);

            entity.HasOne(a => a.Revision)
                .WithMany(r => r.Attachments)
                .HasForeignKey(a => a.RevisionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.UploadedBy)
                .WithMany()
                .HasForeignKey(a => a.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => a.RevisionId);
        });

        // ---------------------------------------------------------------------
        // AUDIT LOGS: historical records of actions and administrative decisions.
        // ---------------------------------------------------------------------
        builder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(a => a.AuditLogId);

            entity.Property(a => a.Action)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(a => a.TargetType)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(a => a.TargetId)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(a => a.Outcome)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(a => a.Metadata)
                .HasColumnType("nvarchar(max)");

            entity.HasOne(a => a.Actor)
                .WithMany()
                .HasForeignKey(a => a.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => a.OccurredAtUtc);
        });


        // ---------------------------------------------------------------------
        // SEARCH CONCEPTS: language-independent ERP terminology.
        // ---------------------------------------------------------------------

        builder.Entity<SearchConcept>(entity =>
        {
            entity.ToTable("SearchConcepts", table =>
            {
                table.HasCheckConstraint(
                    "CK_SearchConcepts_ConceptKey",
                    "LEN(LTRIM(RTRIM([ConceptKey]))) > 0");
            });


            entity.HasKey(c => c.ConceptId);


            entity.Property(c => c.ConceptKey)
                .HasMaxLength(100)
                .IsRequired();


            entity.Property(c => c.Description)
                .HasMaxLength(500);


            entity.Property(c => c.IsActive)
                .IsRequired();


            entity.Property(c => c.CreatedAtUtc)
                .IsRequired();


            // Prevent duplicate search concepts.

            entity.HasIndex(c => c.ConceptKey)
                .IsUnique()
                .HasDatabaseName("UX_SearchConcepts_ConceptKey");
        });


        // ---------------------------------------------------------------------
        // SEARCH TERMS: multilingual terminology and normalized equivalents.
        // ---------------------------------------------------------------------

        builder.Entity<SearchTerm>(entity =>
        {
            entity.ToTable("SearchTerms", table =>
            {
                table.HasCheckConstraint(
                    "CK_SearchTerms_Term",
                    "LEN(LTRIM(RTRIM([Term]))) > 0");

                table.HasCheckConstraint(
                    "CK_SearchTerms_NormalizedTerm",
                    "LEN(LTRIM(RTRIM([NormalizedTerm]))) > 0");

                table.HasCheckConstraint(
                    "CK_SearchTerms_LanguageCode",
                    "[LanguageCode] IN ('ar', 'en')");
            });


            entity.HasKey(t => t.SearchTermId);


            entity.Property(t => t.Term)
                .HasMaxLength(200)
                .IsUnicode(true)
                .IsRequired();


            entity.Property(t => t.NormalizedTerm)
                .HasMaxLength(200)
                .IsUnicode(true)
                .IsRequired();


            entity.Property(t => t.LanguageCode)
                .HasMaxLength(10)
                .IsUnicode(false)
                .IsRequired();


            entity.Property(t => t.IsSynonym)
                .IsRequired();


            entity.Property(t => t.IsActive)
                .IsRequired();


            entity.Property(t => t.CreatedAtUtc)
                .IsRequired();


            // Each search term belongs to one concept.

            entity.HasOne(t => t.Concept)
                .WithMany(c => c.Terms)
                .HasForeignKey(t => t.ConceptId)
                .OnDelete(DeleteBehavior.Restrict);


            // Prevent duplicate normalized terms within
            // the same concept and language.

            entity.HasIndex(t => new
            {
                t.ConceptId,
                t.LanguageCode,
                t.NormalizedTerm
            })
            .IsUnique()
            .HasDatabaseName("UX_SearchTerms_Concept_Language_Term");


            // Supports efficient terminology lookup
            // during bilingual query expansion.

            entity.HasIndex(t => t.NormalizedTerm)
                .HasDatabaseName("IX_SearchTerms_NormalizedTerm");
        });


    }
}
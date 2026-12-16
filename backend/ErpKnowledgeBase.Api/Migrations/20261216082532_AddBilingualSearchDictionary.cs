using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpKnowledgeBase.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBilingualSearchDictionary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CaseEditRequests_Pending",
                table: "CaseEditRequests");

            migrationBuilder.CreateTable(
                name: "SearchConcepts",
                columns: table => new
                {
                    ConceptId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConceptKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchConcepts", x => x.ConceptId);
                    table.CheckConstraint("CK_SearchConcepts_ConceptKey", "LEN(LTRIM(RTRIM([ConceptKey]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "SearchTerms",
                columns: table => new
                {
                    SearchTermId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConceptId = table.Column<int>(type: "int", nullable: false),
                    Term = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalizedTerm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LanguageCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    IsSynonym = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchTerms", x => x.SearchTermId);
                    table.CheckConstraint("CK_SearchTerms_LanguageCode", "[LanguageCode] IN ('ar', 'en')");
                    table.CheckConstraint("CK_SearchTerms_NormalizedTerm", "LEN(LTRIM(RTRIM([NormalizedTerm]))) > 0");
                    table.CheckConstraint("CK_SearchTerms_Term", "LEN(LTRIM(RTRIM([Term]))) > 0");
                    table.ForeignKey(
                        name: "FK_SearchTerms_SearchConcepts_ConceptId",
                        column: x => x.ConceptId,
                        principalTable: "SearchConcepts",
                        principalColumn: "ConceptId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseEditRequests_RequestedByUserId",
                table: "CaseEditRequests",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_CaseEditRequests_Pending",
                table: "CaseEditRequests",
                column: "CaseId",
                unique: true,
                filter: "[Status] = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "UX_SearchConcepts_ConceptKey",
                table: "SearchConcepts",
                column: "ConceptKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SearchTerms_NormalizedTerm",
                table: "SearchTerms",
                column: "NormalizedTerm");

            migrationBuilder.CreateIndex(
                name: "UX_SearchTerms_Concept_Language_Term",
                table: "SearchTerms",
                columns: new[] { "ConceptId", "LanguageCode", "NormalizedTerm" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SearchTerms");

            migrationBuilder.DropTable(
                name: "SearchConcepts");

            migrationBuilder.DropIndex(
                name: "IX_CaseEditRequests_RequestedByUserId",
                table: "CaseEditRequests");

            migrationBuilder.DropIndex(
                name: "UX_CaseEditRequests_Pending",
                table: "CaseEditRequests");

            migrationBuilder.CreateIndex(
                name: "UX_CaseEditRequests_Pending",
                table: "CaseEditRequests",
                columns: new[] { "RequestedByUserId", "CaseId", "BaseRevisionId" },
                unique: true,
                filter: "[Status] = 'Pending'");
        }
    }
}

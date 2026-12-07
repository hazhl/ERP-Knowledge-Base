using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpKnowledgeBase.Api.Migrations
{
    /// <inheritdoc />
    public partial class PreventDuplicatePendingEditRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CaseEditRequests_RequestedByUserId",
                table: "CaseEditRequests");

            migrationBuilder.CreateIndex(
                name: "UX_CaseEditRequests_Pending",
                table: "CaseEditRequests",
                columns: new[] { "RequestedByUserId", "CaseId", "BaseRevisionId" },
                unique: true,
                filter: "[Status] = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CaseEditRequests_Pending",
                table: "CaseEditRequests");

            migrationBuilder.CreateIndex(
                name: "IX_CaseEditRequests_RequestedByUserId",
                table: "CaseEditRequests",
                column: "RequestedByUserId");
        }
    }
}

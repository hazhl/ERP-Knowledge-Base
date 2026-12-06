using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpKnowledgeBase.Api.Migrations
{
    /// <inheritdoc />
    public partial class ExtendNotificationsForManagerEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_EditRequestId",
                table: "Notifications");

            migrationBuilder.AlterColumn<int>(
                name: "EditRequestId",
                table: "Notifications",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "RevisionId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Notifications",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EditRequestId",
                table: "Notifications",
                column: "EditRequestId",
                unique: true,
                filter: "[EditRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RevisionId",
                table: "Notifications",
                column: "RevisionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_TypeReference",
                table: "Notifications",
                sql: "(\r\n                (\r\n                    [Type] IN (\r\n                        'EditRequestApproved',\r\n                        'EditRequestRejected'\r\n                    )\r\n                    AND [EditRequestId] IS NOT NULL\r\n                    AND [RevisionId] IS NULL\r\n                )\r\n                OR\r\n                (\r\n                    [Type] = 'CaseUpdatedByManager'\r\n                    AND [EditRequestId] IS NULL\r\n                    AND [RevisionId] IS NOT NULL\r\n                )\r\n            )");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_CaseRevisions_RevisionId",
                table: "Notifications",
                column: "RevisionId",
                principalTable: "CaseRevisions",
                principalColumn: "RevisionId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_CaseRevisions_RevisionId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_EditRequestId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_RevisionId",
                table: "Notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_TypeReference",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "RevisionId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Notifications");

            migrationBuilder.AlterColumn<int>(
                name: "EditRequestId",
                table: "Notifications",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EditRequestId",
                table: "Notifications",
                column: "EditRequestId",
                unique: true);
        }
    }
}

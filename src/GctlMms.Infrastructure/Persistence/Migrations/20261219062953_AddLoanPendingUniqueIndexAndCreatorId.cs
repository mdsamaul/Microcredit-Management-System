using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLoanPendingUniqueIndexAndCreatorId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "Loans",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Loans_TenantId_MemberId_LoanProductId_Pending",
                table: "Loans",
                columns: new[] { "TenantId", "MemberId", "LoanProductId" },
                unique: true,
                filter: "[Status] IN (0, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Loans_TenantId_MemberId_LoanProductId_Pending",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Loans");
        }
    }
}

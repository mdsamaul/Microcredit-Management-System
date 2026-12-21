using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVoucherIsYearEndClosing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsYearEndClosing",
                table: "Vouchers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Vouchers_TenantId_IsYearEndClosing_Status_PostingDate",
                table: "Vouchers",
                columns: new[] { "TenantId", "IsYearEndClosing", "Status", "PostingDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vouchers_TenantId_IsYearEndClosing_Status_PostingDate",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "IsYearEndClosing",
                table: "Vouchers");
        }
    }
}

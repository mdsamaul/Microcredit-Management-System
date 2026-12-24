using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberUniqueNidIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Members_TenantId_NidNumber",
                table: "Members");

            migrationBuilder.CreateIndex(
                name: "IX_Members_TenantId_NidNumber",
                table: "Members",
                columns: new[] { "TenantId", "NidNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Members_TenantId_NidNumber",
                table: "Members");

            migrationBuilder.CreateIndex(
                name: "IX_Members_TenantId_NidNumber",
                table: "Members",
                columns: new[] { "TenantId", "NidNumber" });
        }
    }
}

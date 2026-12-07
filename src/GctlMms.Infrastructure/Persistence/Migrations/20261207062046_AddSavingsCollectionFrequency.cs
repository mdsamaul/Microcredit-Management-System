using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsCollectionFrequency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CollectionFrequency",
                table: "SavingsAccounts",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CollectionFrequency",
                table: "SavingsAccounts");
        }
    }
}

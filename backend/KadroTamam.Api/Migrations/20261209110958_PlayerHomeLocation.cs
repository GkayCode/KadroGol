using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KadroTamam.Api.Migrations
{
    /// <inheritdoc />
    public partial class PlayerHomeLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "PlayerProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "PlayerProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "City",
                table: "PlayerProfiles");

            migrationBuilder.DropColumn(
                name: "District",
                table: "PlayerProfiles");
        }
    }
}

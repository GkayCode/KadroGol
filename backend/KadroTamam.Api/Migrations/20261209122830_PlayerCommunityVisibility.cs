using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KadroTamam.Api.Migrations
{
    /// <inheritdoc />
    public partial class PlayerCommunityVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowInCommunity",
                table: "PlayerProfiles",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShowInCommunity",
                table: "PlayerProfiles");
        }
    }
}

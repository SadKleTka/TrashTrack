using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataManager.DataContract.Migrations
{
    /// <inheritdoc />
    public partial class BinArea : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "Bin",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LivingArea",
                table: "Bin",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Street",
                table: "Bin",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "District",
                table: "Bin");

            migrationBuilder.DropColumn(
                name: "LivingArea",
                table: "Bin");

            migrationBuilder.DropColumn(
                name: "Street",
                table: "Bin");
        }
    }
}

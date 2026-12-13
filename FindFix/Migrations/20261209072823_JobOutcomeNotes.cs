using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FindFix.Migrations
{
    /// <inheritdoc />
    public partial class JobOutcomeNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancellationNote",
                table: "JobRequests",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "DeclineReason",
                table: "JobRequests",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CancellationNote",
                table: "JobRequests");

            migrationBuilder.DropColumn(
                name: "DeclineReason",
                table: "JobRequests");
        }
    }
}

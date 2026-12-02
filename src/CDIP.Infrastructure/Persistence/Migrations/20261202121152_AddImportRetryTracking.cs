using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDIP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImportRetryTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "last_processing_error",
                table: "import_jobs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "retry_count",
                table: "import_jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "ck_import_jobs_retry_count",
                table: "import_jobs",
                sql: "retry_count >= 0 AND retry_count <= 5");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_import_jobs_retry_count",
                table: "import_jobs");

            migrationBuilder.DropColumn(
                name: "last_processing_error",
                table: "import_jobs");

            migrationBuilder.DropColumn(
                name: "retry_count",
                table: "import_jobs");
        }
    }
}

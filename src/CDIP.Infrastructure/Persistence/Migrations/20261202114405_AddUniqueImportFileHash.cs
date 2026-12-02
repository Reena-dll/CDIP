using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDIP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueImportFileHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_import_jobs_file_hash",
                table: "import_jobs");

            migrationBuilder.CreateIndex(
                name: "uq_import_jobs_file_hash",
                table: "import_jobs",
                column: "file_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_import_jobs_file_hash",
                table: "import_jobs");

            migrationBuilder.CreateIndex(
                name: "ix_import_jobs_file_hash",
                table: "import_jobs",
                column: "file_hash");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDIP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImportBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "import_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    import_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_number = table.Column<int>(type: "integer", nullable: false),
                    start_row_number = table.Column<int>(type: "integer", nullable: false),
                    end_row_number = table.Column<int>(type: "integer", nullable: false),
                    total_rows = table.Column<int>(type: "integer", nullable: false),
                    successful_rows = table.Column<int>(type: "integer", nullable: false),
                    failed_rows = table.Column<int>(type: "integer", nullable: false),
                    duplicate_rows = table.Column<int>(type: "integer", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_batches", x => x.id);
                    table.CheckConstraint("ck_import_batches_counters", "successful_rows >= 0\r\nAND failed_rows >= 0\r\nAND duplicate_rows >= 0\r\nAND total_rows =\r\n    successful_rows::bigint\r\n    + failed_rows\r\n    + duplicate_rows");
                    table.CheckConstraint("ck_import_batches_range", "batch_number > 0\r\nAND start_row_number > 0\r\nAND end_row_number >= start_row_number\r\nAND total_rows = end_row_number - start_row_number + 1");
                    table.ForeignKey(
                        name: "fk_import_batches_import_jobs",
                        column: x => x.import_job_id,
                        principalTable: "import_jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "uq_import_batches_job_batch",
                table: "import_batches",
                columns: new[] { "import_job_id", "batch_number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "import_batches");
        }
    }
}

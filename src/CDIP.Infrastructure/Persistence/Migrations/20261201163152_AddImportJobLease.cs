using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDIP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImportJobLease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lease_expires_at",
                table: "import_jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "lease_token",
                table: "import_jobs",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lease_expires_at",
                table: "import_jobs");

            migrationBuilder.DropColumn(
                name: "lease_token",
                table: "import_jobs");
        }
    }
}

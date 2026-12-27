using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.PostgresMigrations.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentLeavingEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LeavingEmailDays",
                table: "PartnerMember",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LeavingEmailLeavesAt",
                table: "PartnerMember",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LeavingEmailsOff",
                table: "PartnerMember",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LeavingEmailDays",
                table: "PartnerMember");

            migrationBuilder.DropColumn(
                name: "LeavingEmailLeavesAt",
                table: "PartnerMember");

            migrationBuilder.DropColumn(
                name: "LeavingEmailsOff",
                table: "PartnerMember");
        }
    }
}

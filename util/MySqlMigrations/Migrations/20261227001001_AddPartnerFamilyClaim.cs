using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.MySqlMigrations.Migrations
{
    /// <inheritdoc />
    public partial class AddPartnerFamilyClaim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartnerFamilyClaim",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PartnerMemberId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    InvitationCode = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    InvitationDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InvitationsSent = table.Column<int>(type: "int", nullable: false),
                    PersonalEmailsSent = table.Column<int>(type: "int", nullable: false),
                    ClaimedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Offer = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    PaidUntil = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EndedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CreationDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerFamilyClaim", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerFamilyClaim_PartnerMember_PartnerMemberId",
                        column: x => x.PartnerMemberId,
                        principalTable: "PartnerMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerFamilyClaim_OrganizationId",
                table: "PartnerFamilyClaim",
                column: "OrganizationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerFamilyClaim_PartnerMemberId",
                table: "PartnerFamilyClaim",
                column: "PartnerMemberId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartnerFamilyClaim");
        }
    }
}

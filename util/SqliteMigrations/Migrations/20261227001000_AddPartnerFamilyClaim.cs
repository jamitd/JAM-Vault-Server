using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.SqliteMigrations.Migrations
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
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PartnerMemberId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    InvitationCode = table.Column<Guid>(type: "TEXT", nullable: true),
                    InvitationDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    InvitationsSent = table.Column<int>(type: "INTEGER", nullable: false),
                    PersonalEmailsSent = table.Column<int>(type: "INTEGER", nullable: false),
                    ClaimedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Offer = table.Column<byte>(type: "INTEGER", nullable: false),
                    PaidUntil = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                });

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

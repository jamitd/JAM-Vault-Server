using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.PostgresMigrations.Migrations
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
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PartnerMemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvitationCode = table.Column<Guid>(type: "uuid", nullable: true),
                    InvitationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InvitationsSent = table.Column<int>(type: "integer", nullable: false),
                    PersonalEmailsSent = table.Column<int>(type: "integer", nullable: false),
                    ClaimedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Offer = table.Column<byte>(type: "smallint", nullable: false),
                    PaidUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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

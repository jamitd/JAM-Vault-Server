using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.SqliteMigrations.Migrations
{
    /// <inheritdoc />
    public partial class AddPartnerBusiness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartnerBusiness",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExternalId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Revision = table.Column<long>(type: "INTEGER", nullable: false),
                    RequestHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Status = table.Column<byte>(type: "INTEGER", nullable: false),
                    Seats = table.Column<int>(type: "INTEGER", nullable: false),
                    StudentSeats = table.Column<int>(type: "INTEGER", nullable: false),
                    FamilyOffer = table.Column<byte>(type: "INTEGER", nullable: false),
                    EmailDomains = table.Column<string>(type: "TEXT", nullable: false),
                    FirstOwnerStaffId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    FirstOwnerEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    PendingClose = table.Column<bool>(type: "INTEGER", nullable: false),
                    PendingDomains = table.Column<string>(type: "TEXT", nullable: true),
                    PendingRequestedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PendingExpirationDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PendingNotified = table.Column<bool>(type: "INTEGER", nullable: false),
                    ClosedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NotifiedState = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerBusiness", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PartnerEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BusinessExternalId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    MemberExternalId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                    NextAttemptDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerEvent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PartnerSharedVault",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CollectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    CanEdit = table.Column<bool>(type: "INTEGER", nullable: false),
                    StudentsAllowed = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerSharedVault", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerSharedVault_Collection_CollectionId",
                        column: x => x.CollectionId,
                        principalTable: "Collection",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PartnerDomainConfirmation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PartnerBusinessId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DomainName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    ConfirmedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerDomainConfirmation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerDomainConfirmation_PartnerBusiness_PartnerBusinessId",
                        column: x => x.PartnerBusinessId,
                        principalTable: "PartnerBusiness",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PartnerMember",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PartnerBusinessId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExternalId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Revision = table.Column<long>(type: "INTEGER", nullable: false),
                    RequestHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Type = table.Column<byte>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    WorkVault = table.Column<bool>(type: "INTEGER", nullable: false),
                    Role = table.Column<byte>(type: "INTEGER", nullable: false),
                    RoleApproved = table.Column<bool>(type: "INTEGER", nullable: false),
                    Status = table.Column<byte>(type: "INTEGER", nullable: false),
                    LeavesAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SharedVaults = table.Column<string>(type: "TEXT", nullable: false),
                    OrganizationUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    NewEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    NewEmailRequestedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NewEmailConfirmedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LockedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RemovalDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PendingChange = table.Column<byte>(type: "INTEGER", nullable: true),
                    PendingReason = table.Column<byte>(type: "INTEGER", nullable: true),
                    PendingRole = table.Column<byte>(type: "INTEGER", nullable: true),
                    PendingEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    PendingLeavesAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PendingRequestedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PendingExpirationDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PendingNotified = table.Column<bool>(type: "INTEGER", nullable: false),
                    NotifiedState = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerMember", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerMember_PartnerBusiness_PartnerBusinessId",
                        column: x => x.PartnerBusinessId,
                        principalTable: "PartnerBusiness",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBusiness_ExternalId",
                table: "PartnerBusiness",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBusiness_OrganizationId",
                table: "PartnerBusiness",
                column: "OrganizationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerDomainConfirmation_PartnerBusinessId",
                table: "PartnerDomainConfirmation",
                column: "PartnerBusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerEvent_NextAttemptDate",
                table: "PartnerEvent",
                column: "NextAttemptDate");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerMember_PartnerBusinessId_ExternalId",
                table: "PartnerMember",
                columns: new[] { "PartnerBusinessId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerSharedVault_CollectionId",
                table: "PartnerSharedVault",
                column: "CollectionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartnerDomainConfirmation");

            migrationBuilder.DropTable(
                name: "PartnerEvent");

            migrationBuilder.DropTable(
                name: "PartnerMember");

            migrationBuilder.DropTable(
                name: "PartnerSharedVault");

            migrationBuilder.DropTable(
                name: "PartnerBusiness");
        }
    }
}

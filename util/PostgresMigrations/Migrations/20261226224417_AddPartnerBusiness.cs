using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.PostgresMigrations.Migrations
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
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Status = table.Column<byte>(type: "smallint", nullable: false),
                    Seats = table.Column<int>(type: "integer", nullable: false),
                    StudentSeats = table.Column<int>(type: "integer", nullable: false),
                    FamilyOffer = table.Column<byte>(type: "smallint", nullable: false),
                    EmailDomains = table.Column<string>(type: "text", nullable: false),
                    FirstOwnerStaffId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    FirstOwnerEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    PendingClose = table.Column<bool>(type: "boolean", nullable: false),
                    PendingDomains = table.Column<string>(type: "text", nullable: true),
                    PendingRequestedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingExpirationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingNotified = table.Column<bool>(type: "boolean", nullable: false),
                    ClosedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NotifiedState = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerBusiness", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PartnerEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MemberExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerEvent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PartnerSharedVault",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CanEdit = table.Column<bool>(type: "boolean", nullable: false),
                    StudentsAllowed = table.Column<bool>(type: "boolean", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PartnerBusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    DomainName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ConfirmedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PartnerBusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<byte>(type: "smallint", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    WorkVault = table.Column<bool>(type: "boolean", nullable: false),
                    Role = table.Column<byte>(type: "smallint", nullable: false),
                    RoleApproved = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<byte>(type: "smallint", nullable: false),
                    LeavesAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SharedVaults = table.Column<string>(type: "text", nullable: false),
                    OrganizationUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    NewEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NewEmailRequestedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NewEmailConfirmedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LockedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RemovalDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingChange = table.Column<byte>(type: "smallint", nullable: true),
                    PendingReason = table.Column<byte>(type: "smallint", nullable: true),
                    PendingRole = table.Column<byte>(type: "smallint", nullable: true),
                    PendingEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    PendingLeavesAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingRequestedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingExpirationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingNotified = table.Column<bool>(type: "boolean", nullable: false),
                    NotifiedState = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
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

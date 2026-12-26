using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.MySqlMigrations.Migrations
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
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExternalId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OrganizationId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    RequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    Seats = table.Column<int>(type: "int", nullable: false),
                    StudentSeats = table.Column<int>(type: "int", nullable: false),
                    FamilyOffer = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    EmailDomains = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FirstOwnerStaffId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FirstOwnerEmail = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PendingClose = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    PendingDomains = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PendingRequestedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingExpirationDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingNotified = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ClosedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    NotifiedState = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreationDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerBusiness", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PartnerEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BusinessExternalId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MemberExternalId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerEvent", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PartnerSharedVault",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CollectionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CanEdit = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    StudentsAllowed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "datetime(6)", nullable: false)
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PartnerDomainConfirmation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PartnerBusinessId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DomainName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ConfirmedBy = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreationDate = table.Column<DateTime>(type: "datetime(6)", nullable: false)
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PartnerMember",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PartnerBusinessId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExternalId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    RequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Type = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Email = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    WorkVault = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Role = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    RoleApproved = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Status = table.Column<byte>(type: "tinyint unsigned", nullable: false),
                    LeavesAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    SharedVaults = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OrganizationUserId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    NewEmail = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NewEmailRequestedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    NewEmailConfirmedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    LockedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    RemovalDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingChange = table.Column<byte>(type: "tinyint unsigned", nullable: true),
                    PendingReason = table.Column<byte>(type: "tinyint unsigned", nullable: true),
                    PendingRole = table.Column<byte>(type: "tinyint unsigned", nullable: true),
                    PendingEmail = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PendingLeavesAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingRequestedDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingExpirationDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PendingNotified = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    NotifiedState = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreationDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "datetime(6)", nullable: false)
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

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

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bit.PostgresMigrations.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminCustomerManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountInvitation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ValidUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PercentOff = table.Column<byte>(type: "smallint", nullable: true),
                    DiscountDuration = table.Column<byte>(type: "smallint", nullable: false),
                    DiscountReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SentDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountInvitation", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AccountPlanDiscount",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountPlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PercentOff = table.Column<byte>(type: "smallint", nullable: false),
                    Duration = table.Column<byte>(type: "smallint", nullable: false),
                    Source = table.Column<byte>(type: "smallint", nullable: false),
                    Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountPlanDiscount", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountPlanDiscount_AccountPlan_AccountPlanId",
                        column: x => x.AccountPlanId,
                        principalTable: "AccountPlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminActivity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AdminEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Type = table.Column<byte>(type: "smallint", nullable: false),
                    TargetType = table.Column<byte>(type: "smallint", nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                    Detail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminActivity", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdminTwoStep",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ProtectedSecret = table.Column<string>(type: "text", nullable: false),
                    RecoveryCodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LastUsedStep = table.Column<long>(type: "bigint", nullable: false),
                    FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                    LockedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminTwoStep", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountInvitation_Email",
                table: "AccountInvitation",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountPlanDiscount_AccountPlanId",
                table: "AccountPlanDiscount",
                column: "AccountPlanId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminActivity_CreationDate",
                table: "AdminActivity",
                column: "CreationDate");

            migrationBuilder.CreateIndex(
                name: "IX_AdminActivity_TargetId",
                table: "AdminActivity",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminTwoStep_Email",
                table: "AdminTwoStep",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountInvitation");

            migrationBuilder.DropTable(
                name: "AccountPlanDiscount");

            migrationBuilder.DropTable(
                name: "AdminActivity");

            migrationBuilder.DropTable(
                name: "AdminTwoStep");
        }
    }
}

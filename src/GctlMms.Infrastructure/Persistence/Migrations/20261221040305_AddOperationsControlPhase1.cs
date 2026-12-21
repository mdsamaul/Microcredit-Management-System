using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationsControlPhase1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BranchDayEndCloses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CloseVersion = table.Column<int>(type: "int", nullable: false),
                    CashOpeningBalance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashCollectionsTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashSavingsDepositsTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashDisbursementsTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashWithdrawalsTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashClosingBalance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalPostedVouchers = table.Column<int>(type: "int", nullable: false),
                    TotalDraftVouchers = table.Column<int>(type: "int", nullable: false),
                    TotalPendingHandovers = table.Column<int>(type: "int", nullable: false),
                    TotalUnverifiedCollections = table.Column<int>(type: "int", nullable: false),
                    ChecklistJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RequestedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequestRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovalRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReopenedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReopenedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReopenReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchDayEndCloses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchDayEndCloses_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashHandovers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HandoverNo = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    HandoverDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OfficerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfficerUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OfficerDisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CashCollectionsTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashSavingsDepositsTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExpectedCashAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PhysicalCashAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    VarianceAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    DiscrepancyStatus = table.Column<int>(type: "int", nullable: false),
                    SubmittedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SubmissionRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CashierUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CashierReceivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CashierRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ManagerUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ManagerApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ManagerRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RejectedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RejectedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DiscrepancyResolutionNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AdjustmentVoucherId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashHandovers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashHandovers_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BranchDayEndHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchDayEndCloseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CloseVersion = table.Column<int>(type: "int", nullable: false),
                    ResultingStatus = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ActorUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ReasonOrRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ActionAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchDayEndHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchDayEndHistories_BranchDayEndCloses_BranchDayEndCloseId",
                        column: x => x.BranchDayEndCloseId,
                        principalTable: "BranchDayEndCloses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashHandoverHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashHandoverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ActorUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ActionAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashHandoverHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashHandoverHistories_CashHandovers_CashHandoverId",
                        column: x => x.CashHandoverId,
                        principalTable: "CashHandovers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BranchDayEndCloses_BranchId",
                table: "BranchDayEndCloses",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BranchDayEndCloses_TenantId_BranchId_BusinessDate",
                table: "BranchDayEndCloses",
                columns: new[] { "TenantId", "BranchId", "BusinessDate" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BranchDayEndCloses_TenantId_BranchId_Status",
                table: "BranchDayEndCloses",
                columns: new[] { "TenantId", "BranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BranchDayEndHistories_BranchDayEndCloseId",
                table: "BranchDayEndHistories",
                column: "BranchDayEndCloseId");

            migrationBuilder.CreateIndex(
                name: "IX_BranchDayEndHistories_TenantId_BranchDayEndCloseId_ActionAtUtc",
                table: "BranchDayEndHistories",
                columns: new[] { "TenantId", "BranchDayEndCloseId", "ActionAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashHandoverHistories_CashHandoverId",
                table: "CashHandoverHistories",
                column: "CashHandoverId");

            migrationBuilder.CreateIndex(
                name: "IX_CashHandoverHistories_TenantId_CashHandoverId_ActionAtUtc",
                table: "CashHandoverHistories",
                columns: new[] { "TenantId", "CashHandoverId", "ActionAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashHandovers_BranchId",
                table: "CashHandovers",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CashHandovers_TenantId_BranchId_HandoverDate_OfficerUserName",
                table: "CashHandovers",
                columns: new[] { "TenantId", "BranchId", "HandoverDate", "OfficerUserName" },
                unique: true,
                filter: "[Stage] <> 4 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CashHandovers_TenantId_BranchId_HandoverDate_Stage",
                table: "CashHandovers",
                columns: new[] { "TenantId", "BranchId", "HandoverDate", "Stage" });

            migrationBuilder.CreateIndex(
                name: "IX_CashHandovers_TenantId_HandoverNo",
                table: "CashHandovers",
                columns: new[] { "TenantId", "HandoverNo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BranchDayEndHistories");

            migrationBuilder.DropTable(
                name: "CashHandoverHistories");

            migrationBuilder.DropTable(
                name: "BranchDayEndCloses");

            migrationBuilder.DropTable(
                name: "CashHandovers");
        }
    }
}

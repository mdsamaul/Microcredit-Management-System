using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationsPhase2Persistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DataIntegrityCheckLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TotalChecks = table.Column<int>(type: "int", nullable: false),
                    PassedChecks = table.Column<int>(type: "int", nullable: false),
                    IssueCount = table.Column<int>(type: "int", nullable: false),
                    TrialBalanceBalanced = table.Column<bool>(type: "bit", nullable: false),
                    BalanceSheetBalanced = table.Column<bool>(type: "bit", nullable: false),
                    IssuesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ExecutedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExecutedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_DataIntegrityCheckLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LoanProvisionConfigs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassificationKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MinDpd = table.Column<int>(type: "int", nullable: false),
                    MaxDpd = table.Column<int>(type: "int", nullable: false),
                    ProvisionRatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    WriteOffEligibilityDpd = table.Column<int>(type: "int", nullable: false),
                    ProvisionExpenseGlAccountCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ProvisionReserveGlAccountCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_LoanProvisionConfigs", x => x.Id);
                    table.CheckConstraint("CK_LoanProvisionConfigs_DpdRange", "[MinDpd] >= 0 AND [MaxDpd] >= [MinDpd]");
                    table.CheckConstraint("CK_LoanProvisionConfigs_Rate", "[ProvisionRatePercent] >= 0 AND [ProvisionRatePercent] <= 100");
                    table.CheckConstraint("CK_LoanProvisionConfigs_WriteOffDpd", "[WriteOffEligibilityDpd] >= 1");
                });

            migrationBuilder.CreateTable(
                name: "LoanProvisionRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RunDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalLoansEvaluated = table.Column<int>(type: "int", nullable: false),
                    TotalOutstandingPrincipal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalRequiredProvision = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalExistingReserve = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAdjustmentAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    VoucherId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VoucherNo = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    PostedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PostedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_LoanProvisionRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LoanProvisionRuns_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OfficerPerformanceSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfficerUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodKey = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReceiptCount = table.Column<int>(type: "int", nullable: false),
                    UniqueMemberCount = table.Column<int>(type: "int", nullable: false),
                    TotalCollected = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PrincipalCollected = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    InterestCollected = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PenaltyCollected = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TargetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AchievementPercent = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    CashVerifiedPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ApplicationsSubmitted = table.Column<int>(type: "int", nullable: false),
                    ApplicationsAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SnapshotAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_OfficerPerformanceSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OfficerPerformanceSnapshots_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OfficerPerformanceTargets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfficerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfficerUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodMonth = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    CollectionTargetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DisbursementTargetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewMemberTarget = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_OfficerPerformanceTargets", x => x.Id);
                    table.CheckConstraint("CK_OfficerTargets_NonNegative", "[CollectionTargetAmount] >= 0 AND [DisbursementTargetAmount] >= 0 AND [NewMemberTarget] >= 0");
                    table.ForeignKey(
                        name: "FK_OfficerPerformanceTargets_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SystemBackupLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BackupCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DatabaseName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    BackupType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Checksum = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExecutedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExecutedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_SystemBackupLogs", x => x.Id);
                    table.CheckConstraint("CK_SystemBackupLogs_Size", "[FileSizeBytes] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "LoanProvisionDetails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoanProvisionRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DaysPastDue = table.Column<int>(type: "int", nullable: false),
                    ClassificationKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ProvisionRatePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    OutstandingPrincipal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RequiredProvisionAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_LoanProvisionDetails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LoanProvisionDetails_LoanProvisionRuns_LoanProvisionRunId",
                        column: x => x.LoanProvisionRunId,
                        principalTable: "LoanProvisionRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoanProvisionDetails_Loans_LoanId",
                        column: x => x.LoanId,
                        principalTable: "Loans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoanProvisionDetails_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OfficerTargetHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfficerPerformanceTargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfficerUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodMonth = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    PreviousCollectionTarget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewCollectionTarget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PreviousDisbursementTarget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewDisbursementTarget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_OfficerTargetHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OfficerTargetHistories_OfficerPerformanceTargets_OfficerPerformanceTargetId",
                        column: x => x.OfficerPerformanceTargetId,
                        principalTable: "OfficerPerformanceTargets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SystemRestoreLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestoreCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SystemBackupLogId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceBackupPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TargetDatabaseName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ExpectedChecksum = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PreRestoreIntegrityPassed = table.Column<bool>(type: "bit", nullable: false),
                    PostRestoreIntegrityPassed = table.Column<bool>(type: "bit", nullable: false),
                    ExecutedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExecutedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_SystemRestoreLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SystemRestoreLogs_SystemBackupLogs_SystemBackupLogId",
                        column: x => x.SystemBackupLogId,
                        principalTable: "SystemBackupLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DataIntegrityCheckLogs_TenantId_CheckCode",
                table: "DataIntegrityCheckLogs",
                columns: new[] { "TenantId", "CheckCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataIntegrityCheckLogs_TenantId_ExecutedAtUtc",
                table: "DataIntegrityCheckLogs",
                columns: new[] { "TenantId", "ExecutedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionConfigs_TenantId_ClassificationKey",
                table: "LoanProvisionConfigs",
                columns: new[] { "TenantId", "ClassificationKey" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionDetails_LoanId",
                table: "LoanProvisionDetails",
                column: "LoanId");

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionDetails_LoanProvisionRunId",
                table: "LoanProvisionDetails",
                column: "LoanProvisionRunId");

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionDetails_MemberId",
                table: "LoanProvisionDetails",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionDetails_TenantId_LoanProvisionRunId_LoanId",
                table: "LoanProvisionDetails",
                columns: new[] { "TenantId", "LoanProvisionRunId", "LoanId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionRuns_BranchId",
                table: "LoanProvisionRuns",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionRuns_TenantId_BranchId_RunDate_Status",
                table: "LoanProvisionRuns",
                columns: new[] { "TenantId", "BranchId", "RunDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_LoanProvisionRuns_TenantId_RunCode",
                table: "LoanProvisionRuns",
                columns: new[] { "TenantId", "RunCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OfficerPerformanceSnapshots_BranchId",
                table: "OfficerPerformanceSnapshots",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_OfficerPerformanceSnapshots_TenantId_BranchId_OfficerUserName_PeriodKey",
                table: "OfficerPerformanceSnapshots",
                columns: new[] { "TenantId", "BranchId", "OfficerUserName", "PeriodKey" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_OfficerPerformanceTargets_BranchId",
                table: "OfficerPerformanceTargets",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_OfficerPerformanceTargets_TenantId_BranchId_OfficerUserName_PeriodMonth",
                table: "OfficerPerformanceTargets",
                columns: new[] { "TenantId", "BranchId", "OfficerUserName", "PeriodMonth" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_OfficerTargetHistories_OfficerPerformanceTargetId",
                table: "OfficerTargetHistories",
                column: "OfficerPerformanceTargetId");

            migrationBuilder.CreateIndex(
                name: "IX_OfficerTargetHistories_TenantId_OfficerPerformanceTargetId_ChangedAtUtc",
                table: "OfficerTargetHistories",
                columns: new[] { "TenantId", "OfficerPerformanceTargetId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SystemBackupLogs_TenantId_BackupCode",
                table: "SystemBackupLogs",
                columns: new[] { "TenantId", "BackupCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SystemBackupLogs_TenantId_ExecutedAtUtc",
                table: "SystemBackupLogs",
                columns: new[] { "TenantId", "ExecutedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SystemRestoreLogs_SystemBackupLogId",
                table: "SystemRestoreLogs",
                column: "SystemBackupLogId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemRestoreLogs_TenantId_ExecutedAtUtc",
                table: "SystemRestoreLogs",
                columns: new[] { "TenantId", "ExecutedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SystemRestoreLogs_TenantId_RestoreCode",
                table: "SystemRestoreLogs",
                columns: new[] { "TenantId", "RestoreCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DataIntegrityCheckLogs");

            migrationBuilder.DropTable(
                name: "LoanProvisionConfigs");

            migrationBuilder.DropTable(
                name: "LoanProvisionDetails");

            migrationBuilder.DropTable(
                name: "OfficerPerformanceSnapshots");

            migrationBuilder.DropTable(
                name: "OfficerTargetHistories");

            migrationBuilder.DropTable(
                name: "SystemRestoreLogs");

            migrationBuilder.DropTable(
                name: "LoanProvisionRuns");

            migrationBuilder.DropTable(
                name: "OfficerPerformanceTargets");

            migrationBuilder.DropTable(
                name: "SystemBackupLogs");
        }
    }
}

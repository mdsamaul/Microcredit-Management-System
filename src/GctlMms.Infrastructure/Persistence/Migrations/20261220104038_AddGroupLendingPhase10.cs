using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GctlMms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupLendingPhase10 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SamityMembers_SamityId_MemberId",
                table: "SamityMembers");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "SamityMembers",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "JoinedAtUtc",
                table: "SamityMembers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalReason",
                table: "SamityMembers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WithdrawnAtUtc",
                table: "SamityMembers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssistantLeaderMemberId",
                table: "Samities",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "Samities",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FieldOfficerName",
                table: "Samities",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateOnly>(
                name: "FormationDate",
                table: "Samities",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<int>(
                name: "MaxMembers",
                table: "Samities",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<string>(
                name: "MeetingLocation",
                table: "Samities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "MinMembers",
                table: "Samities",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "VerificationRemarks",
                table: "Samities",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VerificationStatus",
                table: "Samities",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAtUtc",
                table: "Samities",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByName",
                table: "Samities",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByUserId",
                table: "Samities",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GroupLoanApplicationId",
                table: "Loans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SamityId",
                table: "Loans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "InsurancePercent",
                table: "LoanProducts",
                type: "decimal(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AddColumn<decimal>(
                name: "GroupMaxAmount",
                table: "LoanProducts",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsGroupLoanEligible",
                table: "LoanProducts",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "MinGroupSize",
                table: "LoanProducts",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<decimal>(
                name: "MinSavingsPercent",
                table: "LoanProducts",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "RequireGroupGuarantee",
                table: "LoanProducts",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "GroupLoanApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SamityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoanProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(350)", maxLength: 350, nullable: false),
                    RequestedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AnnualInterestRate = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    InterestMethod = table.Column<int>(type: "int", nullable: false),
                    RepaymentMethod = table.Column<int>(type: "int", nullable: false),
                    Frequency = table.Column<int>(type: "int", nullable: false),
                    InstallmentCount = table.Column<int>(type: "int", nullable: false),
                    GracePeriodDays = table.Column<int>(type: "int", nullable: false),
                    HolidayRule = table.Column<int>(type: "int", nullable: false),
                    MonthEndRule = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    FirstInstallmentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DisbursementMethod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    DisbursedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ApplicationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    VerifiedByUserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VerifiedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    RecommendedByUserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RecommendedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ApprovedByUserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ApprovedDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_GroupLoanApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupLoanApplications_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupLoanApplications_LoanProducts_LoanProductId",
                        column: x => x.LoanProductId,
                        principalTable: "LoanProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupLoanApplications_Samities_SamityId",
                        column: x => x.SamityId,
                        principalTable: "Samities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroupLoanApprovalHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupLoanApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ActorName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_GroupLoanApprovalHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupLoanApprovalHistories_GroupLoanApplications_GroupLoanApplicationId",
                        column: x => x.GroupLoanApplicationId,
                        principalTable: "GroupLoanApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupLoanMemberAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupLoanApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ProcessingFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedMonthlyCapacity = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExistingOutstanding = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SavingsBalance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsEligible = table.Column<bool>(type: "bit", nullable: false),
                    EligibilityNotes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    GuarantorMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GuarantorNotes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_GroupLoanMemberAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupLoanMemberAllocations_GroupLoanApplications_GroupLoanApplicationId",
                        column: x => x.GroupLoanApplicationId,
                        principalTable: "GroupLoanApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GroupLoanMemberAllocations_Loans_LoanId",
                        column: x => x.LoanId,
                        principalTable: "Loans",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GroupLoanMemberAllocations_Members_GuarantorMemberId",
                        column: x => x.GuarantorMemberId,
                        principalTable: "Members",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GroupLoanMemberAllocations_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SamityMembers_SamityId_MemberId",
                table: "SamityMembers",
                columns: new[] { "SamityId", "MemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_SamityMembers_TenantId_MemberId_Active",
                table: "SamityMembers",
                columns: new[] { "TenantId", "MemberId" },
                unique: true,
                filter: "[IsActive] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Samities_AssistantLeaderMemberId",
                table: "Samities",
                column: "AssistantLeaderMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_Loans_GroupLoanApplicationId",
                table: "Loans",
                column: "GroupLoanApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_Loans_SamityId",
                table: "Loans",
                column: "SamityId");

            migrationBuilder.CreateIndex(
                name: "IX_Loans_TenantId_GroupLoanApplicationId",
                table: "Loans",
                columns: new[] { "TenantId", "GroupLoanApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanApplications_BranchId",
                table: "GroupLoanApplications",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanApplications_LoanProductId",
                table: "GroupLoanApplications",
                column: "LoanProductId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanApplications_SamityId",
                table: "GroupLoanApplications",
                column: "SamityId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanApplications_TenantId_ApplicationCode",
                table: "GroupLoanApplications",
                columns: new[] { "TenantId", "ApplicationCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanApplications_TenantId_BranchId_Status",
                table: "GroupLoanApplications",
                columns: new[] { "TenantId", "BranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanApprovalHistories_GroupLoanApplicationId",
                table: "GroupLoanApprovalHistories",
                column: "GroupLoanApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanMemberAllocations_GroupLoanApplicationId_MemberId",
                table: "GroupLoanMemberAllocations",
                columns: new[] { "GroupLoanApplicationId", "MemberId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanMemberAllocations_GuarantorMemberId",
                table: "GroupLoanMemberAllocations",
                column: "GuarantorMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanMemberAllocations_LoanId",
                table: "GroupLoanMemberAllocations",
                column: "LoanId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLoanMemberAllocations_MemberId",
                table: "GroupLoanMemberAllocations",
                column: "MemberId");

            migrationBuilder.AddForeignKey(
                name: "FK_Loans_GroupLoanApplications_GroupLoanApplicationId",
                table: "Loans",
                column: "GroupLoanApplicationId",
                principalTable: "GroupLoanApplications",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Loans_Samities_SamityId",
                table: "Loans",
                column: "SamityId",
                principalTable: "Samities",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Samities_Members_AssistantLeaderMemberId",
                table: "Samities",
                column: "AssistantLeaderMemberId",
                principalTable: "Members",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Loans_GroupLoanApplications_GroupLoanApplicationId",
                table: "Loans");

            migrationBuilder.DropForeignKey(
                name: "FK_Loans_Samities_SamityId",
                table: "Loans");

            migrationBuilder.DropForeignKey(
                name: "FK_Samities_Members_AssistantLeaderMemberId",
                table: "Samities");

            migrationBuilder.DropTable(
                name: "GroupLoanApprovalHistories");

            migrationBuilder.DropTable(
                name: "GroupLoanMemberAllocations");

            migrationBuilder.DropTable(
                name: "GroupLoanApplications");

            migrationBuilder.DropIndex(
                name: "IX_SamityMembers_SamityId_MemberId",
                table: "SamityMembers");

            migrationBuilder.DropIndex(
                name: "IX_SamityMembers_TenantId_MemberId_Active",
                table: "SamityMembers");

            migrationBuilder.DropIndex(
                name: "IX_Samities_AssistantLeaderMemberId",
                table: "Samities");

            migrationBuilder.DropIndex(
                name: "IX_Loans_GroupLoanApplicationId",
                table: "Loans");

            migrationBuilder.DropIndex(
                name: "IX_Loans_SamityId",
                table: "Loans");

            migrationBuilder.DropIndex(
                name: "IX_Loans_TenantId_GroupLoanApplicationId",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "SamityMembers");

            migrationBuilder.DropColumn(
                name: "JoinedAtUtc",
                table: "SamityMembers");

            migrationBuilder.DropColumn(
                name: "WithdrawalReason",
                table: "SamityMembers");

            migrationBuilder.DropColumn(
                name: "WithdrawnAtUtc",
                table: "SamityMembers");

            migrationBuilder.DropColumn(
                name: "AssistantLeaderMemberId",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "FieldOfficerName",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "FormationDate",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "MaxMembers",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "MeetingLocation",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "MinMembers",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "VerificationRemarks",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "VerifiedAtUtc",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "VerifiedByName",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "VerifiedByUserId",
                table: "Samities");

            migrationBuilder.DropColumn(
                name: "GroupLoanApplicationId",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "SamityId",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "GroupMaxAmount",
                table: "LoanProducts");

            migrationBuilder.DropColumn(
                name: "IsGroupLoanEligible",
                table: "LoanProducts");

            migrationBuilder.DropColumn(
                name: "MinGroupSize",
                table: "LoanProducts");

            migrationBuilder.DropColumn(
                name: "MinSavingsPercent",
                table: "LoanProducts");

            migrationBuilder.DropColumn(
                name: "RequireGroupGuarantee",
                table: "LoanProducts");

            migrationBuilder.AlterColumn<decimal>(
                name: "InsurancePercent",
                table: "LoanProducts",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(6,2)",
                oldPrecision: 6,
                oldScale: 2);

            migrationBuilder.CreateIndex(
                name: "IX_SamityMembers_SamityId_MemberId",
                table: "SamityMembers",
                columns: new[] { "SamityId", "MemberId" },
                unique: true);
        }
    }
}

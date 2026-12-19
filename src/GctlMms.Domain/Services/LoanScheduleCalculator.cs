using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Services;

public record ScheduleRowResult(
    int InstallmentNo,
    DateOnly DueDate,
    decimal OpeningBalance,
    decimal PrincipalDue,
    decimal InterestDue,
    decimal TotalDue,
    decimal ClosingBalance
);

public record ScheduleSummaryResult(
    decimal Principal,
    decimal TotalInterest,
    decimal TotalPayable,
    decimal FirstInstallment,
    decimal FinalInstallment,
    List<ScheduleRowResult> Rows
);

public static class LoanScheduleCalculator
{
    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static ScheduleSummaryResult Generate(
        decimal principal,
        decimal annualRatePercent,
        int installments,
        InterestMethod interestMethod,
        RepaymentMethod repaymentMethod,
        InstallmentFrequency frequency,
        DateOnly firstInstallmentDate,
        HolidayAdjustmentRule holidayRule = HolidayAdjustmentRule.NextBusinessDay,
        string monthEndRule = "clamp")
    {
        if (principal <= 0) throw new ArgumentException("Principal must be positive.");
        if (installments <= 0) throw new ArgumentException("Installments must be positive.");
        if (annualRatePercent < 0) throw new ArgumentException("Interest rate cannot be negative.");
        if (!Enum.IsDefined(interestMethod)) throw new ArgumentException("Invalid interest method.");
        if (!Enum.IsDefined(repaymentMethod)) throw new ArgumentException("Invalid repayment method.");
        if (!Enum.IsDefined(frequency)) throw new ArgumentException("Invalid installment frequency.");

        int periodsPerYear = frequency switch
        {
            InstallmentFrequency.Weekly => 52,
            InstallmentFrequency.Daily => 365,
            _ => 12
        };

        decimal periodicRate = (annualRatePercent / 100m) / periodsPerYear;
        decimal tenureYears = (decimal)installments / periodsPerYear;

        var rows = new List<ScheduleRowResult>(installments);
        decimal balance = R2(principal);

        if (interestMethod == InterestMethod.Flat)
        {
            decimal totalInterest = R2(principal * (annualRatePercent / 100m) * tenureYears);
            decimal basePrincipal = R2(principal / installments);
            decimal baseInterest = R2(totalInterest / installments);
            decimal remInterest = totalInterest;

            for (int i = 1; i <= installments; i++)
            {
                bool isLast = i == installments;
                decimal pDue = isLast ? balance : Math.Min(balance, basePrincipal);
                decimal iDue = isLast ? remInterest : baseInterest;
                remInterest = Math.Max(0m, R2(remInterest - iDue));
                decimal closing = R2(balance - pDue);
                var dueDate = AdjustHoliday(AdvanceDate(firstInstallmentDate, frequency, i - 1, monthEndRule), holidayRule);

                rows.Add(new ScheduleRowResult(i, dueDate, balance, pDue, iDue, R2(pDue + iDue), closing));
                balance = closing;
            }
        }
        else // Declining Balance
        {
            decimal emi = 0m;
            if (repaymentMethod == RepaymentMethod.Emi)
            {
                if (periodicRate == 0m)
                {
                    emi = R2(principal / installments);
                }
                else
                {
                    double r = (double)periodicRate;
                    double pow = Math.Pow(1.0 + r, installments);
                    emi = R2(principal * (decimal)((r * pow) / (pow - 1.0)));
                }
            }

            decimal equalPrin = R2(principal / installments);

            for (int i = 1; i <= installments; i++)
            {
                bool isLast = i == installments;
                decimal iDue = R2(balance * periodicRate);
                decimal pDue;

                if (repaymentMethod == RepaymentMethod.Emi)
                {
                    pDue = isLast ? balance : Math.Min(balance, Math.Max(0m, R2(emi - iDue)));
                }
                else // EqualPrincipal
                {
                    pDue = isLast ? balance : Math.Min(balance, equalPrin);
                }

                decimal closing = R2(balance - pDue);
                var dueDate = AdjustHoliday(AdvanceDate(firstInstallmentDate, frequency, i - 1, monthEndRule), holidayRule);
                rows.Add(new ScheduleRowResult(i, dueDate, balance, pDue, iDue, R2(pDue + iDue), closing));
                balance = closing;
            }
        }

        decimal sumInterest = R2(rows.Sum(x => x.InterestDue));
        decimal sumPayable = R2(rows.Sum(x => x.TotalDue));
        return new ScheduleSummaryResult(
            R2(principal),
            sumInterest,
            sumPayable,
            rows.First().TotalDue,
            rows.Last().TotalDue,
            rows
        );
    }

    private static DateOnly AdvanceDate(DateOnly start, InstallmentFrequency freq, int stepIndex, string monthEndRule = "clamp")
    {
        if (stepIndex == 0) return start;
        if (freq == InstallmentFrequency.Weekly) return start.AddDays(stepIndex * 7);
        if (freq == InstallmentFrequency.Daily) return start.AddDays(stepIndex);

        var target = start.AddMonths(stepIndex);
        if (string.Equals(monthEndRule, "clamp", StringComparison.OrdinalIgnoreCase)
            && start.Day == DateTime.DaysInMonth(start.Year, start.Month))
        {
            return new DateOnly(target.Year, target.Month, DateTime.DaysInMonth(target.Year, target.Month));
        }
        return target;
    }

    private static DateOnly AdjustHoliday(DateOnly date, HolidayAdjustmentRule rule)
    {
        if (rule == HolidayAdjustmentRule.None) return date;
        // Bangladesh weekend: Friday & Saturday
        while (date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
        {
            date = rule == HolidayAdjustmentRule.NextBusinessDay ? date.AddDays(1) : date.AddDays(-1);
        }
        return date;
    }
}

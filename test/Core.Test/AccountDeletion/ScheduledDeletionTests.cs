using Bit.Core.AccountDeletion.Entities;
using Bit.Core.Billing.AccountPlans.Entities;
using Xunit;

namespace Bit.Core.Test.AccountDeletion;

public class ScheduledDeletionTests
{
    private static readonly int[] _warningDays = [60, 30, 7];
    private static readonly DateTime _start = new(2028, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void RunningEveryHour_WarnsThreeTimes_ThenIsDueOnTheDate()
    {
        var (warnings, dueDate) = Run(_start.AddDays(60), _start, hours: 1);

        Assert.Equal([(60, _start), (30, _start.AddDays(30)), (7, _start.AddDays(53))], warnings);
        Assert.Equal(_start.AddDays(60), dueDate);
    }

    [Fact]
    public void AlreadyOverdueWhenItIsFirstSeen_StillGetsEveryWarning()
    {
        var (warnings, dueDate) = Run(_start.AddYears(-3), _start, hours: 1);

        Assert.Equal([60, 30, 7], warnings.Select(w => w.Days));
        Assert.Equal(_start.AddDays(60), dueDate);
    }

    [Fact]
    public void ServerWasOffWhenTheLastWarningWasDue_PutsTheDateBackByAWeek()
    {
        var record = new ScheduledDeletion();
        record.Start(_start.AddDays(60), _warningDays, _start);
        record.SetWarned(60, _start);
        var late = _start.AddDays(100);

        Assert.False(record.IsDue(late));
        Assert.Equal(7, record.GetWarningDue(_warningDays, late));
        record.SetWarned(7, late);

        Assert.Equal(late.AddDays(7), record.DeletionDate);
        Assert.Null(record.GetWarningDue(_warningDays, late.AddDays(7)));
        Assert.False(record.IsDue(late.AddDays(7).AddSeconds(-1)));
        Assert.True(record.IsDue(late.AddDays(7)));
    }

    [Fact]
    public void PlanDeletionDate_IsTheGracePeriodAndAYearAfterTheEnd()
    {
        var plan = new AccountPlan { ValidUntil = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc) };

        Assert.Equal(new DateTime(2028, 3, 15, 0, 0, 0, DateTimeKind.Utc), plan.GetDeletionDate());
        Assert.Equal(plan.ValidUntil, AccountPlan.GetLatestEndForDeletion(plan.GetDeletionDate()!.Value));
        Assert.Null(new AccountPlan().GetDeletionDate());
    }

    private static (List<(int Days, DateTime Date)>, DateTime) Run(DateTime earliestDate, DateTime now, int hours)
    {
        var warnings = new List<(int, DateTime)>();
        var record = new ScheduledDeletion();
        record.Start(earliestDate, _warningDays, now);
        while (!record.IsDue(now))
        {
            if (record.GetWarningDue(_warningDays, now) is { } days)
            {
                record.SetWarned(days, now);
                warnings.Add((days, now));
            }

            now = now.AddHours(hours);
        }

        return (warnings, now);
    }
}

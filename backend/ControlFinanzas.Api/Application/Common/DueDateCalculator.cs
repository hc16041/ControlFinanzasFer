namespace ControlFinanzas.Api.Application.Common;

public static class DueDateCalculator
{
    public static DateOnly NextOccurrence(int day, DateOnly today)
    {
        var clamped = Math.Min(day, DateTime.DaysInMonth(today.Year, today.Month));
        if (clamped >= today.Day)
        {
            return new DateOnly(today.Year, today.Month, clamped);
        }

        var nextMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var nextDay = Math.Min(day, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
        return new DateOnly(nextMonth.Year, nextMonth.Month, nextDay);
    }
}

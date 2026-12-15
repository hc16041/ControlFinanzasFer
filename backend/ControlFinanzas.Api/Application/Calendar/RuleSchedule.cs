using System.Globalization;
using System.Text.Json;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;

namespace ControlFinanzas.Api.Application.Calendar;

public sealed record RuleOccurrence(DateOnly Date, decimal Amount, string Detail);

public static class RuleSchedule
{
    private static readonly CultureInfo EsCulture = CultureInfo.GetCultureInfo("es-ES");

    private static readonly string[] WeekdayNames =
    [
        "lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo"
    ];

    public static int[] ParseCsv(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return [];
        }

        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse)
            .ToArray();
    }

    public static int IsoWeekday(DayOfWeek day) => day == DayOfWeek.Sunday ? 7 : (int)day;

    public static string WeekdayName(int isoWeekday) =>
        isoWeekday is >= 1 and <= 7 ? WeekdayNames[isoWeekday - 1] : string.Empty;

    public static string FormatMoney(decimal value) => $"{value.ToString("N2", EsCulture)} US$";

    private static readonly JsonSerializerOptions DayAmountsJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<RuleDayAmount> ParseDayAmounts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return (JsonSerializer.Deserialize<List<RuleDayAmount>>(json, DayAmountsJsonOptions) ?? [])
                .Where(item => item is not null)
                .OrderBy(item => item.Day)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string? SerializeDayAmounts(IEnumerable<RuleDayAmount>? amounts)
    {
        var normalized = amounts?
            .Select(item => new RuleDayAmount(
                item.Day,
                Money.Normalize(item.GrossAmount),
                Money.Normalize(item.Discount)))
            .OrderBy(item => item.Day)
            .ToList() ?? [];
        return normalized.Count == 0 ? null : JsonSerializer.Serialize(normalized, DayAmountsJsonOptions);
    }

    public static IReadOnlyList<RuleOccurrence> ForMonth(RecurringRule rule, int year, int month, string? categoryName = null)
    {
        var result = new List<RuleOccurrence>();
        var lastDay = DateTime.DaysInMonth(year, month);
        var name = categoryName ?? rule.Category?.Name ?? string.Empty;
        var days = ParseCsv(rule.DaysCsv);
        var weekdays = ParseCsv(rule.WeekdaysCsv);
        var dayAmounts = ParseDayAmounts(rule.DayAmountsJson);

        if (dayAmounts.Count > 0 && weekdays.Length == 0)
        {
            var byDay = new SortedDictionary<int, (decimal Gross, decimal Discount)>();
            foreach (var item in dayAmounts)
            {
                if (item.Day < 1 || item.Day > 31)
                {
                    continue;
                }

                var day = Math.Min(item.Day, lastDay);
                var current = byDay.TryGetValue(day, out var existing)
                    ? existing
                    : (Gross: 0m, Discount: 0m);
                byDay[day] = (current.Gross + item.GrossAmount, current.Discount + item.Discount);
            }

            foreach (var (day, totals) in byDay)
            {
                var gross = Money.Normalize(totals.Gross);
                var discount = Money.Normalize(totals.Discount);
                var amount = Money.Normalize(gross - discount);
                if (amount <= 0m)
                {
                    continue;
                }

                var detail = discount > 0m
                    ? $"{name} · gasto {FormatMoney(gross)} · descuento {FormatMoney(discount)}"
                    : $"{name} · gasto {FormatMoney(gross)}";
                result.Add(new RuleOccurrence(new DateOnly(year, month, day), amount, detail));
            }

            return result;
        }

        if (weekdays.Length > 0)
        {
            var matches = new List<DateOnly>();
            for (var day = 1; day <= lastDay; day++)
            {
                var date = new DateOnly(year, month, day);
                if (weekdays.Contains(IsoWeekday(date.DayOfWeek)))
                {
                    matches.Add(date);
                }
            }

            if (matches.Count == 0)
            {
                return result;
            }

            var amount = rule.Amount / matches.Count;
            foreach (var date in matches)
            {
                var detail = $"{name} · {WeekdayName(IsoWeekday(date.DayOfWeek))}";
                result.Add(new RuleOccurrence(date, amount, detail));
            }

            return result;
        }

        if (days.Length > 0)
        {
            var uniqueDays = days.Select(day => Math.Min(day, lastDay)).Distinct().OrderBy(day => day).ToList();
            if (uniqueDays.Count == 0)
            {
                return result;
            }

            var amount = rule.Amount / uniqueDays.Count;
            var detail = uniqueDays.Count > 1
                ? $"{name} · parte de {FormatMoney(rule.Amount)}"
                : name;
            foreach (var day in uniqueDays)
            {
                result.Add(new RuleOccurrence(new DateOnly(year, month, day), amount, detail));
            }
        }

        return result;
    }
}

using System.Globalization;

namespace ControlFinanzas.Api.Application.Common;

public static class Money
{
    public static decimal Normalize(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal RequirePositive(decimal? value)
    {
        if (value is null)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El monto es obligatorio.");
        }

        var rounded = Normalize(value.Value);
        if (rounded <= 0m)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El monto debe ser mayor que cero.");
        }

        return rounded;
    }
}

public static class MonthText
{
    public static DateOnly Parse(string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) ||
            !DateOnly.TryParseExact($"{text}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
        {
            throw AppException.BadRequest("INVALID_MONTH", "El mes debe tener formato yyyy-MM.");
        }

        return month;
    }

    public static string Format(DateOnly month) => $"{month.Year:D4}-{month.Month:D2}";

    public static DateOnly Current(IClock clock) => new(clock.Today.Year, clock.Today.Month, 1);
}

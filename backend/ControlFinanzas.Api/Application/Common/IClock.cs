namespace ControlFinanzas.Api.Application.Common;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly Today { get; }
}

public sealed class LocalClock : IClock
{
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;

    public LocalClock(IConfiguration configuration, TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _timeZone = ResolveTimeZone(configuration["Finance:TimeZone"]);
    }

    public DateTimeOffset UtcNow => _timeProvider.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(UtcNow, _timeZone).DateTime);

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        var zoneId = string.IsNullOrWhiteSpace(id) ? "America/El_Salvador" : id.Trim();
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}

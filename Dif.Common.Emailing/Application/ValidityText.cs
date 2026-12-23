namespace Dif.Common.Emailing.Application;


/// <summary>French wording of a token lifetime, derived from the configured value.</summary>
public static class ValidityText
{
    private const int _minutesPerDay = 24 * 60;

    public static string Format(TimeSpan lifetime)
    {
        var minutes = (int)Math.Round(lifetime.TotalMinutes, MidpointRounding.AwayFromZero);
        if (minutes >= _minutesPerDay && minutes % _minutesPerDay == 0)
        {
            var days = minutes / _minutesPerDay;
            return days == 1 ? "1 jour" : FormattableString.Invariant($"{days} jours");
        }

        return minutes == 1 ? "1 minute" : FormattableString.Invariant($"{minutes} minutes");
    }
}

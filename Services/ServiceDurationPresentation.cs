namespace MyKicksBuddy.Services;

/// <summary>Present the actual estimated hours without rounding shorter jobs to a full day.</summary>
public static class ServiceDurationPresentation
{
    public static string Format(int hours, int? fallbackDays = null)
    {
        if (hours <= 0)
            return fallbackDays.GetValueOrDefault() > 0 ? $"{fallbackDays} hari" : "Belum ditentukan";
        var days = hours / 24;
        var remainder = hours % 24;
        if (days == 0) return $"{remainder} jam";
        return remainder == 0 ? $"{days} hari" : $"{days} hari {remainder} jam";
    }
}

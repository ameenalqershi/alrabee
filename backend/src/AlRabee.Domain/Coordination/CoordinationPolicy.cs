namespace AlRabee.Domain.Coordination;

public static class CoordinationPolicy
{
    public static bool Text(string? text, int max) => !string.IsNullOrWhiteSpace(text) && text.Length <= max && !text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t') || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    public static bool Appointment(DateTimeOffset start, int minutes, string? zone, string? mode, string? instructions, DateTimeOffset now)
    {
        if (start <= now || start > now.AddDays(180) || minutes is < 15 or > 180 || zone is null || zone.Length > 100 || !zone.Contains('/') || mode is not ("InPerson" or "Remote") || !Text(instructions, 1000)) return false;
        return ValidOffset(start, zone);
    }
    public static bool ValidOffset(DateTimeOffset start, string? zone)
    {
        if (zone is null || zone.Length > 100 || !zone.Contains('/')) return false;
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(zone);
            return tz.GetUtcOffset(start) == start.Offset;
        }
        catch (TimeZoneNotFoundException) { return false; }
        catch (InvalidTimeZoneException) { return false; }
    }
    public static string? Next(string status, string command, bool staff, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now) => (status, command, staff) switch
    {
        ("Invited", "Confirm", false) when now < start => "Confirmed",
        ("Invited" or "Confirmed", "Decline", false) when now < start => "Declined",
        ("Invited" or "Confirmed", "Cancel", true) => "Cancelled",
        ("Confirmed", "Complete", true) when now >= end => "Completed",
        _ => null
    };
}

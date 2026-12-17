using System.Reflection;

namespace FasorHub.Services;

// "Today" always means the Jakarta time zone, UTC+7 all year, and tests can fix the moment in time
public static class Clock
{
    private static readonly TimeSpan Jakarta = TimeSpan.FromHours(7);
    private static DateTime? fixedUtc;

    public static DateTime Now() => (fixedUtc ?? DateTime.UtcNow) + Jakarta;

    public static DateOnly Today() => DateOnly.FromDateTime(Now());

    public static void FixAt(DateTime utc) => fixedUtc = utc;

    public static void Reset() => fixedUtc = null;
}

// All user facing text comes from Resources/messages_en.properties and never from code
public static class Messages
{
    private static readonly Dictionary<string, string> All = Load();

    public static string Get(string key) =>
        All.TryGetValue(key, out var text) ? text : throw new KeyNotFoundException("No message for key " + key);

    private static Dictionary<string, string> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("messages_en.properties")
            ?? throw new InvalidOperationException("The message catalog is missing");
        using var reader = new StreamReader(stream);
        var map = new Dictionary<string, string>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            int split = line.IndexOf('=');
            if (split > 0)
            {
                map[line[..split].Trim()] = line[(split + 1)..].Trim();
            }
        }
        return map;
    }
}

// Passwords are stored only as BCrypt hashes, compatible with the hashes the Java version wrote
public static class Passwords
{
    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, 10);

    public static bool Verify(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}

// A rule was broken; the key names the catalog message the user sees
public abstract class AppException(string messageKey) : Exception(Messages.Get(messageKey))
{
    public string MessageKey { get; } = messageKey;
}

// The input is incomplete or invalid
public class ValidationException(string messageKey) : AppException(messageKey);

// A requested session can no longer be booked
public class SlotUnavailableException(string messageKey) : AppException(messageKey);

// The booking changed status before the action was processed
public class BookingStatusChangedException(string messageKey) : AppException(messageKey);

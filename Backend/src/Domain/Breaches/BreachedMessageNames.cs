using System.Globalization;

namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>Names a message in the records of a breach by its other side and its time, and never by its title.</summary>
public static class BreachedMessageNames
{
    private const int NamedAddresses = 3;

    /// <param name="isReceived">Whether the breached inbox received the message. If not, it sent it.</param>
    /// <param name="addresses">The sender of a received message, or the recipients of a sent one.</param>
    /// <param name="sentAt">In the time zone of the event.</param>
    public static string Format(bool isReceived, IReadOnlyCollection<string> addresses, DateTimeOffset sentAt)
    {
        var arrow = isReceived ? "←" : "→";
        var named = string.Join(", ", addresses.Take(NamedAddresses));
        var more = addresses.Count > NamedAddresses ? $" +{addresses.Count - NamedAddresses}" : "";
        return $"{arrow} {named}{more} · {sentAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}";
    }
}

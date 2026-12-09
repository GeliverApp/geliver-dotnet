using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Geliver.Sdk;

public static class Webhooks
{
    public static bool Verify(string body, IDictionary<string, string> headers, bool enableVerification = true, string? secret = null)
        => !enableVerification || Verify(Encoding.UTF8.GetBytes(body), headers, secret);

    /// <summary>Authenticate the original request bytes before deserializing JSON.</summary>
    public static bool Verify(byte[] body, IDictionary<string, string> headers, string? secret)
    {
        if (string.IsNullOrEmpty(secret)) return false;
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in headers)
        {
            if (header.Key.Equals("X-Geliver-Timestamp", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("X-Geliver-Delivery-Id", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("X-Geliver-Signature", StringComparison.OrdinalIgnoreCase))
            {
                if (!values.TryAdd(header.Key, header.Value)) return false;
            }
        }

        if (!values.TryGetValue("X-Geliver-Timestamp", out var timestamp) ||
            !values.TryGetValue("X-Geliver-Delivery-Id", out var id) || string.IsNullOrEmpty(id) ||
            !values.TryGetValue("X-Geliver-Signature", out var signature) ||
            !long.TryParse(timestamp, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seconds))
            return false;

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (seconds < now - 300 || seconds > now + 300 ||
            signature.Length != 67 || !signature.StartsWith("v1=", StringComparison.Ordinal)) return false;

        byte[] received;
        try { received = Convert.FromHexString(signature.Substring(3)); }
        catch (FormatException) { return false; }

        using var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        mac.AppendData(Encoding.UTF8.GetBytes($"{timestamp}.{id}."));
        mac.AppendData(body);
        return CryptographicOperations.FixedTimeEquals(mac.GetHashAndReset(), received);
    }
}

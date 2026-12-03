using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ParksolOccupancy.Application.Configuration;

namespace ParksolOccupancy.Infrastructure.Parksol;

/// <summary>
/// Server certificate check for the Parksol HTTPS endpoint: normal validation first, then an exact
/// SHA-256 pin match for a self-signed Parksol certificate. There is no "accept anything" path.
/// </summary>
public static class ParksolCertificateValidator
{
    public static bool IsTrusted(
        X509Certificate? certificate,
        SslPolicyErrors errors,
        IReadOnlyCollection<string> pinnedSha256Fingerprints)
    {
        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        if (certificate is null || pinnedSha256Fingerprints.Count == 0)
        {
            return false;
        }

        var actual = Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));
        return pinnedSha256Fingerprints
            .Select(ParksolOptions.NormalizeFingerprint)
            .Any(pin => CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(pin),
                System.Text.Encoding.ASCII.GetBytes(actual)));
    }
}

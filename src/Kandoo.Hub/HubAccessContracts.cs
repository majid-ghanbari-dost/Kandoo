using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Kandoo.Core;

namespace Kandoo.Hub;

public enum HubDeviceRole
{
    Hub,
    Companion
}

public enum HubPairingStatus
{
    Active,
    Revoked
}

public static class HubOperatorLevel
{
    public const string Seller = "SELLER";
    public const string Operator = "OPERATOR";
    public const string Manager = "MANAGER";

    public static bool IsSupported(string? value) =>
        value is Seller or Operator or Manager;
}

public enum HubSessionStatus
{
    Active,
    Expired,
    Revoked
}

public sealed record HubDevice(
    Guid StoreId,
    Guid DeviceId,
    HubDeviceRole DeviceRole,
    HubPairingStatus PairingStatus,
    Guid? OwnerUserId,
    string Label,
    string Platform,
    string? DevicePublicKey,
    string? OperatorLevel = null,
    string? OperatorName = null,
    string? OperatorMobile = null);

public sealed record HubSession(
    string SessionId,
    Guid StoreId,
    Guid DeviceId,
    HubDeviceRole DeviceRole,
    Guid? OwnerUserId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    HubSessionStatus Status);

public sealed record HubSessionIssued(HubSession Session, string SessionToken);

public sealed record HubPairingGrant(
    string PairingId,
    Guid StoreId,
    Guid HubDeviceId,
    string HubEndpoint,
    string ProofHash,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    bool Consumed,
    string OperatorLevel = HubOperatorLevel.Operator,
    string? OperatorName = null,
    string? OperatorMobile = null);

public sealed record HubPairingConsumeResult(
    string Code,
    HubDevice? Device = null,
    HubSessionIssued? Session = null,
    string? DeviceCredential = null);

/// <summary>
/// M-049 (Task 2): outcome of resolving a printed display code to its pairing grant.
/// Code is one of RESOLVED | PAIRING_INVALID | PAIRING_EXPIRED | PAIRING_REPLAY_REJECTED.
/// The grant descriptor NEVER carries proof material — the full nonce is never returned
/// by any endpoint; the phone consumes with the display code as the proof instead.
/// </summary>
public sealed record HubPairingGrantResolution(
    string Code,
    HubPairingGrant? Grant = null);

public sealed record HubSessionResumeResult(string Code, HubSessionIssued? Session = null);

public sealed record HubDeviceLevelChangeResult(string Code, HubDevice? Device = null);

public sealed record HubDeviceAuditEvent(
    Guid DeviceId,
    string EventType,
    DateTimeOffset OccurredAt,
    string? Label,
    string? OperatorName,
    string? OperatorMobile,
    string? Platform);

public sealed record DeviceServerKeyVerificationResult(string Code, bool Verified);

public sealed record HubAuthenticationResult(
    string Code,
    HubSession? Session = null,
    HubDevice? Device = null)
{
    public bool IsAuthenticated => Code == "ACTIVE" && Session is not null && Device is not null;
}

public interface IHubAccessStore
{
    HubPairingGrant CreatePairingGrant(
        Guid storeId,
        Guid hubDeviceId,
        Guid ownerUserId,
        string hubEndpoint,
        string pairingId,
        string proofHash,
        DateTimeOffset issuedAt,
        DateTimeOffset expiresAt,
        string operatorLevel = HubOperatorLevel.Operator,
        string? displayCode = null,
        string? operatorName = null,
        string? operatorMobile = null);

    HubPairingGrantResolution ResolvePairingGrantByDisplayCode(string normalizedDisplayCode, DateTimeOffset now);

    HubPairingConsumeResult ConsumePairingGrant(
        string pairingId,
        string pairingProof,
        Guid deviceId,
        string label,
        string platform,
        string devicePublicKey,
        string deviceCredential,
        string sessionId,
        DateTimeOffset now,
        DateTimeOffset sessionExpiresAt);

    HubSessionIssued IssueOwnerSession(
        Guid storeId,
        Guid hubDeviceId,
        Guid ownerUserId,
        string sessionId,
        DateTimeOffset now,
        DateTimeOffset expiresAt);

    HubSessionResumeResult ResumeSession(
        Guid storeId,
        Guid deviceId,
        string deviceCredential,
        string sessionId,
        DateTimeOffset now,
        DateTimeOffset expiresAt);

    HubAuthenticationResult Authenticate(string sessionToken, DateTimeOffset now);
    IReadOnlyList<HubDevice> GetDevices(Guid storeId);
    IReadOnlyList<HubDeviceAuditEvent> GetDeviceHistory(Guid storeId, int limit = 50);
    HubDeviceLevelChangeResult ChangeDeviceLevel(
        Guid storeId, Guid deviceId, Guid ownerUserId, string operatorLevel, DateTimeOffset now);
    string? GenerateDeviceServerKey(Guid storeId, Guid deviceId, Guid ownerUserId, DateTimeOffset now);
    DeviceServerKeyVerificationResult VerifyDeviceServerKey(
        Guid storeId, Guid deviceId, string deviceServerKey, DateTimeOffset now);
    bool RevokeDevice(Guid storeId, Guid deviceId, Guid ownerUserId, DateTimeOffset now);
    int DisconnectDevice(Guid storeId, Guid deviceId, DateTimeOffset now);
}

public static class HubToken
{
    public static string NewToken(int entropyBytes = 32)
    {
        if (entropyBytes < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(entropyBytes), "At least 128 bits are required.");
        }

        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(entropyBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string Hash(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    public static bool FixedTimeEquals(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(left),
            Encoding.ASCII.GetBytes(right));
    }
}

/// <summary>
/// The short, human-typable rendering of a pairing nonce — the «printed code» the phone asks
/// for. PO 2026-12-28: digits only, no dash. Eight digits derived from the nonce; the Windows
/// app derives the same value (<c>IssuedPairingGrant.DisplayCode</c>). The short code is only
/// safe together with the grant expiry and <see cref="HubPairingAttemptLimit"/>.
/// </summary>
public static class PairingDisplayCode
{
    /// <summary>Real nonces (16 random bytes, base64url) are at least this long.</summary>
    public const int RealNonceLength = 22;

    public static string Format(string? nonce)
    {
        if (string.IsNullOrWhiteSpace(nonce))
        {
            throw new ArgumentException("A nonce is required to format the display code.", nameof(nonce));
        }

        if (nonce.Length < RealNonceLength)
        {
            return nonce.Length <= 12 ? nonce : $"{nonce[..6]}-{nonce[^4..]}";
        }

        var value = BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(nonce)));
        return (value % 100_000_000UL).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// ASCII alphanumerics only, upper-cased — the normalized form in which a typed code is
    /// compared. Mirrors the phone's normalization.
    /// </summary>
    public static string Normalize(string? code) =>
        new((code ?? string.Empty)
            .Where(char.IsAsciiLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray());

    /// <summary>SHA-256 (hex, lower-case) of the NORMALIZED code — the only form stored for lookup. Never the code itself.</summary>
    public static string Hash(string normalizedCode) => HubToken.Hash(normalizedCode);
}

namespace FinSight.Core.Models;

/// <summary>
/// A stored WebAuthn / FIDO2 passkey credential. A user may have multiple passkeys
/// (e.g. one per device). The <see cref="UserHandle"/> is the stable per-user
/// identifier returned by the authenticator during usernameless sign-in.
/// </summary>
public sealed class PasskeyCredential
{
    public int PasskeyId { get; set; }
    public int UserId { get; set; }
    public byte[] CredentialId { get; set; } = Array.Empty<byte>();
    public byte[] PublicKey { get; set; } = Array.Empty<byte>();
    public byte[] UserHandle { get; set; } = Array.Empty<byte>();
    public long SignCount { get; set; }
    public Guid? AaGuid { get; set; }
    public string? Transports { get; set; }
    public string? DisplayName { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }
}

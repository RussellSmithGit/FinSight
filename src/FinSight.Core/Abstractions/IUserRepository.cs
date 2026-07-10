using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface IUserRepository
{
    Task<AppUser?> ValidateCredentialsAsync(string userName, string password, CancellationToken ct = default);
    Task<AppUser?> GetByUserNameAsync(string userName, CancellationToken ct = default);
    Task<AppUser?> GetByIdAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken ct = default);
    Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct = default);

    /// <summary>Updates the user's display name (FullName). Returns true when a row was updated.</summary>
    Task<bool> UpdateProfileAsync(int userId, string fullName, CancellationToken ct = default);

    /// <summary>Creates a new user with credentials and an optional security level.
    /// Returns the new user id, or null when the user name is already taken.</summary>
    Task<int?> CreateAsync(string userName, string fullName, string email, string password, int? securityLevelId, DateTime? dateOfBirth, CancellationToken ct = default);

    /// <summary>Updates the user's date of birth (nullable). Returns true when a row was updated.</summary>
    Task<bool> UpdateDateOfBirthAsync(int userId, DateTime? dateOfBirth, CancellationToken ct = default);

    /// <summary>Deletes a user along with their credentials and security-level assignments.
    /// Transactions that were "for" the user are detached. Users that own accounts or
    /// categories are not deleted (returns <see cref="UserDeleteResult.OwnsData"/>).</summary>
    Task<UserDeleteResult> DeleteAsync(int userId, CancellationToken ct = default);

    // --- Passkey (WebAuthn / FIDO2) credentials ---

    /// <summary>Stores a newly registered passkey credential. Returns the new PasskeyId.</summary>
    Task<int> AddPasskeyAsync(PasskeyCredential credential, CancellationToken ct = default);

    /// <summary>Lists all passkeys registered for a user (most recent first).</summary>
    Task<IReadOnlyList<PasskeyCredential>> GetPasskeysByUserAsync(int userId, CancellationToken ct = default);

    /// <summary>Looks up a passkey by its raw credential id, or null when none matches.</summary>
    Task<PasskeyCredential?> GetPasskeyByCredentialIdAsync(byte[] credentialId, CancellationToken ct = default);

    /// <summary>Returns the stable per-user WebAuthn user handle, or null when the user has no passkeys yet.</summary>
    Task<byte[]?> GetPasskeyUserHandleAsync(int userId, CancellationToken ct = default);

    /// <summary>Updates the stored signature counter (and last-used timestamp) for a passkey.</summary>
    Task UpdatePasskeySignCountAsync(byte[] credentialId, long signCount, CancellationToken ct = default);

    /// <summary>Deletes a passkey owned by the given user. Returns true when a row was removed.</summary>
    Task<bool> DeletePasskeyAsync(int passkeyId, int userId, CancellationToken ct = default);
}

namespace FinSight.Core.Models;

public class AppUser
{
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; }

    /// <summary>Optional date of birth (used for age-based projections).</summary>
    public DateTime? DateOfBirth { get; set; }

    /// <summary>Security levels assigned to this user (a user may have multiple).</summary>
    public List<SecurityLevel> SecurityLevels { get; set; } = new();
}

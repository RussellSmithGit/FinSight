namespace FinSight.Core.Models;

/// <summary>Outcome of an attempt to delete a user via the User Admin page.</summary>
public enum UserDeleteResult
{
    /// <summary>The user (and their credentials/level assignments) was removed.</summary>
    Deleted,

    /// <summary>No user with the given id exists.</summary>
    NotFound,

    /// <summary>The user owns accounts or categories, so deletion was refused.</summary>
    OwnsData,

    /// <summary>An unexpected error prevented the deletion.</summary>
    Error
}

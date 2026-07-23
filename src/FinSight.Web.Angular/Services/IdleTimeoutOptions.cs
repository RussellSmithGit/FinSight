namespace FinSight.Web.Services;

/// <summary>
/// Idle timeout configuration. Default: log the user out after 30 minutes of
/// inactivity, warning them 5 minutes before.
/// </summary>
public sealed record IdleTimeoutOptions(int TimeoutMinutes, int WarningMinutes);

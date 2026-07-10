namespace FinSight.Core.Models;

public class SecurityLevel
{
    public int SecurityLevelId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>Higher rank = more privileged. Used for ordering / display.</summary>
    public int Rank { get; set; }
}

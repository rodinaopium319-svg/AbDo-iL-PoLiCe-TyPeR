namespace AbDoSmartTyper.Core.Models;

/// <summary>
/// Represents a text expansion shortcut with trigger, replacement text, and state.
/// </summary>
public sealed class ShortcutItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// The shortcut trigger sequence (e.g. "س", "brb", "omw", "email").
    /// Case-sensitive or normalized according to settings.
    /// </summary>
    public string Trigger { get; set; } = string.Empty;

    /// <summary>
    /// The full text to inject (e.g. "السلام عليكم ورحمة الله وبركاته").
    /// Supports multi-line, Unicode, Arabic, emojis, and symbols.
    /// </summary>
    public string Replacement { get; set; } = string.Empty;

    /// <summary>
    /// Optional human-readable description (e.g. "Arabic Greeting").
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Whether this shortcut is active and eligible for auto-expansion.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Category or tag for grouping (e.g. "Arabic", "Business", "Emails").
    /// </summary>
    public string Category { get; set; } = "General";

    /// <summary>
    /// Timestamp when this shortcut was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Total number of times this shortcut has been triggered.
    /// </summary>
    public long UsageCount { get; set; } = 0;

    /// <summary>
    /// Timestamp of last successful expansion.
    /// </summary>
    public DateTime? LastUsedAt { get; set; }

    public ShortcutItem Clone()
    {
        return new ShortcutItem
        {
            Id = this.Id,
            Trigger = this.Trigger,
            Replacement = this.Replacement,
            Description = this.Description,
            IsEnabled = this.IsEnabled,
            Category = this.Category,
            CreatedAt = this.CreatedAt,
            UsageCount = this.UsageCount,
            LastUsedAt = this.LastUsedAt
        };
    }
}

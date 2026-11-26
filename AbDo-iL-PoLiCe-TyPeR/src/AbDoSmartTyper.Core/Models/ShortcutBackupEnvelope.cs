namespace AbDoSmartTyper.Core.Models;

/// <summary>
/// Versioned container format for exporting and restoring shortcuts across installations.
/// Guarantees long-term compatibility, metadata tracking, and Unicode preservation.
/// </summary>
public sealed class ShortcutBackupEnvelope
{
    public string AppName { get; set; } = "AbDo iL PoLiCe TyPeR";
    public int FormatVersion { get; set; } = 1;
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;
    public int TotalShortcuts { get; set; }
    public string Description { get; set; } = "AbDo iL PoLiCe TyPeR Shortcut Backup Archive";
    public List<ShortcutItem> Shortcuts { get; set; } = [];
}

/// <summary>
/// Operational modes when importing or restoring a shortcut backup.
/// </summary>
public enum RestoreMode
{
    /// <summary>
    /// Adds new shortcuts from backup while keeping existing triggers unchanged.
    /// </summary>
    MergeSkipDuplicates = 0,

    /// <summary>
    /// Adds new shortcuts and updates existing shortcuts matching the same trigger.
    /// </summary>
    MergeOverwriteDuplicates = 1,

    /// <summary>
    /// Completely replaces current collection with the backup (after creating safety backup).
    /// </summary>
    FullRestore = 2
}

/// <summary>
/// Detailed validation report generated before performing any import or restore.
/// </summary>
public sealed class BackupValidationResult
{
    public bool IsValid { get; set; }
    public string? ErrorMessage { get; set; }
    public int FormatVersion { get; set; } = 1;
    public DateTime? ExportedAt { get; set; }
    public int ShortcutCount { get; set; }
    public List<ShortcutItem> ParsedShortcuts { get; set; } = [];
}

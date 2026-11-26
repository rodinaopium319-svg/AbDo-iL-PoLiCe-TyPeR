using AbDoSmartTyper.Core.Models;

namespace AbDoSmartTyper.Core.Storage;

public interface IShortcutRepository
{
    Task<List<ShortcutItem>> LoadShortcutsAsync();
    Task SaveShortcutsAsync(IEnumerable<ShortcutItem> shortcuts);

    /// <summary>
    /// Exports all saved shortcuts into a versioned JSON backup archive.
    /// Preserves Arabic, English, emojis, symbols, and multiline texts via UTF-8.
    /// </summary>
    Task ExportBackupAsync(string filePath, IEnumerable<ShortcutItem> shortcuts);

    /// <summary>
    /// Validates a backup file before importing, verifying format version and integrity.
    /// </summary>
    Task<BackupValidationResult> ValidateBackupFileAsync(string filePath);

    /// <summary>
    /// Restores shortcuts using either Merge (skip/overwrite duplicates) or Full Restore.
    /// Automatically generates a safety backup before applying any destructive modifications.
    /// </summary>
    Task<List<ShortcutItem>> RestoreShortcutsAsync(string filePath, RestoreMode mode, IEnumerable<ShortcutItem> currentShortcuts);

    /// <summary>
    /// Creates an automatic safety backup of current shortcuts before destructive operations.
    /// </summary>
    Task<string> CreateSafetyBackupAsync(IEnumerable<ShortcutItem> currentShortcuts);

    Task ExportToFileAsync(string filePath, IEnumerable<ShortcutItem> shortcuts);
    Task<List<ShortcutItem>> ImportFromFileAsync(string filePath);
}

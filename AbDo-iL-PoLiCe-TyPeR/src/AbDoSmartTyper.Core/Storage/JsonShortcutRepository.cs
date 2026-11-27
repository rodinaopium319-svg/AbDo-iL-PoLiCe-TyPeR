using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using AbDoSmartTyper.Core.Models;

namespace AbDoSmartTyper.Core.Storage;

/// <summary>
/// Persists shortcuts as human-readable UTF-8 JSON in %LOCALAPPDATA%\AbDo iL PoLiCe TyPeR\shortcuts.json.
/// Provides enterprise-grade atomic saves, versioned backup export/restore, pre-restore safety backups,
/// and automatic corruption recovery.
/// </summary>
public sealed class JsonShortcutRepository : IShortcutRepository
{
    private readonly string _filePath;
    private readonly string _backupPath;
    private readonly string _appDir;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public string DataDirectory => _appDir;
    public string FilePath => _filePath;

    public JsonShortcutRepository(string? customPath = null)
    {
        if (string.IsNullOrEmpty(customPath))
        {
            // Primary persistent storage in %LOCALAPPDATA%\AbDo iL PoLiCe TyPeR\
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _appDir = Path.Combine(localAppData, "AbDo iL PoLiCe TyPeR");
            Directory.CreateDirectory(_appDir);
            _filePath = Path.Combine(_appDir, "shortcuts.json");
            _backupPath = Path.Combine(_appDir, "shortcuts.backup.json");

            // Migrate from legacy %APPDATA%\AbDoSmartTyper\ if existing and new file does not exist
            MigrateLegacyDataIfNeeded();
        }
        else
        {
            _filePath = customPath;
            _appDir = Path.GetDirectoryName(customPath) ?? AppContext.BaseDirectory;
            _backupPath = customPath + ".backup";
        }
    }

    private void MigrateLegacyDataIfNeeded()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                string oldAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string oldPath = Path.Combine(oldAppData, "AbDoSmartTyper", "shortcuts.json");
                if (File.Exists(oldPath))
                {
                    File.Copy(oldPath, _filePath, overwrite: false);
                }
            }
        }
        catch
        {
            // Non-fatal migration attempt
        }
    }

    public async Task<List<ShortcutItem>> LoadShortcutsAsync()
    {
        // 1. If file does not exist at all, populate with initial default seed
        if (!File.Exists(_filePath))
        {
            var seed = GetDefaultShortcuts();
            await SaveShortcutsAsync(seed).ConfigureAwait(false);
            return seed;
        }

        // 2. Try loading primary file
        try
        {
            await using var stream = File.OpenRead(_filePath);
            var items = await JsonSerializer.DeserializeAsync<List<ShortcutItem>>(stream, JsonOptions).ConfigureAwait(false);
            if (items != null)
            {
                return DeduplicateShortcuts(items);
            }
        }
        catch
        {
            // Primary file could be corrupted; attempt recovery from backup
            if (File.Exists(_backupPath))
            {
                try
                {
                    await using var bStream = File.OpenRead(_backupPath);
                    var fallback = await JsonSerializer.DeserializeAsync<List<ShortcutItem>>(bStream, JsonOptions).ConfigureAwait(false);
                    if (fallback != null)
                    {
                        await SaveShortcutsAsync(fallback).ConfigureAwait(false);
                        return DeduplicateShortcuts(fallback);
                    }
                }
                catch
                {
                    // Backup also corrupted
                }
            }
        }

        // 3. If both primary and backup failed to parse, fallback to safe defaults
        var defaultList = GetDefaultShortcuts();
        await SaveShortcutsAsync(defaultList).ConfigureAwait(false);
        return defaultList;
    }

    public async Task SaveShortcutsAsync(IEnumerable<ShortcutItem> shortcuts)
    {
        var list = DeduplicateShortcuts(shortcuts);
        string tempPath = _filePath + ".tmp";

        // Write to temp file first
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, list, JsonOptions).ConfigureAwait(false);
        }

        // Atomic replace/move
        File.Move(tempPath, _filePath, overwrite: true);

        // Keep the backup in sync with the last successfully saved state, so a
        // corrupted primary file can always be recovered, even after the very first save
        try
        {
            File.Copy(_filePath, _backupPath, overwrite: true);
        }
        catch
        {
            // Non-fatal backup failure
        }
    }

    public async Task ExportBackupAsync(string filePath, IEnumerable<ShortcutItem> shortcuts)
    {
        var list = DeduplicateShortcuts(shortcuts);
        var envelope = new ShortcutBackupEnvelope
        {
            AppName = "AbDo iL PoLiCe TyPeR",
            FormatVersion = 1,
            ExportedAt = DateTime.UtcNow,
            TotalShortcuts = list.Count,
            Description = "AbDo iL PoLiCe TyPeR Shortcut Backup Archive",
            Shortcuts = list
        };

        string targetDir = Path.GetDirectoryName(filePath) ?? _appDir;
        if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        string tempPath = filePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, envelope, JsonOptions).ConfigureAwait(false);
        }

        File.Move(tempPath, filePath, overwrite: true);
    }

    public async Task<BackupValidationResult> ValidateBackupFileAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return new BackupValidationResult
            {
                IsValid = false,
                ErrorMessage = "Backup file not found."
            };
        }

        try
        {
            await using var stream = File.OpenRead(filePath);
            using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
            var root = doc.RootElement;

            // Scenario A: Versioned Envelope format (supports case-insensitive property lookup & camelCase / PascalCase)
            if (root.ValueKind == JsonValueKind.Object)
            {
                // Case-insensitive lookup helper for JsonElement
                bool TryGetIgnoreCase(JsonElement obj, string propertyName, out JsonElement val)
                {
                    foreach (var prop in obj.EnumerateObject())
                    {
                        if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                        {
                            val = prop.Value;
                            return true;
                        }
                    }
                    val = default;
                    return false;
                }

                if (TryGetIgnoreCase(root, "shortcuts", out var shortcutsElem))
                {
                    // Validate formatVersion (reject future unsupported versions > 1)
                    int version = 1;
                    if (TryGetIgnoreCase(root, "formatVersion", out var vProp) && vProp.TryGetInt32(out int v))
                    {
                        version = v;
                    }
                    else if (TryGetIgnoreCase(root, "FormatVersion", out var vPropPascal) && vPropPascal.TryGetInt32(out int vp))
                    {
                        version = vp;
                    }

                    if (version > 1)
                    {
                        return new BackupValidationResult
                        {
                            IsValid = false,
                            ErrorMessage = $"Unsupported backup format version ({version}). This version of AbDo iL PoLiCe TyPeR supports up to version 1."
                        };
                    }

                    DateTime? exportedAt = null;
                    if (TryGetIgnoreCase(root, "exportedAt", out var dProp) && dProp.TryGetDateTime(out var dt))
                    {
                        exportedAt = dt;
                    }
                    else if (TryGetIgnoreCase(root, "ExportedAt", out var dPropPascal) && dPropPascal.TryGetDateTime(out var dtp))
                    {
                        exportedAt = dtp;
                    }

                    var parsed = JsonSerializer.Deserialize<List<ShortcutItem>>(shortcutsElem.GetRawText(), JsonOptions);
                    var validItems = (parsed ?? []).Where(s => !string.IsNullOrWhiteSpace(s.Trigger)).ToList();

                    return new BackupValidationResult
                    {
                        IsValid = true,
                        FormatVersion = version,
                        ExportedAt = exportedAt,
                        ShortcutCount = validItems.Count,
                        ParsedShortcuts = DeduplicateShortcuts(validItems)
                    };
                }
            }

            // Scenario B: Legacy raw array format [...]
            if (root.ValueKind == JsonValueKind.Array)
            {
                var parsed = JsonSerializer.Deserialize<List<ShortcutItem>>(root.GetRawText(), JsonOptions);
                var validItems = (parsed ?? []).Where(s => !string.IsNullOrWhiteSpace(s.Trigger)).ToList();

                return new BackupValidationResult
                {
                    IsValid = true,
                    FormatVersion = 0, // Legacy format
                    ExportedAt = null,
                    ShortcutCount = validItems.Count,
                    ParsedShortcuts = DeduplicateShortcuts(validItems)
                };
            }

            return new BackupValidationResult
            {
                IsValid = false,
                ErrorMessage = "Invalid backup format: root must be a backup envelope or shortcuts array."
            };
        }
        catch (JsonException jex)
        {
            return new BackupValidationResult
            {
                IsValid = false,
                ErrorMessage = $"Malformed JSON: {jex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new BackupValidationResult
            {
                IsValid = false,
                ErrorMessage = $"Failed to read backup: {ex.Message}"
            };
        }
    }

    public async Task<string> CreateSafetyBackupAsync(IEnumerable<ShortcutItem> currentShortcuts)
    {
        string safetyDir = Path.Combine(_appDir, "SafetyBackups");
        Directory.CreateDirectory(safetyDir);

        string fileName = $"safety-backup-{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";
        string safetyPath = Path.Combine(safetyDir, fileName);

        await ExportBackupAsync(safetyPath, currentShortcuts).ConfigureAwait(false);

        // Also update standard safety backup pointer
        string mainSafety = Path.Combine(_appDir, "shortcuts.pre-restore-safety.json");
        try
        {
            File.Copy(safetyPath, mainSafety, overwrite: true);
        }
        catch
        {
            // Non-fatal
        }

        return safetyPath;
    }

    public async Task<List<ShortcutItem>> RestoreShortcutsAsync(
        string filePath,
        RestoreMode mode,
        IEnumerable<ShortcutItem> currentShortcuts)
    {
        // 1. Validate backup file integrity
        var valResult = await ValidateBackupFileAsync(filePath).ConfigureAwait(false);
        if (!valResult.IsValid)
        {
            throw new InvalidOperationException($"Cannot restore backup: {valResult.ErrorMessage}");
        }

        // 2. Automatically create safety backup of current state
        string safetyBackupPath = await CreateSafetyBackupAsync(currentShortcuts).ConfigureAwait(false);

        var currentList = currentShortcuts.ToList();
        List<ShortcutItem> restoredList;

        try
        {
            switch (mode)
            {
                case RestoreMode.FullRestore:
                    // Full replace
                    restoredList = DeduplicateShortcuts(valResult.ParsedShortcuts);
                    break;

                case RestoreMode.MergeSkipDuplicates:
                    // Keep existing, only add new triggers
                    var existingMap = currentList.ToDictionary(s => s.Trigger, s => s, StringComparer.Ordinal);
                    foreach (var item in valResult.ParsedShortcuts)
                    {
                        if (!existingMap.ContainsKey(item.Trigger))
                        {
                            existingMap[item.Trigger] = item;
                        }
                    }
                    restoredList = existingMap.Values.ToList();
                    break;

                case RestoreMode.MergeOverwriteDuplicates:
                    // Overwrite matching triggers with backup version
                    var overwriteMap = currentList.ToDictionary(s => s.Trigger, s => s, StringComparer.Ordinal);
                    foreach (var item in valResult.ParsedShortcuts)
                    {
                        overwriteMap[item.Trigger] = item;
                    }
                    restoredList = overwriteMap.Values.ToList();
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported restore mode.");
            }

            // Save to persistent storage atomically
            await SaveShortcutsAsync(restoredList).ConfigureAwait(false);
            return restoredList;
        }
        catch
        {
            // Rollback to safety backup on any save failure
            try
            {
                var safetyData = await ValidateBackupFileAsync(safetyBackupPath).ConfigureAwait(false);
                if (safetyData.IsValid)
                {
                    await SaveShortcutsAsync(safetyData.ParsedShortcuts).ConfigureAwait(false);
                }
            }
            catch
            {
                // Preserve original exception
            }

            throw;
        }
    }

    public Task ExportToFileAsync(string filePath, IEnumerable<ShortcutItem> shortcuts)
    {
        return ExportBackupAsync(filePath, shortcuts);
    }

    public async Task<List<ShortcutItem>> ImportFromFileAsync(string filePath)
    {
        var validation = await ValidateBackupFileAsync(filePath).ConfigureAwait(false);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(validation.ErrorMessage);
        }
        return validation.ParsedShortcuts;
    }

    public static List<ShortcutItem> DeduplicateShortcuts(IEnumerable<ShortcutItem> items)
    {
        var map = new Dictionary<string, ShortcutItem>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Trigger))
            {
                map[item.Trigger] = item;
            }
        }
        return map.Values.ToList();
    }

    public static List<ShortcutItem> GetDefaultShortcuts()
    {
        return
        [
            new()
            {
                Trigger = "س",
                Replacement = "السلام عليكم ورحمة الله وبركاته",
                Description = "التحية الإسلامية الكاملة",
                Category = "العربية",
                IsEnabled = true
            },
            new()
            {
                Trigger = "ص",
                Replacement = "صلى الله عليه وسلم",
                Description = "الصلاة على النبي",
                Category = "العربية",
                IsEnabled = true
            },
            new()
            {
                Trigger = "ج",
                Replacement = "جزاك الله خيراً وأحسن إليك",
                Description = "شكر ودعاء",
                Category = "العربية",
                IsEnabled = true
            },
            new()
            {
                Trigger = "ان",
                Replacement = "إن شاء الله",
                Description = "المشيئة",
                Category = "العربية",
                IsEnabled = true
            },
            new()
            {
                Trigger = "ب",
                Replacement = "بسم الله الرحمن الرحيم",
                Description = "البسملة",
                Category = "العربية",
                IsEnabled = true
            },
            new()
            {
                Trigger = "ty",
                Replacement = "Thank you very much!",
                Description = "Polite gratitude",
                Category = "English",
                IsEnabled = true
            },
            new()
            {
                Trigger = "brb",
                Replacement = "Be right back!",
                Description = "Quick away status",
                Category = "English",
                IsEnabled = true
            },
            new()
            {
                Trigger = "omw",
                Replacement = "On my way!",
                Description = "Transit status",
                Category = "English",
                IsEnabled = true
            },
            new()
            {
                Trigger = "em",
                Replacement = "contact@abdosmarttyper.com",
                Description = "Default email address",
                Category = "Business",
                IsEnabled = true
            },
            new()
            {
                Trigger = "sig",
                Replacement = "Best regards,\nAbDo iL PoLiCe TyPeR Team",
                Description = "Standard business email signature",
                Category = "Business",
                IsEnabled = true
            }
        ];
    }
}

using System.Text.Json;
using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Storage;
using Xunit;

namespace AbDoSmartTyper.Tests;

public class BackupAndRestoreTests : IDisposable
{
    private readonly string _testDir;
    private readonly string _repoFile;

    public BackupAndRestoreTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "AbDo_BackupTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
        _repoFile = Path.Combine(_testDir, "shortcuts.json");
    }

    [Fact]
    public async Task ExportAndImport_PreservesArabicEnglishEmojisAndMultilineTexts()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string exportFile = Path.Combine(_testDir, "test-backup-utf8.json");

        var testData = new List<ShortcutItem>
        {
            new()
            {
                Trigger = "ع",
                Replacement = "السلام عليكم ورحمة الله وبركاته\nسطر جديد باللغة العربية مع همزات وتشكيل: ﴿بِسْمِ اللَّهِ الرَّحْمَٰنِ الرَّحِيمِ﴾",
                Category = "Arabic",
                Description = "Multiline Arabic with diacritics",
                IsEnabled = true
            },
            new()
            {
                Trigger = "rocket",
                Replacement = "Super high speed engine 🚀✨🔥 with emojis and multiple lines:\nLine 2: 🎯 Unicode Surrogates\nLine 3: 🌟 Verified!",
                Category = "English",
                Description = "Emojis & Multiline",
                IsEnabled = true
            }
        };

        // 1. Export
        await repo.ExportBackupAsync(exportFile, testData);
        Assert.True(File.Exists(exportFile));

        // Verify JSON content has version envelope with camelCase or case-insensitive validation
        string jsonContent = await File.ReadAllTextAsync(exportFile);
        Assert.Contains("appName", jsonContent);
        Assert.Contains("formatVersion", jsonContent);

        // 2. Validate
        var valResult = await repo.ValidateBackupFileAsync(exportFile);
        Assert.True(valResult.IsValid);
        Assert.Equal(2, valResult.ShortcutCount);
        Assert.Equal(1, valResult.FormatVersion);
        Assert.NotNull(valResult.ExportedAt);

        // 3. Import & Round-Trip Verify
        var imported = await repo.ImportFromFileAsync(exportFile);
        Assert.Equal(2, imported.Count);

        var arabicItem = imported.First(s => s.Trigger == "ع");
        Assert.Contains("﴿بِسْمِ اللَّهِ الرَّحْمَٰنِ الرَّحِيمِ﴾", arabicItem.Replacement);
        Assert.Contains("\n", arabicItem.Replacement);

        var emojiItem = imported.First(s => s.Trigger == "rocket");
        Assert.Contains("🚀✨🔥", emojiItem.Replacement);
        Assert.Contains("🎯 Unicode Surrogates", emojiItem.Replacement);
    }

    [Fact]
    public async Task ValidateBackup_AcceptsPascalCaseEnvelope()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string pascalFile = Path.Combine(_testDir, "pascal-envelope.json");

        string pascalJson = @"{
            ""AppName"": ""AbDo iL PoLiCe TyPeR"",
            ""FormatVersion"": 1,
            ""ExportedAt"": ""2026-11-26T12:00:00Z"",
            ""Shortcuts"": [
                { ""trigger"": ""pas"", ""replacement"": ""PascalCase Test"", ""isEnabled"": true }
            ]
        }";
        await File.WriteAllTextAsync(pascalFile, pascalJson);

        var valResult = await repo.ValidateBackupFileAsync(pascalFile);
        Assert.True(valResult.IsValid);
        Assert.Equal(1, valResult.FormatVersion);
        Assert.Single(valResult.ParsedShortcuts);
        Assert.Equal("pas", valResult.ParsedShortcuts[0].Trigger);
    }

    [Fact]
    public async Task ValidateBackup_RejectsFutureUnsupportedVersions()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string futureFile = Path.Combine(_testDir, "future-version.json");

        string futureJson = @"{
            ""appName"": ""AbDo iL PoLiCe TyPeR"",
            ""formatVersion"": 99,
            ""shortcuts"": []
        }";
        await File.WriteAllTextAsync(futureFile, futureJson);

        var valResult = await repo.ValidateBackupFileAsync(futureFile);
        Assert.False(valResult.IsValid);
        Assert.Contains("Unsupported backup format version (99)", valResult.ErrorMessage);
    }

    [Fact]
    public async Task ValidateBackup_RejectsCorruptedJsonWithoutModifyingStorage()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string corruptFile = Path.Combine(_testDir, "corrupted.json");
        await File.WriteAllTextAsync(corruptFile, "{ \"appName\": \"Broken\", this is invalid json !!!");

        var valResult = await repo.ValidateBackupFileAsync(corruptFile);
        Assert.False(valResult.IsValid);
        Assert.NotNull(valResult.ErrorMessage);
        Assert.Contains("Malformed JSON", valResult.ErrorMessage);
    }

    [Fact]
    public async Task Restore_MergeSkipDuplicates_KeepsExistingAndAddsNew()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string backupFile = Path.Combine(_testDir, "backup-merge.json");

        var existing = new List<ShortcutItem>
        {
            new() { Trigger = "a", Replacement = "Existing Original A", IsEnabled = true },
            new() { Trigger = "b", Replacement = "Existing Original B", IsEnabled = true }
        };

        var fromBackup = new List<ShortcutItem>
        {
            new() { Trigger = "a", Replacement = "Backup Modified A", IsEnabled = true },
            new() { Trigger = "c", Replacement = "Brand New C", IsEnabled = true }
        };

        await repo.ExportBackupAsync(backupFile, fromBackup);

        // Execute MergeSkipDuplicates
        var result = await repo.RestoreShortcutsAsync(backupFile, RestoreMode.MergeSkipDuplicates, existing);

        Assert.Equal(3, result.Count);
        // 'a' must retain its original existing text
        Assert.Equal("Existing Original A", result.First(s => s.Trigger == "a").Replacement);
        Assert.Equal("Existing Original B", result.First(s => s.Trigger == "b").Replacement);
        Assert.Equal("Brand New C", result.First(s => s.Trigger == "c").Replacement);
    }

    [Fact]
    public async Task Restore_MergeOverwriteDuplicates_UpdatesExistingAndAddsNew()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string backupFile = Path.Combine(_testDir, "backup-overwrite.json");

        var existing = new List<ShortcutItem>
        {
            new() { Trigger = "a", Replacement = "Existing Original A", IsEnabled = true },
            new() { Trigger = "b", Replacement = "Existing Original B", IsEnabled = true }
        };

        var fromBackup = new List<ShortcutItem>
        {
            new() { Trigger = "a", Replacement = "Backup Modified A", IsEnabled = true },
            new() { Trigger = "c", Replacement = "Brand New C", IsEnabled = true }
        };

        await repo.ExportBackupAsync(backupFile, fromBackup);

        // Execute MergeOverwriteDuplicates
        var result = await repo.RestoreShortcutsAsync(backupFile, RestoreMode.MergeOverwriteDuplicates, existing);

        Assert.Equal(3, result.Count);
        // 'a' must be updated from backup
        Assert.Equal("Backup Modified A", result.First(s => s.Trigger == "a").Replacement);
        Assert.Equal("Existing Original B", result.First(s => s.Trigger == "b").Replacement);
        Assert.Equal("Brand New C", result.First(s => s.Trigger == "c").Replacement);
    }

    [Fact]
    public async Task Restore_FullRestore_ReplacesAllAndCreatesSafetyBackup()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string backupFile = Path.Combine(_testDir, "backup-full.json");

        var existing = new List<ShortcutItem>
        {
            new() { Trigger = "old1", Replacement = "Will Be Replaced 1", IsEnabled = true },
            new() { Trigger = "old2", Replacement = "Will Be Replaced 2", IsEnabled = true }
        };

        var fromBackup = new List<ShortcutItem>
        {
            new() { Trigger = "fresh1", Replacement = "Fresh Clean 1", IsEnabled = true }
        };

        await repo.ExportBackupAsync(backupFile, fromBackup);

        // Execute FullRestore
        var result = await repo.RestoreShortcutsAsync(backupFile, RestoreMode.FullRestore, existing);

        Assert.Single(result);
        Assert.Equal("fresh1", result[0].Trigger);

        // Verify safety backup was generated
        string safetyDir = Path.Combine(_testDir, "SafetyBackups");
        Assert.True(Directory.Exists(safetyDir));
        Assert.NotEmpty(Directory.GetFiles(safetyDir, "*.json"));
    }

    [Fact]
    public async Task ValidateBackup_SupportsLegacyRawArrayFormat()
    {
        var repo = new JsonShortcutRepository(_repoFile);
        string legacyFile = Path.Combine(_testDir, "legacy-array.json");

        // Plain raw JSON array format without envelope
        string rawArrayJson = @"[
            { ""trigger"": ""leg"", ""replacement"": ""Legacy Shortcut Text"", ""isEnabled"": true }
        ]";
        await File.WriteAllTextAsync(legacyFile, rawArrayJson);

        var valResult = await repo.ValidateBackupFileAsync(legacyFile);
        Assert.True(valResult.IsValid);
        Assert.Equal(0, valResult.FormatVersion); // FormatVersion 0 for legacy array
        Assert.Single(valResult.ParsedShortcuts);
        Assert.Equal("leg", valResult.ParsedShortcuts[0].Trigger);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
            {
                Directory.Delete(_testDir, recursive: true);
            }
        }
        catch
        {
            // Best effort cleanup
        }
    }
}

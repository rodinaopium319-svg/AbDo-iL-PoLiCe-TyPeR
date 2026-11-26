using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Storage;
using Xunit;

namespace AbDoSmartTyper.Tests;

public class StorageAndSettingsTests : IDisposable
{
    private readonly string _testDir;
    private readonly string _shortcutsFile;
    private readonly string _settingsFile;

    public StorageAndSettingsTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "AbDoSmartTyper_Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
        _shortcutsFile = Path.Combine(_testDir, "test_shortcuts.json");
        _settingsFile = Path.Combine(_testDir, "test_settings.json");
    }

    [Fact]
    public async Task JsonShortcutRepository_SavesAndLoadsPersistently()
    {
        var repo = new JsonShortcutRepository(_shortcutsFile);

        var list = new List<ShortcutItem>
        {
            new() { Trigger = "س", Replacement = "السلام عليكم", Category = "Arabic", IsEnabled = true },
            new() { Trigger = "ty", Replacement = "Thank you", Category = "English", IsEnabled = true }
        };

        await repo.SaveShortcutsAsync(list);

        var loaded = await repo.LoadShortcutsAsync();
        Assert.Equal(2, loaded.Count);
        Assert.Contains(loaded, s => s.Trigger == "س");
        Assert.Contains(loaded, s => s.Trigger == "ty");
    }

    [Fact]
    public async Task JsonShortcutRepository_PreservesValidEmptyUserList()
    {
        var repo = new JsonShortcutRepository(_shortcutsFile);

        // User explicitly saves an empty list of shortcuts
        await repo.SaveShortcutsAsync([]);

        // Loading should preserve the empty list, never overwriting with defaults
        var loaded = await repo.LoadShortcutsAsync();
        Assert.Empty(loaded);
    }

    [Fact]
    public async Task JsonShortcutRepository_RecoversFromCorruptionViaBackup()
    {
        var repo = new JsonShortcutRepository(_shortcutsFile);
        var initial = new List<ShortcutItem>
        {
            new() { Trigger = "valid", Replacement = "Original Text", IsEnabled = true }
        };

        await repo.SaveShortcutsAsync(initial);

        // Intentionally corrupt primary file
        await File.WriteAllTextAsync(_shortcutsFile, "{ broken corrupted json content !!!");

        // Load should fallback to backup created during SaveShortcutsAsync
        var recovered = await repo.LoadShortcutsAsync();
        Assert.NotEmpty(recovered);
        Assert.Contains(recovered, s => s.Trigger == "valid");
    }

    [Fact]
    public async Task SettingsRepository_PersistsSpeedAndFlags()
    {
        var repo = new SettingsRepository(_settingsFile);
        var settings = new AppSettings
        {
            TypingSpeedMs = 0,
            ActivationKey = TriggerActivationKey.Enter,
            StartWithWindows = true,
            CloseToTray = true
        };

        await repo.SaveSettingsAsync(settings);

        var loaded = await repo.LoadSettingsAsync();
        Assert.Equal(0, loaded.TypingSpeedMs);
        Assert.Equal(TriggerActivationKey.Enter, loaded.ActivationKey);
        Assert.True(loaded.StartWithWindows);
        Assert.True(loaded.CloseToTray);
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

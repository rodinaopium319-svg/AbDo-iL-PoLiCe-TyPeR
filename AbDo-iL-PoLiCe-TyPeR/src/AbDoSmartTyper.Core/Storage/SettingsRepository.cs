using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using AbDoSmartTyper.Core.Models;

namespace AbDoSmartTyper.Core.Storage;

public sealed class SettingsRepository
{
    private readonly string _filePath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public SettingsRepository(string? customPath = null)
    {
        if (string.IsNullOrEmpty(customPath))
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appDir = Path.Combine(localAppData, "AbDo iL PoLiCe TyPeR");
            Directory.CreateDirectory(appDir);
            _filePath = Path.Combine(appDir, "settings.json");

            // Migration from legacy path if exists
            try
            {
                if (!File.Exists(_filePath))
                {
                    string oldAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    string oldPath = Path.Combine(oldAppData, "AbDoSmartTyper", "settings.json");
                    if (File.Exists(oldPath))
                    {
                        File.Copy(oldPath, _filePath, overwrite: false);
                    }
                }
            }
            catch
            {
                // Non-fatal
            }
        }
        else
        {
            _filePath = customPath;
        }
    }

    public async Task<AppSettings> LoadSettingsAsync()
    {
        if (!File.Exists(_filePath))
        {
            var defaults = new AppSettings();
            await SaveSettingsAsync(defaults).ConfigureAwait(false);
            return defaults;
        }

        try
        {
            await using var stream = File.OpenRead(_filePath);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions).ConfigureAwait(false);
            return settings ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public async Task SaveSettingsAsync(AppSettings settings)
    {
        string tempPath = _filePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, settings, JsonOptions).ConfigureAwait(false);
        }
        File.Move(tempPath, _filePath, overwrite: true);
    }
}

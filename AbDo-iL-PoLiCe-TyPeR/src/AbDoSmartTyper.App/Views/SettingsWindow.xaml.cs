using System.Windows;
using System.Windows.Controls;
using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Services;
using AbDoSmartTyper.Core.Storage;
using Microsoft.Win32;

namespace AbDoSmartTyper.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SmartTyperEngine _engine;
    private readonly IShortcutRepository _repository;

    public SettingsWindow(SmartTyperEngine engine, IShortcutRepository? repository = null)
    {
        InitializeComponent();
        _engine = engine;
        _repository = repository ?? new JsonShortcutRepository();

        LoadValues();
    }

    private void LoadValues()
    {
        var s = _engine.Settings;
        ActivationKeyCombo.SelectedIndex = (int)s.ActivationKey;
        StartWithWindowsCheck.IsChecked = s.StartWithWindows;
        StartEngineOnLaunchCheck.IsChecked = s.StartEngineOnLaunch;
        CloseToTrayCheck.IsChecked = s.CloseToTray;
        CaseSensitiveCheck.IsChecked = s.CaseSensitive;

        SavedShortcutsCountText.Text = $"{_engine.Shortcuts.Count} saved";
        LastBackupDateText.Text = s.LastBackupDate.HasValue
            ? s.LastBackupDate.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
            : "Never exported";
    }

    private async void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        var s = _engine.Settings;

        if (ActivationKeyCombo.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out int keyIdx))
        {
            s.ActivationKey = (TriggerActivationKey)keyIdx;
        }

        bool startWithWin = StartWithWindowsCheck.IsChecked == true;
        s.StartWithWindows = startWithWin;
        WindowsStartupService.SetStartup(startWithWin);

        s.StartEngineOnLaunch = StartEngineOnLaunchCheck.IsChecked == true;
        s.CloseToTray = CloseToTrayCheck.IsChecked == true;
        s.CaseSensitive = CaseSensitiveCheck.IsChecked == true;

        await _engine.UpdateSettingsAsync(s).ConfigureAwait(true);

        DialogResult = true;
        Close();
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON Backup files (*.json)|*.json|All files (*.*)|*.*",
            FileName = "AbDo-iL-PoLiCe-TyPeR-Backup.json",
            Title = "Export Shortcuts Backup"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                await _engine.ExportBackupAsync(dialog.FileName).ConfigureAwait(true);
                LoadValues();

                MessageBox.Show(
                    $"All {_engine.Shortcuts.Count} shortcuts were successfully exported to:\n{dialog.FileName}\n\nArabic, English, emojis, and multiline replacements are preserved with full UTF-8 fidelity.",
                    "Export Successful",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async void OnImportRestoreClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON Backup files (*.json)|*.json|All files (*.*)|*.*",
            Title = "Select Shortcut Backup File"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                // 1. Validate the selected backup file before modifying anything
                var validation = await _engine.ValidateBackupAsync(dialog.FileName).ConfigureAwait(true);
                if (!validation.IsValid)
                {
                    MessageBox.Show(
                        $"The selected file is not a valid backup archive:\n{validation.ErrorMessage}\n\nYour existing shortcuts were not modified.",
                        "Validation Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                if (validation.ShortcutCount == 0)
                {
                    MessageBox.Show(
                        "The selected backup contains no valid shortcuts.",
                        "Empty Backup",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                // 2. Present user with Merge vs Full Restore confirmation dialog
                var restoreDialog = new RestoreOptionsDialog(validation, dialog.FileName)
                {
                    Owner = this
                };

                if (restoreDialog.ShowDialog() == true)
                {
                    var restored = await _engine.RestoreShortcutsAsync(dialog.FileName, restoreDialog.SelectedMode).ConfigureAwait(true);
                    LoadValues();

                    string modeName = restoreDialog.SelectedMode switch
                    {
                        RestoreMode.FullRestore => "Full Restore (Replaced all)",
                        RestoreMode.MergeOverwriteDuplicates => "Merge (Updated duplicates)",
                        _ => "Merge (Skipped duplicates)"
                    };

                    MessageBox.Show(
                        $"Successfully completed {modeName}!\n\nTotal active shortcuts: {restored.Count}\nA pre-restore safety backup was saved automatically.",
                        "Restore Successful",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Restore failed: {ex.Message}\n\nAny original shortcuts remain safe.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async void OnClearHistoryClick(object sender, RoutedEventArgs e)
    {
        var res = MessageBox.Show("Are you sure you want to reset all usage counters?", "Reset Usage", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res == MessageBoxResult.Yes)
        {
            foreach (var s in _engine.Shortcuts)
            {
                s.UsageCount = 0;
                s.LastUsedAt = null;
                await _engine.AddOrUpdateShortcutAsync(s).ConfigureAwait(true);
            }
            MessageBox.Show("Usage statistics cleared.", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        var res = MessageBox.Show("Reset all engine settings to original defaults?", "Reset", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (res == MessageBoxResult.Yes)
        {
            var def = new AppSettings();
            await _engine.UpdateSettingsAsync(def).ConfigureAwait(true);
            LoadValues();
            MessageBox.Show("Settings reset to defaults.", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

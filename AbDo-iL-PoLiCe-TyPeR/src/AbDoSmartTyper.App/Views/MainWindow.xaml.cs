using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AbDoSmartTyper.App.ViewModels;
using AbDoSmartTyper.Core.Models;
using Microsoft.Win32;

namespace AbDoSmartTyper.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Intercept close and minimize to tray if configured
        if (_viewModel.Engine.Settings.CloseToTray)
        {
            e.Cancel = true;
            this.Hide();
            return;
        }

        base.OnClosing(e);
    }

    private void OnMinimizeToTrayClick(object sender, RoutedEventArgs e)
    {
        this.Hide();
    }

    private async void OnAddShortcutClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ShortcutEditDialog(existingShortcuts: _viewModel.AllShortcuts)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true && dialog.ResultShortcut != null)
        {
            await _viewModel.Engine.AddOrUpdateShortcutAsync(dialog.ResultShortcut);
            await _viewModel.RefreshShortcutsAsync();
        }
    }

    private async void OnEditShortcutRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ShortcutItem item })
        {
            var dialog = new ShortcutEditDialog(item, _viewModel.AllShortcuts)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true && dialog.ResultShortcut != null)
            {
                await _viewModel.Engine.AddOrUpdateShortcutAsync(dialog.ResultShortcut);
                await _viewModel.RefreshShortcutsAsync();
            }
        }
    }

    private void OnSpeedPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int ms))
        {
            _viewModel.TypingSpeedMs = ms;
        }
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON Backup files (*.json)|*.json|All files (*.*)|*.*",
            FileName = "AbDo-iL-PoLiCe-TyPeR-Backup.json",
            Title = "تصدير الاختصارات · Export Shortcuts Backup"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                await _viewModel.Engine.ExportBackupAsync(dialog.FileName).ConfigureAwait(true);

                MessageBox.Show(
                    $"تم تصدير {_viewModel.Engine.Shortcuts.Count} اختصاراً بنجاح إلى:\n{dialog.FileName}\n\nArabic, English, emojis, and multiline replacements are preserved with full UTF-8 fidelity.",
                    "نجاح التصدير · Export Successful",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"فشل التصدير · Export failed: {ex.Message}", "خطأ · Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async void OnImportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON Backup files (*.json)|*.json|All files (*.*)|*.*",
            Title = "استرداد الاختصارات · Select Shortcut Backup File"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                var validation = await _viewModel.Engine.ValidateBackupAsync(dialog.FileName).ConfigureAwait(true);
                if (!validation.IsValid)
                {
                    MessageBox.Show(
                        $"الملف المحدد ليس نسخة احتياطية صالحة:\n{validation.ErrorMessage}\n\nلم يتم تعديل اختصاراتك الحالية.",
                        "فشل التحقق · Validation Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                if (validation.ShortcutCount == 0)
                {
                    MessageBox.Show(
                        "النسخة الاحتياطية لا تحتوي على أي اختصارات صالحة.\nThe selected backup contains no valid shortcuts.",
                        "نسخة فارغة · Empty Backup",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                var restoreDialog = new RestoreOptionsDialog(validation, dialog.FileName)
                {
                    Owner = this
                };

                if (restoreDialog.ShowDialog() == true)
                {
                    var restored = await _viewModel.Engine.RestoreShortcutsAsync(dialog.FileName, restoreDialog.SelectedMode).ConfigureAwait(true);
                    await _viewModel.RefreshShortcutsAsync();

                    string modeName = restoreDialog.SelectedMode switch
                    {
                        RestoreMode.FullRestore => "استبدال كامل · Full Restore",
                        RestoreMode.MergeOverwriteDuplicates => "دمج مع تحديث المكرر · Merge (Updated duplicates)",
                        _ => "دمج مع تخطي المكرر · Merge (Skipped duplicates)"
                    };

                    MessageBox.Show(
                        $"تمت العملية بنجاح: {modeName}\n\nإجمالي الاختصارات النشطة: {restored.Count}\nتم حفظ نسخة احتياطية تلقائية قبل الاسترداد.",
                        "نجاح الاسترداد · Restore Successful",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"فشل الاسترداد · Restore failed: {ex.Message}\n\nاختصاراتك الأصلية آمنة.", "خطأ · Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private async void OnOpenSettingsClick(object sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow(_viewModel.Engine)
        {
            Owner = this
        };

        if (settingsWindow.ShowDialog() == true)
        {
            await _viewModel.RefreshShortcutsAsync();
        }
    }
}

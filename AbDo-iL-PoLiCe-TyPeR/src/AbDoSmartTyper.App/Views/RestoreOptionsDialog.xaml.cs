using System.Windows;
using AbDoSmartTyper.Core.Models;

namespace AbDoSmartTyper.App.Views;

public partial class RestoreOptionsDialog : Window
{
    public RestoreMode SelectedMode { get; private set; } = RestoreMode.MergeSkipDuplicates;

    public RestoreOptionsDialog(BackupValidationResult validation, string filePath)
    {
        InitializeComponent();

        ShortcutCountText.Text = $"{validation.ShortcutCount} shortcuts found";
        ExportDateText.Text = validation.ExportedAt.HasValue
            ? validation.ExportedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
            : "Legacy Backup (Format v0)";
        FilePathText.Text = filePath;
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (FullRestoreRadio.IsChecked == true)
        {
            var warn = MessageBox.Show(
                "You selected FULL RESTORE. This will replace all current shortcuts with the backup file.\n\nA safety backup of your current shortcuts will be created automatically.\n\nDo you want to proceed?",
                "Confirm Full Restore",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (warn != MessageBoxResult.Yes)
            {
                return;
            }

            SelectedMode = RestoreMode.FullRestore;
        }
        else if (MergeOverwriteRadio.IsChecked == true)
        {
            SelectedMode = RestoreMode.MergeOverwriteDuplicates;
        }
        else
        {
            SelectedMode = RestoreMode.MergeSkipDuplicates;
        }

        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

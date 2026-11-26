using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AbDoSmartTyper.App.ViewModels;
using AbDoSmartTyper.Core.Models;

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

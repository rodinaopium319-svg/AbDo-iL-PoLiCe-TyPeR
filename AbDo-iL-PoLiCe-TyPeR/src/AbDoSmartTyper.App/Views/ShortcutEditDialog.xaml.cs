using System.Windows;
using AbDoSmartTyper.Core.Models;

namespace AbDoSmartTyper.App.Views;

public partial class ShortcutEditDialog : Window
{
    private readonly ShortcutItem? _editingShortcut;
    private readonly IEnumerable<ShortcutItem> _existingShortcuts;

    public ShortcutItem? ResultShortcut { get; private set; }

    public ShortcutEditDialog(ShortcutItem? shortcut = null, IEnumerable<ShortcutItem>? existingShortcuts = null)
    {
        InitializeComponent();
        _editingShortcut = shortcut;
        _existingShortcuts = existingShortcuts ?? [];

        if (_editingShortcut != null)
        {
            TitleText.Text = "Edit Shortcut";
            TriggerInput.Text = _editingShortcut.Trigger;
            ReplacementInput.Text = _editingShortcut.Replacement;
            CategoryInput.Text = _editingShortcut.Category;
            DescriptionInput.Text = _editingShortcut.Description;
            IsEnabledCheckBox.IsChecked = _editingShortcut.IsEnabled;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        string trigger = TriggerInput.Text.Trim();
        string replacement = ReplacementInput.Text;

        bool hasError = false;

        if (string.IsNullOrWhiteSpace(trigger))
        {
            TriggerErrorText.Text = "Shortcut trigger cannot be empty.";
            TriggerErrorText.Visibility = Visibility.Visible;
            hasError = true;
        }
        else
        {
            // Check for trigger collision
            bool isConflict = _existingShortcuts.Any(s =>
                s.Trigger.Equals(trigger, StringComparison.Ordinal) &&
                (_editingShortcut == null || s.Id != _editingShortcut.Id));

            if (isConflict)
            {
                TriggerErrorText.Text = $"Trigger '{trigger}' is already in use by another shortcut.";
                TriggerErrorText.Visibility = Visibility.Visible;
                hasError = true;
            }
            else
            {
                TriggerErrorText.Visibility = Visibility.Collapsed;
            }
        }

        if (string.IsNullOrEmpty(replacement))
        {
            ReplacementErrorText.Text = "Replacement text cannot be empty.";
            ReplacementErrorText.Visibility = Visibility.Visible;
            hasError = true;
        }
        else
        {
            ReplacementErrorText.Visibility = Visibility.Collapsed;
        }

        if (hasError) return;

        ResultShortcut = new ShortcutItem
        {
            Id = _editingShortcut?.Id ?? Guid.NewGuid().ToString("N"),
            Trigger = trigger,
            Replacement = replacement,
            Category = string.IsNullOrWhiteSpace(CategoryInput.Text) ? "General" : CategoryInput.Text.Trim(),
            Description = DescriptionInput.Text.Trim(),
            IsEnabled = IsEnabledCheckBox.IsChecked == true,
            CreatedAt = _editingShortcut?.CreatedAt ?? DateTime.UtcNow,
            UsageCount = _editingShortcut?.UsageCount ?? 0,
            LastUsedAt = _editingShortcut?.LastUsedAt
        };

        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

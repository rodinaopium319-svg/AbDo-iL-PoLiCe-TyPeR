using System.Collections.ObjectModel;
using System.Windows.Input;
using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Services;

namespace AbDoSmartTyper.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly SmartTyperEngine _engine;
    private string _searchText = string.Empty;
    private ShortcutItem? _selectedShortcut;
    private string _lastActivity = "Engine ready";

    public SmartTyperEngine Engine => _engine;

    public ObservableCollection<ShortcutItem> AllShortcuts { get; } = [];
    public ObservableCollection<ShortcutItem> FilteredShortcuts { get; } = [];
    public ObservableCollection<string> RecentActivity { get; } = [];

    public bool IsEngineRunning
    {
        get => _engine.IsRunning;
        set
        {
            if (value != _engine.IsRunning)
            {
                if (value) _engine.Start();
                else _engine.Stop();
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusColor));
            }
        }
    }

    public string StatusText => _engine.IsRunning ? "RUNNING" : "STOPPED";
    public string StatusColor => _engine.IsRunning ? "#16A34A" : "#DC2626";

    public int TypingSpeedMs
    {
        get => _engine.CurrentSpeedMs;
        set
        {
            if (value >= 0 && value != _engine.CurrentSpeedMs)
            {
                _engine.CurrentSpeedMs = value;
                _engine.Settings.TypingSpeedMs = value;
                _ = _engine.UpdateSettingsAsync(_engine.Settings);
                OnPropertyChanged();
                OnPropertyChanged(nameof(SpeedDescription));
            }
        }
    }

    public string SpeedDescription => TypingSpeedMs switch
    {
        0 => "0 ms - Instantaneous batch injection (Zero delay)",
        <= 2 => $"{TypingSpeedMs} ms - Ultra-fast typing",
        <= 10 => $"{TypingSpeedMs} ms - Fast responsive typing",
        <= 30 => $"{TypingSpeedMs} ms - Natural typing speed",
        _ => $"{TypingSpeedMs} ms - Deliberate paced typing"
    };

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetField(ref _searchText, value))
            {
                ApplyFilter();
            }
        }
    }

    public ShortcutItem? SelectedShortcut
    {
        get => _selectedShortcut;
        set => SetField(ref _selectedShortcut, value);
    }

    public string LastActivity
    {
        get => _lastActivity;
        private set => SetField(ref _lastActivity, value);
    }

    public int TotalShortcutsCount => AllShortcuts.Count;
    public int ActiveShortcutsCount => AllShortcuts.Count(s => s.IsEnabled);
    public long TotalExpansionsCount => _engine.TotalExpansions;

    public ICommand ToggleEngineCommand { get; }
    public ICommand DeleteShortcutCommand { get; }
    public ICommand ToggleShortcutCommand { get; }

    public MainViewModel(SmartTyperEngine engine)
    {
        _engine = engine;

        ToggleEngineCommand = new RelayCommand(() =>
        {
            IsEngineRunning = !IsEngineRunning;
        });

        DeleteShortcutCommand = new RelayCommand(async (param) =>
        {
            if (param is ShortcutItem item)
            {
                await _engine.DeleteShortcutAsync(item.Id);
                AllShortcuts.Remove(item);
                FilteredShortcuts.Remove(item);
                UpdateCounts();
            }
        });

        ToggleShortcutCommand = new RelayCommand(async (param) =>
        {
            if (param is ShortcutItem item)
            {
                item.IsEnabled = !item.IsEnabled;
                await _engine.AddOrUpdateShortcutAsync(item);
                UpdateCounts();
                ApplyFilter();
            }
        });

        _engine.StatusChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsEngineRunning));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusColor));
        };

        _engine.ShortcutExpanded += (_, e) =>
        {
            void Update()
            {
                LastActivity = $"Expanded '{e.Shortcut.Trigger}' ({e.ElapsedMs} ms)";
                RecentActivity.Insert(0, $"{DateTime.Now:HH:mm:ss}   '{e.Shortcut.Trigger}'  →  {e.ElapsedMs} ms");
                while (RecentActivity.Count > 30)
                {
                    RecentActivity.RemoveAt(RecentActivity.Count - 1);
                }
                OnPropertyChanged(nameof(LastActivity));
                OnPropertyChanged(nameof(TotalExpansionsCount));
            }

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(Update);
            }
            else
            {
                Update();
            }
        };
    }

    public async Task RefreshShortcutsAsync()
    {
        AllShortcuts.Clear();
        foreach (var s in _engine.Shortcuts)
        {
            AllShortcuts.Add(s);
        }
        ApplyFilter();
        UpdateCounts();
    }

    public void ApplyFilter()
    {
        FilteredShortcuts.Clear();
        string q = _searchText.Trim();

        foreach (var s in AllShortcuts)
        {
            if (string.IsNullOrEmpty(q) ||
                s.Trigger.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Replacement.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Category.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                FilteredShortcuts.Add(s);
            }
        }
    }

    public void UpdateCounts()
    {
        OnPropertyChanged(nameof(TotalShortcutsCount));
        OnPropertyChanged(nameof(ActiveShortcutsCount));
        OnPropertyChanged(nameof(TotalExpansionsCount));
    }
}

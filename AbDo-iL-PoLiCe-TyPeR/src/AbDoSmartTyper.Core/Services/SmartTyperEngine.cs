using System.Diagnostics;
using AbDoSmartTyper.Core.KeyboardEngine;
using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Storage;
using AbDoSmartTyper.Core.TypingEngine;

namespace AbDoSmartTyper.Core.Services;

public sealed class ExpansionEventArgs : EventArgs
{
    public ShortcutItem Shortcut { get; init; } = default!;
    public long ElapsedMs { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Central orchestrator coordinating low-level keyboard capture, deterministic
/// shortcut matching, and synchronized, non-overlapping Unicode text injection.
/// </summary>
public sealed class SmartTyperEngine : IDisposable
{
    private readonly GlobalKeyboardHook _hook;
    private readonly ShortcutDetector _detector;
    private readonly IInputSimulator _simulator;
    private readonly IShortcutRepository _repository;
    private readonly SettingsRepository _settingsRepository;

    private readonly List<ShortcutItem> _shortcuts = [];
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _typingLock = new(1, 1);

    private CancellationTokenSource? _engineCts;
    private bool _isRunning;
    private long _totalExpansions;
    private int _isDisposed;

    public event EventHandler<bool>? StatusChanged;
    public event EventHandler<ExpansionEventArgs>? ShortcutExpanded;

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (_isRunning != value)
            {
                _isRunning = value;
                StatusChanged?.Invoke(this, value);
            }
        }
    }

    public int CurrentSpeedMs
    {
        get => _simulator.CurrentSpeedMs;
        set => _simulator.CurrentSpeedMs = value;
    }

    public long TotalExpansions => Interlocked.Read(ref _totalExpansions);

    public IReadOnlyList<ShortcutItem> Shortcuts
    {
        get
        {
            lock (_stateLock)
            {
                return _shortcuts.ToList();
            }
        }
    }

    public AppSettings Settings { get; private set; }

    public SmartTyperEngine(
        IShortcutRepository? repository = null,
        SettingsRepository? settingsRepository = null,
        IInputSimulator? simulator = null)
    {
        _repository = repository ?? new JsonShortcutRepository();
        _settingsRepository = settingsRepository ?? new SettingsRepository();
        _simulator = simulator ?? new WindowsInputSimulator();

        Settings = new AppSettings();
        _detector = new ShortcutDetector(Settings);
        _hook = new GlobalKeyboardHook();

        _hook.KeyPressed += OnHookKeyPressed;
        _detector.ShortcutMatched += OnShortcutMatched;
    }

    public async Task InitializeAsync()
    {
        Settings = await _settingsRepository.LoadSettingsAsync().ConfigureAwait(false);
        _simulator.CurrentSpeedMs = Settings.TypingSpeedMs;
        _detector.UpdateSettings(Settings);

        var loadedShortcuts = await _repository.LoadShortcutsAsync().ConfigureAwait(false);
        lock (_stateLock)
        {
            _shortcuts.Clear();
            _shortcuts.AddRange(loadedShortcuts);
        }
        _detector.SetShortcuts(loadedShortcuts);

        if (Settings.StartEngineOnLaunch && Settings.IsEngineEnabled)
        {
            Start();
        }
    }

    public bool Start()
    {
        lock (_stateLock)
        {
            if (Volatile.Read(ref _isDisposed) != 0) return false;
            if (IsRunning) return true;

            // Create a fresh cancellation context for this active session
            _engineCts?.Cancel();
            _engineCts?.Dispose();
            _engineCts = new CancellationTokenSource();

            bool hooked = _hook.Install();
            if (hooked)
            {
                _detector.ClearBuffer();
                IsRunning = true;
                Settings.IsEngineEnabled = true;
            }
            return IsRunning;
        }
    }

    public void Stop()
    {
        lock (_stateLock)
        {
            if (!IsRunning) return;

            // Immediately mark as stopped to disable shortcut capture and reject incoming events
            IsRunning = false;
            Settings.IsEngineEnabled = false;

            _detector.ClearBuffer();
            _hook.Uninstall();

            // Cancel any currently executing typing operation and all queued pending replacements
            try
            {
                _engineCts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed
            }
        }
    }

    public void Toggle()
    {
        if (IsRunning)
        {
            Stop();
        }
        else
        {
            Start();
        }
    }

    private void OnHookKeyPressed(object? sender, KeyInputEventArgs e)
    {
        if (!IsRunning || Volatile.Read(ref _isDisposed) != 0) return;
        _detector.ProcessKeyEvent(e.VkCode, e.Character);
    }

    private void OnShortcutMatched(object? sender, ShortcutMatchedEventArgs e)
    {
        if (!IsRunning || Volatile.Read(ref _isDisposed) != 0) return;

        var cts = _engineCts;
        if (cts == null || cts.IsCancellationRequested) return;
        var token = cts.Token;

        // Execute asynchronous text replacement ensuring strict serialization (one operation at a time)
        _ = Task.Run(async () =>
        {
            try
            {
                if (token.IsCancellationRequested || !IsRunning) return;

                // Wait for any active typing operation to finish to prevent character interleaving
                await _typingLock.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    // Re-verify cancellation once lock is acquired
                    if (token.IsCancellationRequested || !IsRunning) return;

                    var sw = Stopwatch.StartNew();
                    await _simulator.ReplaceTextAsync(e.CharsToDelete, e.Shortcut.Replacement, token).ConfigureAwait(false);
                    sw.Stop();

                    Interlocked.Increment(ref _totalExpansions);
                    e.Shortcut.UsageCount++;
                    e.Shortcut.LastUsedAt = DateTime.UtcNow;

                    ShortcutExpanded?.Invoke(this, new ExpansionEventArgs
                    {
                        Shortcut = e.Shortcut,
                        ElapsedMs = sw.ElapsedMilliseconds,
                        Timestamp = DateTime.UtcNow
                    });

                    _ = SaveShortcutsAsync();
                }
                finally
                {
                    _typingLock.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Operation stopped or cancelled cleanly
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SmartTyperEngine] Expansion error: {ex.Message}");
            }
        }, token);
    }

    public async Task AddOrUpdateShortcutAsync(ShortcutItem item)
    {
        lock (_stateLock)
        {
            int index = _shortcuts.FindIndex(s => s.Id == item.Id || s.Trigger.Equals(item.Trigger, StringComparison.Ordinal));
            if (index >= 0)
            {
                _shortcuts[index] = item;
            }
            else
            {
                _shortcuts.Add(item);
            }
            _detector.SetShortcuts(_shortcuts);
        }

        await SaveShortcutsAsync().ConfigureAwait(false);
    }

    public async Task DeleteShortcutAsync(string id)
    {
        lock (_stateLock)
        {
            _shortcuts.RemoveAll(s => s.Id == id);
            _detector.SetShortcuts(_shortcuts);
        }

        await SaveShortcutsAsync().ConfigureAwait(false);
    }

    public async Task SaveShortcutsAsync()
    {
        List<ShortcutItem> snapshot;
        lock (_stateLock)
        {
            snapshot = _shortcuts.Select(s => s.Clone()).ToList();
        }
        await _repository.SaveShortcutsAsync(snapshot).ConfigureAwait(false);
    }

    public async Task UpdateSettingsAsync(AppSettings newSettings)
    {
        Settings = newSettings;
        _simulator.CurrentSpeedMs = newSettings.TypingSpeedMs;
        _detector.UpdateSettings(newSettings);
        await _settingsRepository.SaveSettingsAsync(newSettings).ConfigureAwait(false);
    }

    public async Task<string> ExportBackupAsync(string filePath)
    {
        List<ShortcutItem> snapshot;
        lock (_stateLock)
        {
            snapshot = _shortcuts.Select(s => s.Clone()).ToList();
        }

        await _repository.ExportBackupAsync(filePath, snapshot).ConfigureAwait(false);

        Settings.LastBackupDate = DateTime.UtcNow;
        await _settingsRepository.SaveSettingsAsync(Settings).ConfigureAwait(false);
        return filePath;
    }

    public Task<BackupValidationResult> ValidateBackupAsync(string filePath)
    {
        return _repository.ValidateBackupFileAsync(filePath);
    }

    public async Task<List<ShortcutItem>> RestoreShortcutsAsync(string filePath, RestoreMode mode)
    {
        List<ShortcutItem> current;
        lock (_stateLock)
        {
            current = _shortcuts.Select(s => s.Clone()).ToList();
        }

        var restored = await _repository.RestoreShortcutsAsync(filePath, mode, current).ConfigureAwait(false);

        lock (_stateLock)
        {
            _shortcuts.Clear();
            _shortcuts.AddRange(restored);
            _detector.SetShortcuts(_shortcuts);
        }

        return restored;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0) return;

        Stop();

        _hook.Dispose();

        try
        {
            _engineCts?.Dispose();
        }
        catch
        {
            // Ignore
        }

        _typingLock.Dispose();
        GC.SuppressFinalize(this);
    }
}

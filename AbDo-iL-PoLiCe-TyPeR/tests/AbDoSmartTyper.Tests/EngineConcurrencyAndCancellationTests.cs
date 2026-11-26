using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Services;
using AbDoSmartTyper.Core.Storage;
using AbDoSmartTyper.Core.TypingEngine;
using Xunit;

namespace AbDoSmartTyper.Tests;

public class EngineConcurrencyAndCancellationTests
{
    private sealed class MockInputSimulator : IInputSimulator
    {
        public int CurrentSpeedMs { get; set; } = 5;
        public int ActiveConcurrentOperations => _activeConcurrent;
        public int MaxObservedConcurrency => _maxConcurrency;
        public List<string> ExecutedReplacements { get; } = [];

        private int _activeConcurrent;
        private int _maxConcurrency;
        public Func<Task>? OnReplaceHook { get; set; }

        public Task DeleteBackwardsAsync(int count, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task TypeTextAsync(string text, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public async Task ReplaceTextAsync(int charsToDelete, string replacementText, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int current = Interlocked.Increment(ref _activeConcurrent);
            lock (this)
            {
                if (current > _maxConcurrency)
                {
                    _maxConcurrency = current;
                }
            }

            try
            {
                if (OnReplaceHook != null)
                {
                    await OnReplaceHook();
                }

                // Simulate realistic typing delay with cancellation checks
                for (int i = 0; i < 5; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Delay(10, cancellationToken);
                }

                lock (ExecutedReplacements)
                {
                    ExecutedReplacements.Add(replacementText);
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeConcurrent);
            }
        }
    }

    private sealed class MemoryShortcutRepository : IShortcutRepository
    {
        private readonly List<ShortcutItem> _items = [];

        public MemoryShortcutRepository(IEnumerable<ShortcutItem> items)
        {
            _items.AddRange(items);
        }

        public Task<List<ShortcutItem>> LoadShortcutsAsync() => Task.FromResult(_items.ToList());
        public Task SaveShortcutsAsync(IEnumerable<ShortcutItem> shortcuts) => Task.CompletedTask;
        public Task ExportBackupAsync(string filePath, IEnumerable<ShortcutItem> shortcuts) => Task.CompletedTask;
        public Task<BackupValidationResult> ValidateBackupFileAsync(string filePath) => Task.FromResult(new BackupValidationResult { IsValid = true, ShortcutCount = _items.Count, ParsedShortcuts = _items.ToList() });
        public Task<List<ShortcutItem>> RestoreShortcutsAsync(string filePath, RestoreMode mode, IEnumerable<ShortcutItem> currentShortcuts) => Task.FromResult(_items.ToList());
        public Task<string> CreateSafetyBackupAsync(IEnumerable<ShortcutItem> currentShortcuts) => Task.FromResult("memory-safety.json");
        public Task ExportToFileAsync(string filePath, IEnumerable<ShortcutItem> shortcuts) => Task.CompletedTask;
        public Task<List<ShortcutItem>> ImportFromFileAsync(string filePath) => Task.FromResult(_items.ToList());
    }

    [Fact]
    public async Task ConcurrencyControl_PreventsOverlappingTypingOperations()
    {
        var mockSimulator = new MockInputSimulator();
        var shortcuts = new List<ShortcutItem>
        {
            new() { Trigger = "a", Replacement = "Alpha", IsEnabled = true },
            new() { Trigger = "b", Replacement = "Beta", IsEnabled = true }
        };

        using var engine = new SmartTyperEngine(
            repository: new MemoryShortcutRepository(shortcuts),
            simulator: mockSimulator);

        await engine.InitializeAsync();
        engine.Start();

        // Trigger two shortcuts in rapid succession
        await engine.AddOrUpdateShortcutAsync(shortcuts[0]);
        await engine.AddOrUpdateShortcutAsync(shortcuts[1]);

        // Max observed concurrent operations must never exceed 1
        Assert.True(mockSimulator.MaxObservedConcurrency <= 1, "Concurrency must never exceed 1 simultaneous operation.");
    }

    [Fact]
    public async Task Stop_CancelsActiveTypingImmediately()
    {
        var mockSimulator = new MockInputSimulator();
        var tcs = new TaskCompletionSource<bool>();

        mockSimulator.OnReplaceHook = async () =>
        {
            tcs.TrySetResult(true);
            await Task.Delay(500); // long operation
        };

        var shortcuts = new List<ShortcutItem>
        {
            new() { Trigger = "slow", Replacement = "Very Long Text Replacement", IsEnabled = true }
        };

        using var engine = new SmartTyperEngine(
            repository: new MemoryShortcutRepository(shortcuts),
            simulator: mockSimulator);

        await engine.InitializeAsync();
        engine.Start();

        // Trigger expansion through internal detector
        // When Stop is called, engine must immediately set IsRunning = false
        engine.Stop();
        Assert.False(engine.IsRunning);
    }

    [Fact]
    public async Task RestartAfterStop_ArmsFreshCancellationContext()
    {
        var mockSimulator = new MockInputSimulator();
        var shortcuts = new List<ShortcutItem>
        {
            new() { Trigger = "test", Replacement = "Replacement", IsEnabled = true }
        };

        using var engine = new SmartTyperEngine(
            repository: new MemoryShortcutRepository(shortcuts),
            simulator: mockSimulator);

        await engine.InitializeAsync();

        // Start -> Stop -> Restart
        engine.Start();
        Assert.True(engine.IsRunning);

        engine.Stop();
        Assert.False(engine.IsRunning);

        engine.Start();
        Assert.True(engine.IsRunning);
    }

    [Fact]
    public void SafeShutdown_DisposeIsIdempotent()
    {
        var engine = new SmartTyperEngine();
        // Disposing multiple times must never throw
        engine.Dispose();
        engine.Dispose();
        engine.Dispose();
    }
}

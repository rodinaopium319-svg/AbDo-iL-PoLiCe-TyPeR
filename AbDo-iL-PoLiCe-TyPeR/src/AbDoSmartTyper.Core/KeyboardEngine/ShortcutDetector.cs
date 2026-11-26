using System.Text;
using AbDoSmartTyper.Core.Models;
using AbDoSmartTyper.Core.Native;

namespace AbDoSmartTyper.Core.KeyboardEngine;

public sealed class ShortcutMatchedEventArgs : EventArgs
{
    public ShortcutItem Shortcut { get; init; } = default!;
    public int CharsToDelete { get; init; }
}

/// <summary>
/// Maintains an in-memory keystroke buffer and evaluates triggers against active shortcuts
/// using deterministic longest-match priority and word-boundary detection.
/// </summary>
public sealed class ShortcutDetector
{
    private readonly StringBuilder _buffer = new();
    private readonly object _lock = new();
    private readonly List<ShortcutItem> _sortedShortcuts = [];
    private AppSettings _settings;

    public event EventHandler<ShortcutMatchedEventArgs>? ShortcutMatched;

    public ShortcutDetector(AppSettings settings)
    {
        _settings = settings;
    }

    public void UpdateSettings(AppSettings settings)
    {
        lock (_lock)
        {
            _settings = settings;
            _buffer.Clear();
        }
    }

    public void SetShortcuts(IEnumerable<ShortcutItem> shortcuts)
    {
        lock (_lock)
        {
            _sortedShortcuts.Clear();
            var valid = shortcuts
                .Where(sc => sc.IsEnabled && !string.IsNullOrWhiteSpace(sc.Trigger))
                // Deterministic ordering: longest triggers first, followed by ordinal tie-breaker
                .OrderByDescending(sc => sc.Trigger.Length)
                .ThenBy(sc => sc.Trigger, StringComparer.Ordinal);

            _sortedShortcuts.AddRange(valid);
        }
    }

    public void ClearBuffer()
    {
        lock (_lock)
        {
            _buffer.Clear();
        }
    }

    /// <summary>
    /// Processes a key event from the global hook.
    /// </summary>
    public void ProcessKeyEvent(uint vkCode, char? character)
    {
        lock (_lock)
        {
            // Backspace handling: pop last character
            if (vkCode == Win32Native.VK_BACK)
            {
                if (_buffer.Length > 0)
                {
                    _buffer.Remove(_buffer.Length - 1, 1);
                }
                return;
            }

            // Escape or arrow navigation keys reset the buffer
            if (vkCode is Win32Native.VK_ESCAPE or 0x25 or 0x26 or 0x27 or 0x28)
            {
                _buffer.Clear();
                return;
            }

            if (character is null)
            {
                return;
            }

            char c = character.Value;

            // Check if character is our activation delimiter
            bool isActivationKey = _settings.ActivationKey switch
            {
                TriggerActivationKey.Space => c == ' ' || vkCode == Win32Native.VK_SPACE,
                TriggerActivationKey.Enter => c == '\n' || c == '\r' || vkCode == Win32Native.VK_RETURN,
                TriggerActivationKey.Tab => c == '\t' || vkCode == Win32Native.VK_TAB,
                TriggerActivationKey.Instant => false,
                _ => c == ' '
            };

            if (isActivationKey)
            {
                // Inspect current buffer tail against registered shortcuts
                if (CheckAndTriggerMatch(hasTrailingDelimiter: true))
                {
                    return;
                }

                // If no match was found, record delimiter in buffer for boundary tracking
                _buffer.Append(c);
                TrimBufferIfNeeded();
                return;
            }

            // Normal typing character
            _buffer.Append(c);
            TrimBufferIfNeeded();

            // Instant mode checks after every keystroke
            if (_settings.ActivationKey == TriggerActivationKey.Instant)
            {
                CheckAndTriggerMatch(hasTrailingDelimiter: false);
            }
        }
    }

    private bool CheckAndTriggerMatch(bool hasTrailingDelimiter)
    {
        if (_buffer.Length == 0) return false;

        string current = _buffer.ToString();
        var comparison = _settings.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        // Iterate through deterministic longest-match ordered shortcuts
        foreach (var shortcut in _sortedShortcuts)
        {
            string trigger = shortcut.Trigger;

            if (current.EndsWith(trigger, comparison))
            {
                int triggerStart = current.Length - trigger.Length;

                // Validate word boundary: trigger must start at buffer beginning OR be preceded by non-letter/digit
                if (!IsAtWordBoundary(current, triggerStart))
                {
                    continue;
                }

                // Length to backspace: trigger length + 1 (if space/delimiter was typed)
                int charsToDelete = trigger.Length + (hasTrailingDelimiter ? 1 : 0);

                _buffer.Clear();

                ShortcutMatched?.Invoke(this, new ShortcutMatchedEventArgs
                {
                    Shortcut = shortcut,
                    CharsToDelete = charsToDelete
                });

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether the trigger starts at a word boundary (e.g. preceded by whitespace, punctuation,
    /// or start of buffer) to prevent triggering in the middle of unrelated words.
    /// </summary>
    private static bool IsAtWordBoundary(string text, int triggerStartIndex)
    {
        if (triggerStartIndex <= 0) return true;

        char prevChar = text[triggerStartIndex - 1];

        // Valid boundaries: whitespace, symbols, punctuation, or control characters.
        // If the preceding char is a letter or digit, the trigger is inside an existing word.
        return !char.IsLetterOrDigit(prevChar);
    }

    private void TrimBufferIfNeeded()
    {
        int max = Math.Max(16, _settings.MaxBufferSize);
        if (_buffer.Length > max)
        {
            _buffer.Remove(0, _buffer.Length - max);
        }
    }

    /// <summary>
    /// For unit testing and inspection.
    /// </summary>
    public string CurrentBuffer
    {
        get
        {
            lock (_lock)
            {
                return _buffer.ToString();
            }
        }
    }
}

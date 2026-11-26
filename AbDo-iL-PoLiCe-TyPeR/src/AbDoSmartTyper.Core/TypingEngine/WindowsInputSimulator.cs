using System.Runtime.InteropServices;
using AbDoSmartTyper.Core.Native;

namespace AbDoSmartTyper.Core.TypingEngine;

/// <summary>
/// Ultra-fast, high-precision Windows keyboard input simulator.
/// Uses native SendInput with KEYEVENTF_UNICODE for authentic character-by-character typing.
/// Attaches EXTRA_INFO_MAGIC to prevent loopbacks with the global hook.
/// Supports 0 ms immediate injection and dynamic live speed adjustments.
/// </summary>
public sealed class WindowsInputSimulator : IInputSimulator
{
    private volatile int _currentSpeedMs;

    public int CurrentSpeedMs
    {
        get => _currentSpeedMs;
        set => _currentSpeedMs = Math.Max(0, value);
    }

    public WindowsInputSimulator(int initialSpeedMs = 5)
    {
        CurrentSpeedMs = initialSpeedMs;
    }

    public async Task ReplaceTextAsync(int charsToDelete, string replacementText, CancellationToken cancellationToken = default)
    {
        if (charsToDelete > 0)
        {
            await DeleteBackwardsAsync(charsToDelete, cancellationToken).ConfigureAwait(false);
        }

        if (!string.IsNullOrEmpty(replacementText))
        {
            await TypeTextAsync(replacementText, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task DeleteBackwardsAsync(int count, CancellationToken cancellationToken = default)
    {
        if (count <= 0) return;

        int structSize = Marshal.SizeOf<Win32Native.INPUT>();

        // Build array of backspaces (down + up pairs)
        var inputs = new Win32Native.INPUT[count * 2];
        for (int i = 0; i < count; i++)
        {
            // Backspace Key Down
            inputs[i * 2] = new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = Win32Native.VK_BACK,
                        wScan = 0,
                        dwFlags = 0,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            };

            // Backspace Key Up
            inputs[i * 2 + 1] = new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = Win32Native.VK_BACK,
                        wScan = 0,
                        dwFlags = Win32Native.KEYEVENTF_KEYUP,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            };
        }

        // Send backspaces in a single rapid batch
        Win32Native.SendInput((uint)inputs.Length, inputs, structSize);

        // Small micro-pause if speed > 0 to allow target application UI buffer to flush
        if (_currentSpeedMs > 0)
        {
            await Task.Delay(Math.Min(10, _currentSpeedMs), cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task TypeTextAsync(string text, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(text)) return;

        int structSize = Marshal.SizeOf<Win32Native.INPUT>();

        // 0 ms Mode: Immediate injection without artificial delays
        if (_currentSpeedMs == 0)
        {
            var batchInputs = BuildUnicodeInputs(text);
            if (batchInputs.Length > 0)
            {
                Win32Native.SendInput((uint)batchInputs.Length, batchInputs, structSize);
            }
            return;
        }

        // Paced Mode: inject character-by-character, dynamically respecting current speed
        for (int i = 0; i < text.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            char c = text[i];
            Win32Native.INPUT[] pair;

            // Handle surrogate pairs for high Unicode / emojis
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                char low = text[++i];
                pair = BuildSurrogatePairInputs(c, low);
            }
            else
            {
                pair = BuildSingleCharInputs(c);
            }

            Win32Native.SendInput((uint)pair.Length, pair, structSize);

            // Read dynamic speed for each subsequent character
            int delay = _currentSpeedMs;
            if (delay > 0)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static Win32Native.INPUT[] BuildSingleCharInputs(char c)
    {
        // Special case for Enter/Newline: inject as VK_RETURN
        if (c == '\n' || c == '\r')
        {
            return
            [
                new Win32Native.INPUT
                {
                    type = Win32Native.INPUT_KEYBOARD,
                    u = new Win32Native.InputUnion
                    {
                        ki = new Win32Native.KEYBDINPUT
                        {
                            wVk = Win32Native.VK_RETURN,
                            wScan = 0,
                            dwFlags = 0,
                            time = 0,
                            dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                        }
                    }
                },
                new Win32Native.INPUT
                {
                    type = Win32Native.INPUT_KEYBOARD,
                    u = new Win32Native.InputUnion
                    {
                        ki = new Win32Native.KEYBDINPUT
                        {
                            wVk = Win32Native.VK_RETURN,
                            wScan = 0,
                            dwFlags = Win32Native.KEYEVENTF_KEYUP,
                            time = 0,
                            dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                        }
                    }
                }
            ];
        }

        return
        [
            // Key Down (Unicode)
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)c,
                        dwFlags = Win32Native.KEYEVENTF_UNICODE,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            },
            // Key Up (Unicode)
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)c,
                        dwFlags = Win32Native.KEYEVENTF_UNICODE | Win32Native.KEYEVENTF_KEYUP,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            }
        ];
    }

    private static Win32Native.INPUT[] BuildSurrogatePairInputs(char high, char low)
    {
        return
        [
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)high,
                        dwFlags = Win32Native.KEYEVENTF_UNICODE,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            },
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)low,
                        dwFlags = Win32Native.KEYEVENTF_UNICODE,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            },
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)high,
                        dwFlags = Win32Native.KEYEVENTF_UNICODE | Win32Native.KEYEVENTF_KEYUP,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            },
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_KEYBOARD,
                u = new Win32Native.InputUnion
                {
                    ki = new Win32Native.KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = (ushort)low,
                        dwFlags = Win32Native.KEYEVENTF_UNICODE | Win32Native.KEYEVENTF_KEYUP,
                        time = 0,
                        dwExtraInfo = Win32Native.EXTRA_INFO_MAGIC
                    }
                }
            }
        ];
    }

    private static Win32Native.INPUT[] BuildUnicodeInputs(string text)
    {
        var list = new List<Win32Native.INPUT>(text.Length * 2);

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                char low = text[++i];
                list.AddRange(BuildSurrogatePairInputs(c, low));
            }
            else
            {
                list.AddRange(BuildSingleCharInputs(c));
            }
        }

        return list.ToArray();
    }
}

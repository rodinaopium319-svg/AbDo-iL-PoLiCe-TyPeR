using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using AbDoSmartTyper.Core.Native;

namespace AbDoSmartTyper.Core.KeyboardEngine;

public sealed class KeyInputEventArgs : EventArgs
{
    public uint VkCode { get; init; }
    public uint ScanCode { get; init; }
    public char? Character { get; init; }
    public bool IsSpecialKey { get; init; }
}

/// <summary>
/// Manages the low-level Windows keyboard hook (WH_KEYBOARD_LL) to capture
/// keystrokes across all desktop applications while ignoring synthetic SendInput events.
/// </summary>
public sealed class GlobalKeyboardHook : IDisposable
{
    private IntPtr _hookId = IntPtr.Zero;
    private readonly Win32Native.LowLevelKeyboardProc _proc;
    private bool _isDisposed;

    public event EventHandler<KeyInputEventArgs>? KeyPressed;

    public bool IsInstalled => Volatile.Read(ref _hookId) != IntPtr.Zero;

    public GlobalKeyboardHook()
    {
        // Keep delegate reference alive in memory to prevent GC reclamation
        _proc = HookCallback;
    }

    public bool Install()
    {
        if (Volatile.Read(ref _hookId) != IntPtr.Zero || _isDisposed)
        {
            return true;
        }

        try
        {
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            var hModule = Win32Native.GetModuleHandle(curModule?.ModuleName);

            var hook = Win32Native.SetWindowsHookEx(Win32Native.WH_KEYBOARD_LL, _proc, hModule, 0);
            if (hook != IntPtr.Zero)
            {
                Volatile.Write(ref _hookId, hook);
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[GlobalKeyboardHook] Install error: {ex.Message}");
        }

        return false;
    }

    public void Uninstall()
    {
        var hhk = Interlocked.Exchange(ref _hookId, IntPtr.Zero);
        if (hhk != IntPtr.Zero)
        {
            Win32Native.UnhookWindowsHookEx(hhk);
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (_isDisposed)
        {
            return Win32Native.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        if (nCode >= 0 && (wParam == (IntPtr)Win32Native.WM_KEYDOWN || wParam == (IntPtr)Win32Native.WM_SYSKEYDOWN))
        {
            var hookStruct = Marshal.PtrToStructure<Win32Native.KBDLLHOOKSTRUCT>(lParam);

            // CRITICAL: Ignore all events injected by our own typing engine using magic marker 0xABDE8888.
            // This prevents recursive feedback loops.
            if (hookStruct.dwExtraInfo == Win32Native.EXTRA_INFO_MAGIC)
            {
                return Win32Native.CallNextHookEx(Volatile.Read(ref _hookId), nCode, wParam, lParam);
            }

            char? resolvedChar = ResolveUnicodeChar(hookStruct.vkCode, hookStruct.scanCode);

            KeyPressed?.Invoke(this, new KeyInputEventArgs
            {
                VkCode = hookStruct.vkCode,
                ScanCode = hookStruct.scanCode,
                Character = resolvedChar,
                IsSpecialKey = hookStruct.vkCode is Win32Native.VK_BACK or Win32Native.VK_RETURN or Win32Native.VK_TAB or Win32Native.VK_ESCAPE
            });
        }

        return Win32Native.CallNextHookEx(Volatile.Read(ref _hookId), nCode, wParam, lParam);
    }

    /// <summary>
    /// Translates a virtual key code into its active Unicode character representation
    /// based on the foreground application's keyboard layout (supporting Arabic, English, etc.).
    /// </summary>
    private static char? ResolveUnicodeChar(uint vkCode, uint scanCode)
    {
        // Special whitespace keys
        if (vkCode == Win32Native.VK_SPACE) return ' ';
        if (vkCode == Win32Native.VK_RETURN) return '\n';
        if (vkCode == Win32Native.VK_TAB) return '\t';

        var hWnd = Win32Native.GetForegroundWindow();
        if (hWnd == IntPtr.Zero) return null;

        uint threadId = Win32Native.GetWindowThreadProcessId(hWnd, out _);
        var layout = Win32Native.GetKeyboardLayout(threadId);

        byte[] keyState = new byte[256];
        Win32Native.GetKeyboardState(keyState);

        // Ensure Shift and Caps Lock states are current
        if ((Win32Native.GetKeyState(Win32Native.VK_SHIFT) & 0x8000) != 0)
        {
            keyState[Win32Native.VK_SHIFT] = 0x80;
        }
        if ((Win32Native.GetKeyState(Win32Native.VK_CAPITAL) & 0x0001) != 0)
        {
            keyState[Win32Native.VK_CAPITAL] = 0x01;
        }

        var sb = new StringBuilder(4);
        int result = Win32Native.ToUnicodeEx(vkCode, scanCode, keyState, sb, sb.Capacity, 0, layout);

        if (result > 0 && sb.Length > 0)
        {
            return sb[0];
        }

        return null;
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        Uninstall();
        GC.SuppressFinalize(this);
    }

    ~GlobalKeyboardHook()
    {
        Dispose();
    }
}

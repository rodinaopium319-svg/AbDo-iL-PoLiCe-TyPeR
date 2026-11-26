namespace AbDoSmartTyper.Core.Models;

public enum TriggerActivationKey
{
    Space = 0,
    Enter = 1,
    Tab = 2,
    Instant = 3 // Trigger immediately upon matching without delimiter
}

/// <summary>
/// Application settings persisted to disk in %APPDATA%\AbDoSmartTyper\settings.json.
/// </summary>
public sealed class AppSettings
{
    /// <summary>
    /// Delay between keystrokes in milliseconds.
    /// 0 ms = Immediate character injection via batch SendInput.
    /// 1-5 ms = Ultra-fast typing.
    /// 10-30 ms = Natural fast typing.
    /// 50+ ms = Deliberate paced typing.
    /// </summary>
    public int TypingSpeedMs { get; set; } = 5;

    /// <summary>
    /// Key that activates text expansion (Space by default).
    /// </summary>
    public TriggerActivationKey ActivationKey { get; set; } = TriggerActivationKey.Space;

    /// <summary>
    /// Whether the background engine is currently running.
    /// </summary>
    public bool IsEngineEnabled { get; set; } = true;

    /// <summary>
    /// Whether to start the typing engine automatically when the application launches.
    /// </summary>
    public bool StartEngineOnLaunch { get; set; } = true;

    /// <summary>
    /// Whether to start the application with Windows.
    /// </summary>
    public bool StartWithWindows { get; set; } = false;

    /// <summary>
    /// Whether closing the main window minimizes it to the system tray.
    /// </summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>
    /// Maximum buffer size for tracking keystrokes before delimiter.
    /// </summary>
    public int MaxBufferSize { get; set; } = 64;

    /// <summary>
    /// Whether to play a subtle audio beep when a shortcut is expanded.
    /// </summary>
    public bool PlaySoundOnExpansion { get; set; } = false;

    /// <summary>
    /// Case-sensitive shortcut matching.
    /// </summary>
    public bool CaseSensitive { get; set; } = true;

    /// <summary>
    /// Timestamp of the last successful backup export.
    /// </summary>
    public DateTime? LastBackupDate { get; set; }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            TypingSpeedMs = this.TypingSpeedMs,
            ActivationKey = this.ActivationKey,
            IsEngineEnabled = this.IsEngineEnabled,
            StartEngineOnLaunch = this.StartEngineOnLaunch,
            StartWithWindows = this.StartWithWindows,
            CloseToTray = this.CloseToTray,
            MaxBufferSize = this.MaxBufferSize,
            PlaySoundOnExpansion = this.PlaySoundOnExpansion,
            CaseSensitive = this.CaseSensitive,
            LastBackupDate = this.LastBackupDate
        };
    }
}

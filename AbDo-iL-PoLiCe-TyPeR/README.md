# AbDo iL PoLiCe TyPeR

> **Professional Windows Global Text Expansion & Ultra-Fast Unicode Auto Typing Engine**  
> *Native C# · .NET 10 · WPF · Win32 Low-Level Keyboard Hooks · SendInput API · Windows System Tray*

---

## 🌟 Overview | نظرة عامة

**AbDo iL PoLiCe TyPeR** is a high-performance, lightweight, background-resident Windows desktop application built to deliver instantaneous global text expansion and authentic character-by-character simulated typing across all Windows software.

It works seamlessly in:
- **Web Browsers**: Google Chrome, Microsoft Edge, Mozilla Firefox, Brave, Opera.
- **Messaging Apps**: WhatsApp Desktop, Telegram Desktop, Discord, Slack.
- **Productivity & Office**: Microsoft Word, Excel, PowerPoint, Outlook, Notepad, OneNote.
- **Code & Text Editors**: Visual Studio, VS Code, Notepad++, Sublime Text, JetBrains IDEs.
- Any standard Windows input field or control.

---

## ⚡ Core Engine Features | المميزات الأساسية

1. **Global Keyboard Hook (`WH_KEYBOARD_LL`)**:
   - Monitors keystrokes transparently across the operating system.
   - Converts virtual keycodes + scan codes into active layout Unicode characters (`ToUnicodeEx`), fully supporting Arabic and English seamlessly.
   - **Zero Loop Guarantee**: Injects keystrokes with `dwExtraInfo = 0xABDE8888`. The low-level hook recognizes this token and ignores synthetic keystrokes, completely preventing recursive feedback loops.

2. **Concurrency & Thread Safety (SemaphoreSlim)**:
   - Enforces strict single-operation execution using asynchronous synchronization.
   - Multiple rapid shortcut triggers never interleave or mix characters together.
   - Character ordering and Backspace deletion counts are strictly preserved.

3. **Complete Stop & Instant Cancellation**:
   - The Stop button immediately disables shortcut detection and cancels active typing in flight.
   - Pending queued replacements are automatically aborted without executing.
   - Restarting the engine arms a fresh cancellation context and resumes normal operation instantly.

4. **Deterministic Longest-Match Priority & Word Boundaries**:
   - When multiple shortcuts could match the same sequence (e.g. `ab` and `abc`), the engine deterministically selects the longest match (`abc`).
   - Word boundary verification prevents shortcuts from triggering inside unrelated words (e.g. typing `crab ` will not trigger `ab`).

5. **Ultra-Fast Typing Engine**:
   - Uses native `SendInput` with `KEYEVENTF_UNICODE`.
   - **0 ms Mode**: Instantaneous batch injection with zero artificial latency.
   - **Paced Modes (1 ms - 100 ms)**: Configurable millisecond delays for applications that require gradual typing.
   - **Live Speed Updates**: Dynamically adapts speed settings during ongoing text expansion without dropping keystrokes or UI freezes.
   - **No Clipboard Pasting**: Emits genuine simulated keystrokes, leaving your Windows clipboard completely untouched and private.

6. **Arabic & Multi-Language Support**:
   - Example: Typing `س` followed by `SPACE` automatically erases the trigger and outputs:
     `السلام عليكم ورحمة الله وبركاته`
   - Handles Arabic diacritics, ligatures, numbers, and multi-character triggers.
   - Works regardless of active keyboard layout.

7. **Background Operation & System Tray**:
   - Closes or minimizes to the Windows System Tray.
   - Right-click tray menu: Open Dashboard, Enable/Disable Engine, Exit.
   - Extremely low idle CPU (< 0.1%) and RAM (< 35 MB).
   - Optional automatic launch with Windows (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
   - Idempotent application shutdown avoids crashes during Windows restart or exit.

8. **Windows 11 Fluent UI**:
   - Modern clean white interface with card layouts, rounded corners, and blue accent (`#0F6CBD`).
   - Live RUNNING / STOPPED toggle button.
   - Interactive speed slider and numeric input.
   - Real-time search and filter for shortcuts.
   - Modal dialog for adding and editing shortcuts with collision prevention.

9. **Advanced Shortcut Backup, Export & Restore System**:
   - Saves persistent data safely in `%LOCALAPPDATA%\AbDo iL PoLiCe TyPeR\shortcuts.json` (independent of application install directory).
   - **Export My Shortcuts**: Generates versioned UTF-8 JSON archives (`AbDo-iL-PoLiCe-TyPeR-Backup.json`) preserving Arabic, English, emojis, and multiline replacements.
   - **Import / Restore**: Validates backup integrity and presents two restore workflows:
     - **Merge**: Adds new shortcuts while giving user control to skip or overwrite duplicate triggers.
     - **Full Restore**: Safely replaces current shortcuts after automatically generating a pre-restore safety backup.
   - **Zero Data Loss Guarantee**: Uninstalling or reinstalling allows full restoration of previous shortcuts from exported JSON backups.

---

## 📱 How to Build From an Android Phone (GitHub Actions)
### كيفية البناء والترجمة مباشرة من هاتف أندرويد

Since you are developing this from an Android device, the repository is pre-configured with a complete automated **GitHub Actions CI/CD workflow** (`.github/workflows/build-windows.yml`).

### Steps:
1. **Create a GitHub Repository**:
   - Open [github.com](https://github.com) on your phone browser.
   - Create a new repository named `AbDo-iL-PoLiCe-TyPeR`.

2. **Upload the Code**:
   - Push the repository via Termux or upload this folder directly through GitHub's web interface.

3. **Automated Windows Build**:
   - As soon as the code is pushed, GitHub Actions automatically starts a `windows-latest` virtual runner.
   - It sets up .NET 10, restores dependencies, builds the solution in Release mode, runs all automated xUnit tests, and publishes a self-contained, single-file Windows x64 executable:
     `AbDo iL PoLiCe TyPeR.exe`

4. **Download the Ready-to-Run App**:
   - Go to the **Actions** tab in your GitHub repository.
   - Click on the latest workflow run: **Build, Test & Package (win-x64)**.
   - Under **Artifacts**, download:
     `AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip`
   - Transfer this ZIP to any Windows 10 or Windows 11 PC—no .NET runtime installation required!

---

## 💻 Building Locally on Windows (CLI / Visual Studio)

### Prerequisites:
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows 10 (version 1809+) or Windows 11

### Commands:
```powershell
# 1. Restore and build
dotnet build AbDoSmartTyper.sln -c Release

# 2. Run unit tests
dotnet test tests/AbDoSmartTyper.Tests/AbDoSmartTyper.Tests.csproj -c Release

# 3. Publish standalone self-contained executable
dotnet publish src/AbDoSmartTyper.App/AbDoSmartTyper.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o ./publish/win-x64
```

The resulting `AbDo iL PoLiCe TyPeR.exe` in `./publish/win-x64` is portable and completely standalone.

---

## 🛡️ License & Copyright
Developed with precision for **AbDo iL PoLiCe TyPeR**. All rights reserved.

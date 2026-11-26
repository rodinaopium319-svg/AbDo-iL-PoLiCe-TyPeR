using System.Drawing;
using System.Windows;
using AbDoSmartTyper.App.ViewModels;
using AbDoSmartTyper.App.Views;
using AbDoSmartTyper.Core.Services;
using Forms = System.Windows.Forms;

namespace AbDoSmartTyper.App;

public partial class App : System.Windows.Application
{
    private const string AppMutexName = "AbDo_iL_PoLiCe_TyPeR_SingleInstance_Mutex";
    private const string ShowWindowEventName = "AbDo_iL_PoLiCe_TyPeR_ShowWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private Forms.NotifyIcon? _notifyIcon;
    private SmartTyperEngine? _engine;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private int _isShuttingDown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Enforce single instance: only the first process owns the named mutex.
        _instanceMutex = new Mutex(initiallyOwned: true, AppMutexName, out bool createdNew);
        if (!createdNew)
        {
            // Another instance is already running: ask it to show its main window, then exit.
            try
            {
                using var showEvent = EventWaitHandle.OpenExisting(ShowWindowEventName);
                showEvent.Set();
            }
            catch
            {
                // The running instance may not have created the event yet; nothing more we can do.
            }

            Shutdown();
            return;
        }

        // Named event other instances use to ask this instance to show its window.
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        var listener = new Thread(ListenForShowRequests) { IsBackground = true, Name = "ShowWindowListener" };
        listener.Start();

        // Initialize core engine and view model
        _engine = new SmartTyperEngine();
        _mainViewModel = new MainViewModel(_engine);
        _mainWindow = new MainWindow(_mainViewModel);

        // Setup the system tray icon before any async work so the app is always reachable.
        SetupNotifyIcon();

        // Check if launched with --minimized
        bool startMinimized = e.Args.Any(arg => arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            _mainWindow.Show();
            _mainWindow.Activate();
        }

        try
        {
            await _engine.InitializeAsync().ConfigureAwait(true);
            await _mainViewModel.RefreshShortcutsAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Forms.MessageBox.Show(
                "AbDo iL PoLiCe TyPeR failed to initialize the typing engine:\n" + ex.Message,
                "Initialization Error",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Error);
        }
    }

    private void ListenForShowRequests()
    {
        while (Volatile.Read(ref _isShuttingDown) == 0)
        {
            try
            {
                if (_showWindowEvent == null || !_showWindowEvent.WaitOne())
                {
                    break;
                }
            }
            catch
            {
                break;
            }

            if (Volatile.Read(ref _isShuttingDown) != 0)
            {
                break;
            }

            try
            {
                Dispatcher.Invoke(ShowMainWindow);
            }
            catch
            {
                break;
            }
        }
    }

    private void SetupNotifyIcon()
    {
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "AbDo iL PoLiCe TyPeR - Global Auto Typing Engine"
        };

        // Load the embedded app icon; fall back to the executable icon, then the system icon.
        _notifyIcon.Icon = LoadAppIcon();
        _notifyIcon.Visible = true;

        var contextMenu = new Forms.ContextMenuStrip();

        var openItem = new Forms.ToolStripMenuItem("Open AbDo iL PoLiCe TyPeR", null, (s, e) => ShowMainWindow());
        openItem.Font = new Font(openItem.Font, System.Drawing.FontStyle.Bold);

        var toggleItem = new Forms.ToolStripMenuItem("Toggle Engine (Running/Stopped)", null, (s, e) =>
        {
            if (_mainViewModel != null)
            {
                _mainViewModel.IsEngineRunning = !_mainViewModel.IsEngineRunning;
                UpdateTrayTooltip();
            }
        });

        var exitItem = new Forms.ToolStripMenuItem("Exit Application", null, (s, e) => ExitApplication());

        contextMenu.Items.Add(openItem);
        contextMenu.Items.Add(toggleItem);
        contextMenu.Items.Add(new Forms.ToolStripSeparator());
        contextMenu.Items.Add(exitItem);

        _notifyIcon.ContextMenuStrip = contextMenu;
        _notifyIcon.DoubleClick += (s, e) => ShowMainWindow();

        UpdateTrayTooltip();
    }

    private static Icon LoadAppIcon()
    {
        // 1. Embedded WPF resource (pack URI)
        try
        {
            var iconUri = new Uri("pack://application:,,,/Assets/app-icon.ico", UriKind.Absolute);
            var resourceStream = System.Windows.Application.GetResourceStream(iconUri);
            if (resourceStream != null)
            {
                return new Icon(resourceStream.Stream);
            }
        }
        catch
        {
            // fall through to the next option
        }

        // 2. Icon embedded in the executable itself
        try
        {
            string? exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
            {
                Icon? extracted = Icon.ExtractAssociatedIcon(exe);
                if (extracted != null)
                {
                    return extracted;
                }
            }
        }
        catch
        {
            // fall through to the system default
        }

        return SystemIcons.Application;
    }

    public void ShowMainWindow()
    {
        if (_mainViewModel == null)
        {
            return;
        }

        if (_mainWindow == null)
        {
            _mainWindow = new MainWindow(_mainViewModel);
        }

        try
        {
            if (!_mainWindow.IsVisible)
            {
                _mainWindow.Show();
            }
        }
        catch (InvalidOperationException)
        {
            // The previous window was closed; create a fresh one.
            _mainWindow = new MainWindow(_mainViewModel);
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    public void UpdateTrayTooltip()
    {
        if (_notifyIcon != null && _engine != null)
        {
            string status = _engine.IsRunning ? "RUNNING" : "STOPPED";
            _notifyIcon.Text = $"AbDo iL PoLiCe TyPeR [{status}] - {_engine.CurrentSpeedMs} ms";
        }
    }

    /// <summary>
    /// Idempotent, safe shutdown mechanism that releases all resources exactly once.
    /// </summary>
    public void ExitApplication()
    {
        if (Interlocked.Exchange(ref _isShuttingDown, 1) != 0)
        {
            return;
        }

        try
        {
            // 1. Hide and dispose system tray icon
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }

            // 2. Stop and dispose keyboard hooks and typing operations
            _engine?.Dispose();
            _engine = null;

            // 3. Release the show-window event so the listener thread exits
            if (_showWindowEvent != null)
            {
                try
                {
                    _showWindowEvent.Set();
                }
                catch
                {
                    // Ignore: listener is a background thread and exits with the process
                }
                _showWindowEvent.Dispose();
                _showWindowEvent = null;
            }

            // 4. Release application mutex safely
            if (_instanceMutex != null)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch
                {
                    // Ignore if thread did not own mutex
                }
                _instanceMutex.Dispose();
                _instanceMutex = null;
            }
        }
        finally
        {
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ExitApplication();
        base.OnExit(e);
    }
}

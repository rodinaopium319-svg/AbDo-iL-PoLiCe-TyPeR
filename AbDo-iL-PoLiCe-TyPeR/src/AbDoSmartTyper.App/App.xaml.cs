using System.Drawing;
using System.Reflection;
using System.Windows;
using AbDoSmartTyper.App.ViewModels;
using AbDoSmartTyper.App.Views;
using AbDoSmartTyper.Core.Services;
using Forms = System.Windows.Forms;

namespace AbDoSmartTyper.App;

public partial class App : Application
{
    private const string AppMutexName = "AbDo_iL_PoLiCe_TyPeR_SingleInstance_Mutex";
    private Mutex? _instanceMutex;
    private Forms.NotifyIcon? _notifyIcon;
    private SmartTyperEngine? _engine;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private int _isShuttingDown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Enforce single instance
        _instanceMutex = new Mutex(true, AppMutexName, out bool createdNew);
        if (!createdNew)
        {
            Forms.MessageBox.Show(
                "AbDo iL PoLiCe TyPeR is already running in the background. Check your Windows System Tray.",
                "AbDo iL PoLiCe TyPeR",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Information);
            Shutdown();
            return;
        }

        // Initialize core engine
        _engine = new SmartTyperEngine();
        await _engine.InitializeAsync().ConfigureAwait(true);

        _mainViewModel = new MainViewModel(_engine);
        await _mainViewModel.RefreshShortcutsAsync().ConfigureAwait(true);

        _mainWindow = new MainWindow(_mainViewModel);

        // Setup System Tray Icon
        SetupNotifyIcon();

        // Check if launched with --minimized
        bool startMinimized = e.Args.Any(arg => arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            _mainWindow.Show();
        }
    }

    private void SetupNotifyIcon()
    {
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "AbDo iL PoLiCe TyPeR - Global Auto Typing Engine",
            Visible = true
        };

        // Extract embedded icon or fallback to system icon
        try
        {
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AbDoSmartTyper.App.Assets.app-icon.ico");
            if (stream != null)
            {
                _notifyIcon.Icon = new Icon(stream);
            }
            else
            {
                _notifyIcon.Icon = SystemIcons.Application;
            }
        }
        catch
        {
            _notifyIcon.Icon = SystemIcons.Application;
        }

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

    public void ShowMainWindow()
    {
        if (_mainWindow != null)
        {
            if (!_mainWindow.IsVisible)
            {
                _mainWindow.Show();
            }

            if (_mainWindow.WindowState == WindowState.Minimized)
            {
                _mainWindow.WindowState = WindowState.Normal;
            }

            _mainWindow.Activate();
            _mainWindow.Focus();
        }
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

            // 3. Release application mutex safely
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

using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Soulpad.ViewModels;

namespace Soulpad.Views;

public partial class MainWindow : Window
{
    private bool _forceClose;
    private GridLength _savedSidebarWidth = new(220);

    public MainWindow()
    {
        InitializeComponent();

        SetupWindowControls("MinimizeButton", "MaximizeButton", "CloseButton");
        SetupWindowControls("MinimizeButtonLocked", "MaximizeButtonLocked", "CloseButtonLocked");

        SetupTitleBarDrag("TitleBarBg");
        SetupTitleBarDrag("TitleBarBgLocked");

        var rootPanel = this.FindControl<Panel>("RootPanel");
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty && rootPanel != null && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                rootPanel.Margin = WindowState == WindowState.Maximized ? new Thickness(6) : new Thickness(0);
        };
    }

    protected override void OnDataContextChanged(System.EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is MainWindowViewModel vm)
        {
            vm.CancelClose += () => _forceClose = false;
            vm.ForceClose += () =>
            {
                _forceClose = true;
                Close();
            };

            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainWindowViewModel.RequiresReauth) && vm.RequiresReauth)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        var input = this.FindControl<TextBox>("PrivacyPasswordInput");
                        input?.Focus();
                    }, DispatcherPriority.Loaded);
                }

                if (args.PropertyName == nameof(MainWindowViewModel.IsSidebarVisible))
                {
                    UpdateSidebarColumns(vm.IsSidebarVisible);
                }
            };
        }

        var privacyInput = this.FindControl<TextBox>("PrivacyPasswordInput");
        if (privacyInput != null)
            privacyInput.KeyDown += OnPrivacyPasswordKeyDown;

        var privacyOverlayBg = this.FindControl<Border>("PrivacyOverlayBg");
        if (privacyOverlayBg != null && privacyInput != null)
        {
            privacyOverlayBg.PointerPressed += (_, e) =>
            {
                privacyInput.Focus();
                e.Handled = true;
            };
        }
    }

    private void OnPrivacyPasswordKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainWindowViewModel vm)
        {
            if (vm.VerifyPrivacyPasswordCommand.CanExecute(null))
                vm.VerifyPrivacyPasswordCommand.Execute(null);
            e.Handled = true;
        }
    }

    protected override void OnOpened(System.EventArgs e)
    {
        base.OnOpened(e);

        Activated += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                vm.IsWindowActive = true;
        };

        Deactivated += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                vm.IsWindowActive = false;
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (DataContext is MainWindowViewModel vm)
        {
            vm.ResetInactivityTimer();

            // Escape closes Calendar or Settings overlays
            if (e.Key == Key.Escape)
            {
                if (vm.Calendar.IsVisible)
                {
                    vm.Calendar.IsVisible = false;
                    e.Handled = true;
                    return;
                }
                if (vm.Settings.IsVisible)
                {
                    vm.Settings.IsVisible = false;
                    e.Handled = true;
                    return;
                }
            }

            var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);

            // Ignore keyboard shortcuts while locked or privacy overlay is showing
            if (ctrl && (vm.IsLocked || vm.ShowPrivacyOverlay))
            {
                e.Handled = true;
                return;
            }

            if (ctrl && e.Key == Key.S)
            {
                if (vm.Editor.IsDirty && vm.Editor.HasEntry)
                    vm.SaveEntryCommand.Execute(null);
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.N)
            {
                vm.NewEntryCommand.Execute(null);
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.K)
            {
                vm.OpenCalendarCommand.Execute(null);
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.J)
            {
                vm.ToggleZenModeCommand.Execute(null);
                e.Handled = true;
            }
            else if (ctrl && e.Key == Key.L)
            {
                if (!vm.IsLocked && !vm.ShowPrivacyOverlay)
                    vm.Lock();
                e.Handled = true;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        (DataContext as MainWindowViewModel)?.ResetInactivityTimer();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        (DataContext as MainWindowViewModel)?.ResetInactivityTimer();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (_forceClose) return;

        if (DataContext is MainWindowViewModel vm && vm.Editor.IsDirty && vm.Editor.HasEntry)
        {
            e.Cancel = true;
            vm.HandleWindowClosing();
        }
    }

    private void UpdateSidebarColumns(bool visible)
    {
        var grid = this.FindControl<Grid>("ContentGrid");
        if (grid == null) return;

        if (visible)
        {
            grid.ColumnDefinitions[0].Width = _savedSidebarWidth;
            grid.ColumnDefinitions[1].Width = GridLength.Auto;
        }
        else
        {
            _savedSidebarWidth = grid.ColumnDefinitions[0].Width;
            grid.ColumnDefinitions[0].Width = new GridLength(0);
            grid.ColumnDefinitions[1].Width = new GridLength(0);
        }
    }

    private void SetupWindowControls(string minimizeName, string maximizeName, string closeName)
    {
        var minimize = this.FindControl<Button>(minimizeName);
        var maximize = this.FindControl<Button>(maximizeName);
        var close = this.FindControl<Button>(closeName);

        if (minimize != null)
            minimize.Click += (_, _) => WindowState = WindowState.Minimized;

        if (maximize != null)
            maximize.Click += (_, _) =>
                WindowState = WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;

        if (close != null)
            close.Click += (_, _) => Close();
    }

    private void SetupTitleBarDrag(string borderName)
    {
        var border = this.FindControl<Border>(borderName);
        if (border == null) return;

        border.PointerPressed += (_, e) =>
        {
            var point = e.GetCurrentPoint(border);
            if (!point.Properties.IsLeftButtonPressed) return;

            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
                return;
            }

            BeginMoveDrag(e);
        };
    }
}

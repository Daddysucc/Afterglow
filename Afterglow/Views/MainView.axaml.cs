using Afterglow.Framework;
using Afterglow.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Afterglow.Views;

public partial class MainView : Window<MainViewModel>
{
    public MainView()
    {
        InitializeComponent();
        MicaBackdrop.Apply(this);
    }

    // (Windows 11 doesn't round the corners of a window without a title bar by itself)
    protected override void OnOpened(System.EventArgs args)
    {
        base.OnOpened(args);
        Afterglow.PlatformInterop.WindowCorners.Round(TryGetPlatformHandle()?.Handle ?? 0);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // Let the dashboard skip refreshing its visuals while the window can't be seen
        if (
            (change.Property == IsVisibleProperty || change.Property == WindowStateProperty)
            && base.DataContext is MainViewModel mainViewModel
        )
        {
            mainViewModel.Dashboard.IsDashboardVisible =
                IsVisible && WindowState != WindowState.Minimized;
        }
    }

    private void Window_OnClosing(object? sender, WindowClosingEventArgs args)
    {
        // When the user tries to close the window, hide it to the tray instead
        if (args.CloseReason == WindowCloseReason.WindowClosing)
        {
            args.Cancel = true;
            App.HideMainWindow();
        }
    }

    private void HeaderBorder_OnPointerPressed(object? sender, PointerPressedEventArgs args) =>
        BeginMoveDrag(args);

    private void HideButton_OnClick(object sender, RoutedEventArgs args) => App.HideMainWindow();
}

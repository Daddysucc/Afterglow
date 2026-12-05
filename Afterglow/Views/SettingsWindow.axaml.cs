using Afterglow.Framework;
using Afterglow.ViewModels.Dialogs;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Afterglow.Views;

/// <summary>
/// The settings, in a window of their own (apart from the dashboard), which keeps its size as the
/// pages change: only a page's content scrolls.
/// </summary>
public partial class SettingsWindow : Window<SettingsViewModel>
{
    public SettingsWindow()
    {
        InitializeComponent();
        MicaBackdrop.Apply(this);
    }

    // (Windows 11 doesn't round the corners of a window without a title bar by itself)
    protected override void OnOpened(System.EventArgs args)
    {
        base.OnOpened(args);
        Afterglow.PlatformInterop.WindowCorners.Round(TryGetPlatformHandle()?.Handle ?? 0);
        FitToScreen();
    }

    // A size remembered on a bigger screen (or at a smaller scale) is cut down to fit the screen
    // it opens on, and the window centered on it again, so that its title bar is never out of reach
    private void FitToScreen()
    {
        if (Screens.ScreenFromWindow(this) is not { } screen)
            return;

        var area = screen.WorkingArea;
        var scaling = screen.Scaling;
        var maxWidth = area.Width / scaling;
        var maxHeight = area.Height / scaling;

        if (Width <= maxWidth && Height <= maxHeight)
            return;

        Width = System.Math.Min(Width, maxWidth);
        Height = System.Math.Min(Height, maxHeight);
        Position = new Avalonia.PixelPoint(
            area.X + (int)((area.Width - Width * scaling) / 2),
            area.Y + (int)((area.Height - Height * scaling) / 2)
        );
    }

    protected override void OnClosing(WindowClosingEventArgs args)
    {
        // Closed by Windows rather than by the close button (e.g. Alt+F4): the settings are applied
        // live, so closing them is the same as the close button, which also saves them
        if (base.DataContext is SettingsViewModel { IsClosed: false } settings)
            settings.BackCommand.Execute(null);

        base.OnClosing(args);
    }

    private void HeaderBorder_OnPointerPressed(object? sender, PointerPressedEventArgs args)
    {
        if (args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(args);
    }

    private void HeaderBorder_OnDoubleTapped(object? sender, TappedEventArgs args) =>
        WindowState =
            WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void MinimizeButton_OnClick(object? sender, RoutedEventArgs args) =>
        WindowState = WindowState.Minimized;
}

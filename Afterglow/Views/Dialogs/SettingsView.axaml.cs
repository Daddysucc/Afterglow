using Afterglow.Framework;
using Afterglow.ViewModels.Dialogs;
using Avalonia.Controls;

namespace Afterglow.Views.Dialogs;

public partial class SettingsView : UserControl<SettingsViewModel>
{
    public SettingsView()
    {
        InitializeComponent();

        // The pages share one scroll area, so another page would otherwise open as far down as
        // the last one was scrolled (with its top out of sight)
        TabContentControl.PropertyChanged += (_, args) =>
        {
            if (args.Property == ContentControl.ContentProperty)
                TabScrollViewer.Offset = default;
        };
    }
}

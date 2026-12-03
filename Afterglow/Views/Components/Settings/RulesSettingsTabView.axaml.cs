using System;
using System.Linq;
using Afterglow.Framework;
using Afterglow.Models;
using Afterglow.ViewModels.Components.Settings;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PowerKit.Extensions;

namespace Afterglow.Views.Components.Settings;

public partial class RulesSettingsTabView : UserControl<RulesSettingsTabViewModel>, IDisposable
{
    private IDisposable? _eventSubscription;
    private bool _isSyncingSelection;

    public RulesSettingsTabView() => InitializeComponent();

    private void SyncSelectedApplications()
    {
        if (_isSyncingSelection)
            return;

        _isSyncingSelection = true;
        try
        {
            WhitelistedApplicationsListBox.SelectedItems = new AvaloniaList<object>(
                DataContext.WhitelistedApplications ?? []
            );
        }
        finally
        {
            _isSyncingSelection = false;
        }
    }

    private void UserControl_OnLoaded(object? sender, RoutedEventArgs args)
    {
        DataContext.RefreshApplicationsCommand.ExecuteIfCan(null);

        // This hack is required to avoid having to use an ObservableCollection<T> on the view model
        _eventSubscription = PowerKit.Disposable.Merge(
            DataContext.WatchProperty(
                o => o.WhitelistedApplications,
                _ => SyncSelectedApplications(),
                true
            ),
            DataContext.WatchProperty(o => o.Applications, _ => SyncSelectedApplications())
        );
    }

    private void UserControl_OnUnloaded(object? sender, RoutedEventArgs args)
    {
        _eventSubscription?.Dispose();
        _eventSubscription = null;
    }

    // This hack is required to avoid having to use an ObservableCollection<T> on the view model
    private void WhitelistedApplicationsListBox_OnSelectionChanged(
        object? sender,
        SelectionChangedEventArgs args
    )
    {
        if (_isSyncingSelection)
            return;

        var applications = WhitelistedApplicationsListBox
            .SelectedItems?.Cast<ExternalApplication>()
            .ToArray();

        // Don't update the view model if the list hasn't changed.
        // This is important to avoid potential infinite loops.
        if (
            applications is not null
            && DataContext.WhitelistedApplications is not null
            && applications.SequenceEqual(DataContext.WhitelistedApplications)
        )
        {
            return;
        }

        DataContext.WhitelistedApplications = applications;
    }

    public void Dispose()
    {
        _eventSubscription?.Dispose();
        _eventSubscription = null;
    }
}

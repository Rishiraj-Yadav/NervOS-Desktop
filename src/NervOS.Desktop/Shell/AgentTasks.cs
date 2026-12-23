using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using Row = NervOS.Desktop.Shell.WritingViewModel.AgentRow;

namespace NervOS.Desktop.Shell;

public partial class MainWindow
{
    private void SizeManager(object sender, SizeChangedEventArgs e)
    {
        var wide = e.NewSize.Width >= 690;
        Resources["ResourceColumn"] = wide ? new GridLength(.65, GridUnitType.Star) : new GridLength(0);
        Resources["ResourceVisibility"] = wide ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenManager(object sender, RoutedEventArgs e) => SwitchPanel(ManagerPanel);

    private void RefreshManager()
    {
        if (ManagerPanel == null || ProfilePanel == null) return;
        if (ManagerPanel.IsVisible) ManagerRows.ItemsSource = Writing.Managed().ToArray();
        if (ProfilePanel.IsVisible && ProfilePanel.DataContext is Row row)
        {
            var active = Writing.ResolveAgent(row.Id);
            if (active == null) SwitchPanel(ManagerPanel);
            else ProfilePanel.DataContext = active;
        }
    }

    private Row? LiveRow(object sender) => sender is FrameworkElement { DataContext: Row row }
        ? Writing.ResolveAgent(row.Id) : null;

    private void OpenProfile(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) ShowProfile(row);
    }

    private TabItem? profileTab;
    private StackPanel? profileSource;
    private string? profileSearch;
    private double profileOffset;

    private void ShowProfile(Row row, string? search = null)
    {
        if (!ProfilePanel.IsVisible)
        {
            profileTab = Tabs.SelectedItem as TabItem;
            profileSource = new[] { DirectoryPanel, ManagerPanel, TaskPanel, OrganizerPanel, MonitorPanel, StepsPanel, CompanionPanel, ExternalPanel, ChatPanel, ToolPanel }
                .FirstOrDefault(v => v.Visibility == Visibility.Visible) ?? DirectoryPanel;
            profileOffset = Page.VerticalOffset;
            profileSearch = search;
            ProfileBack.Content = search != null ? "← Back to search" :
                profileSource == ManagerPanel ? "← Task Manager" : "← My Agents";
        }
        ProfilePanel.DataContext = row;
        SwitchPanel(ProfilePanel);
        ProfileSection(ProfileTabs.Children[0], new());
        Dispatcher.InvokeAsync(() => { if (ProfilePanel.IsVisible) ProfileBack.Focus(); },
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ReturnFromProfile(object sender, RoutedEventArgs e)
    {
        var id = (ProfilePanel.DataContext as Row)?.Id;
        var source = profileSource ?? DirectoryPanel;
        SwitchPanel(source);
        if (profileTab != null) profileTab.IsSelected = true;
        if ((source == TaskPanel || source == ChatPanel) && MyAgents.IsSelected) Writing.Navigate(true);
        Dispatcher.InvokeAsync(() =>
        {
            if (!source.IsVisible && profileSearch == null) return;
            if (profileSearch != null)
            {
                SearchBox.Focus();
                SearchBox.Text = profileSearch;
                SearchBox.SelectAll();
            }
            else if (id == AgentKeys.Organizer && source == DirectoryPanel) OrganizerProfile.Focus();
            else
            {
                var list = source == ManagerPanel ? ManagerRows : Cards;
                var item = list.Items.OfType<Row>().FirstOrDefault(r => r.Id == id);
                list.UpdateLayout();
                if (item != null && list.ItemContainerGenerator.ContainerFromItem(item) is DependencyObject container)
                    FocusProfileButton(container);
            }
            Page.ScrollToVerticalOffset(profileOffset);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static bool FocusProfileButton(DependencyObject root)
    {
        if (root is Button { Tag: "Profile" } button) return button.Focus();
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FocusProfileButton(VisualTreeHelper.GetChild(root, i))) return true;
        return false;
    }

    private void ProfileSection(object sender, RoutedEventArgs e)
    {
        var tab = (RadioButton)sender;
        tab.IsChecked = true;
        for (int i = 0; i < Sections.Children.Count; i++)
            Sections.Children[i].Visibility = tab.Tag as string == i.ToString() ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AgentContext(object sender, MouseButtonEventArgs e) => AgentMenu(sender, e);
    private void RowKeys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) AgentMenu(sender, e);
    }

    private void AgentMenu(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var target = (FrameworkElement)sender;
        if (LiveRow(target) is not { } row) return;
        var menu = new ContextMenu
        {
            PlacementTarget = target,
            Resources = Resources,
            Placement = e is MouseButtonEventArgs ? System.Windows.Controls.Primitives.PlacementMode.MousePoint :
                System.Windows.Controls.Primitives.PlacementMode.Bottom,
            Foreground = (Brush)Resources["Ink"],
            Background = (Brush)Resources["Surface"]
        };
        void Item(string label, Action? action, string? reason = null)
        {
            var item = new MenuItem
            {
                Header = reason == null ? label : $"{label}   ·   {reason}",
                Style = (Style)Resources["ActionItem"],
                IsEnabled = reason == null && action != null,
                ToolTip = reason,
                Opacity = reason == null ? 1 : .7
            };
            ToolTipService.SetShowOnDisabled(item, true);
            item.Click += (_, _) =>
            {
                if (reason != null || Writing.ResolveAgent(row.Id) is not { } fresh ||
                    fresh.Registration.Identity.Version != row.Registration.Identity.Version) return;
                row = fresh;
                action?.Invoke();
            };
            menu.Items.Add(item);
        }
        var taskId = row.Current?.Id;
        var outputId = row.Outputs.FirstOrDefault()?.Id;
        if (!ProfilePanel.IsVisible) Item("Agent profile", () => ShowProfile(row));
        Item(row.RunLabel, () => RunManaged(row));
        Item("Open chat", () => OpenChat(row), row.Registration.Unavailable(AgentAction.Chat));
        Item("View current task", () => ViewCurrent(row), row.Snapshot.CannotInspect);
        Item("Cancel task", () => { if (taskId is Guid id && row.Tasks.Any(t => t.Id == id && t.CanCancel)) _ = Writing.CancelAsync(id); }, row.Connected && !row.Registration.Identity.SupportsCancel ? "Unsupported by this app" : row.Snapshot.CannotCancel);
        Item("Disable automation", null, row.Registration.Unavailable(AgentAction.Automation));
        if (row.Registration.Unavailable(AgentAction.Queue) == null)
        {
            Item(row.PauseLabel, () => Writing.TogglePause(row));
            Item(row.GameMode ? "Turn off gaming pause" : "Pause for gaming", () => Writing.ToggleGaming(row));
        }
        Item("View activity", () => ActivityFor(row));
        Item("Open output folder", () =>
        {
            if (!Writing.ShowExport(row)) MessageBox.Show(this, "The last export is unavailable. Export a result again to choose a new location.", "NervOS");
        }, Writing.HasExport(row) ? null : "No export this session");
        if (outputId is Guid resultId) Item("Open latest result", () => _ = ActivateResultAsync(resultId));
        if (row.Connected) Item(row.Offline ? "Forget connection" : "Disconnect", () => DisconnectApp(this, new()));
        else Item("Manage permissions", () => PermissionsFor(row));
        Item("Edit configuration", () => Configure(row, false), row.Registration.Unavailable(AgentAction.Edit));
        if (row.Custom) Item(row.Toggle, () => ToggleManaged(row));
        Item("Duplicate agent", () => Configure(row, true), row.Registration.Unavailable(AgentAction.Duplicate));
        if (row.Custom) Item("Export package…", () => ShowPackageExport(row));
        Item("Remove agent", () => ToggleManaged(row, true), row.Registration.Unavailable(AgentAction.Remove));
        target.ContextMenu = menu;
        menu.Closed += (_, _) => target.ClearValue(ContextMenuProperty);
        menu.IsOpen = true;
    }

    private void ProfileChat(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) OpenChat(row);
    }

    private void OpenChat(Row row)
    {
        if (row.Card == null || !row.CanChat || !CanSwitch()) return;
        Writing.Current = row.Card.Choice;
        SwitchPanel(ChatPanel);
        Writing.Navigate(true);
        ChatInput.Focus();
    }

    private async void SendMessage(object sender, RoutedEventArgs e) => await Writing.SendChatAsync();

    private void RunManaged(Row row)
    {
        if (row.Connected) OpenCompanion(this, new());
        else if (row.Approval) ShowCenter(this, new());
        else if (row.Step) ShowSteps(this, new());
        else if (row.Card == null) OpenOrganizer(this, new());
        else ActivateCard(row.Card);
    }

    private void ProfileRun(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) RunManaged(row);
    }
    private void ProfileConfig(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) Configure(row, false);
    }
    private void ProfileActivity(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) ActivityFor(row);
    }
    private void ProfileToggle(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) ToggleManaged(row);
    }
    private void ProfileTools(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is { } row) PermissionsFor(row);
    }
    private async void ProfileResult(object sender, RoutedEventArgs e) =>
        await ActivateResultAsync(((Entry)((Button)sender).DataContext).Id);

    private void Configure(Row row, bool copy)
    {
        if (row.Card == null) { OpenOrganizer(this, new()); return; }
        if (!copy && !row.Custom) return;
        if (!CanSwitch()) return;
        Writing.Current = row.Card.Choice;
        StartWriting(this, new());
        Writing.Edit(false, copy);
    }

    private void ToggleManaged(Row row, bool remove = false)
    {
        if (row.Card == null || !CanSwitch()) return;
        Writing.Current = row.Card.Choice;
        if (remove) RemoveProfile(this, new());
        else ToggleProfile(this, new());
    }

    private void PermissionsFor(Row row)
    {
        if (row.Card == null) { OpenOrganizer(this, new()); return; }
        if (!ProfilePanel.IsVisible) ShowProfile(row);
        Writing.OpenTools(row.Card.Choice);
        SwitchPanel(ToolPanel);
        ToolPicker.Focus();
    }

    private void ActivityFor(Row row)
    {
        if (row.Connected) { ShowActivity(this, new()); Writing.FilterConnected(row.Id); return; }
        if (row.Card == null) { ShowCenter(this, new()); return; }
        ShowActivity(this, new());
        Writing.FilterAgent(row.Card.Choice);
    }

    private async void InspectLast(object sender, RoutedEventArgs e)
    {
        if (LiveRow(sender) is not { Latest: { } entry } row) return;
        ActivityFor(row);
        await Writing.InspectAsync(entry);
    }

    private async void ViewCurrent(Row row)
    {
        if (row.Current != null)
        {
            ActivityFor(row);
            Writing.StageFilter = "Active";
            await Writing.InspectAsync(row.Current);
        }
        else if (row.Approval) ShowCenter(this, new());
        else if (row.Step) ShowSteps(this, new());
    }
}

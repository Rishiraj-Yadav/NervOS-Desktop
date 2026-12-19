using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using NervOS.Application.Ports;

namespace NervOS.Desktop.Shell;

public partial class MainWindow
{
    private bool expanded;
    private T Part<T>(string name) where T : FrameworkElement => (T)Tabs.Template.FindName(name, Tabs);
    private ScrollViewer Page => Part<ScrollViewer>("Page");
    private TextBox SearchBox => Part<TextBox>("Query");
    private ListBox Hits => Part<ListBox>("Hits");
    private System.Windows.Controls.Primitives.Popup Matches => Part<System.Windows.Controls.Primitives.Popup>("Matches");

    private void ExpandRail(object sender, RoutedEventArgs e)
    {
        expanded = !expanded;
        LayoutShell();
    }
    private void ResizeShell(object sender, SizeChangedEventArgs e) => LayoutShell();
    private void LayoutShell()
    {
        var width = IsLoaded && Content == Tabs ? ActualWidth : Tabs.ActualWidth;
        bool small = width < 900;
        if (!small) expanded = false;
        bool rail = small && !expanded;
        Tabs.Tag = rail ? "Rail" : "";
        Part<Border>("Side").Width = rail ? 60 : width >= 1120 ? 208 : 168;
        Part<TextBlock>("Brand").Visibility = rail ? Visibility.Collapsed : Visibility.Visible;
        Part<Button>("Expand").Visibility = small ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void ShellKeys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (Home.IsKeyboardFocused && SampleButton.IsVisible) e.Handled = SampleButton.Focus();
            if (Settings.IsKeyboardFocused) e.Handled = ThemeButton.Focus();
        }
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
    }

    private void SearchFocus(object sender, KeyboardFocusChangedEventArgs e) => FindMatches();
    private void Searching(object sender, TextChangedEventArgs e) => FindMatches();
    private void FindMatches()
    {
        if (string.IsNullOrWhiteSpace(SearchBox.Text)) { Matches.IsOpen = false; return; }
        Hits.ItemsSource = Writing.Search(SearchBox.Text).ToArray();
        Hits.SelectedIndex = 0;
        Part<TextBlock>("NoHits").Visibility = Hits.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Matches.IsOpen = true;
    }

    private void SearchKeys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab) { Matches.IsOpen = false; return; }
        if (e.Key == Key.Escape) { SearchBox.Clear(); SearchBox.Focus(); }
        else if (e.Key == Key.Enter && Matches.IsOpen) OpenHit();
        else if (e.Key is Key.Up or Key.Down && Hits.Items.Count > 0)
        {
            Hits.SelectedIndex = Math.Clamp(Hits.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Hits.Items.Count - 1);
            Hits.ScrollIntoView(Hits.SelectedItem);
        }
        else return;
        e.Handled = true;
    }
    private void ChooseHit(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Hits, e.OriginalSource as DependencyObject) is ListBoxItem) OpenHit();
    }
    private async void OpenHit()
    {
        if (Hits.SelectedItem is not WritingViewModel.Match hit) return;
        SearchBox.Clear();
        if (hit.Result is Entry result) await ActivateResultAsync(result.Id);
        else if (hit.Agent != null) ShowAgent(hit.Agent);
    }

    private double directoryOffset;
    private void SwitchPanel(StackPanel panel)
    {
        if (panel == DetailPanel && MyAgents.IsSelected && TaskPanel.IsVisible) Writing.Navigate(false);
        if (MyAgents.IsSelected && DirectoryPanel.IsVisible) directoryOffset = Page.VerticalOffset;
        foreach (var view in new[] { DirectoryPanel, DetailPanel, TaskPanel })
            view.Visibility = view == panel ? Visibility.Visible : Visibility.Collapsed;
        MyAgents.IsSelected = true;
        if (Tabs.IsLoaded) Dispatcher.InvokeAsync(() =>
        {
            if (MyAgents.IsSelected && panel.IsVisible) Page.ScrollToVerticalOffset(panel == DirectoryPanel ? directoryOffset : 0);
        }, DispatcherPriority.Loaded);
    }
    private void DirectoryBack(object sender, RoutedEventArgs e)
    {
        Writing.Navigate(false);
        SwitchPanel(DirectoryPanel);
        RefreshCards();
    }
    private void ShowAgent(WritingViewModel.Choice agent)
    {
        DetailPanel.DataContext = Writing.Describe(agent);
        SwitchPanel(DetailPanel);
    }
    private void CardDetails(object sender, RoutedEventArgs e) => ShowAgent(((WritingViewModel.Card)((Button)sender).DataContext).Choice);
    private void SizeCards(object sender, SizeChangedEventArgs e) => Cards.Tag = Math.Clamp((int)(e.NewSize.Width / 276), 1, 3);
    private void FilterCards(object sender, RoutedEventArgs e) => RefreshCards();
    private void ClearCards(object sender, RoutedEventArgs e)
    {
        AgentState.SelectedIndex = AgentKind.SelectedIndex = 0;
        AgentQuery.Clear();
    }
    private void RefreshCards()
    {
        if (Cards == null) return;
        Cards.ItemsSource = Writing.Cards(AgentQuery.Text, AgentKind.SelectedIndex, AgentState.SelectedIndex).ToArray();
        NoCards.Visibility = Cards.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (DetailPanel?.DataContext is WritingViewModel.Card detail)
        {
            var choice = Writing.Choices.FirstOrDefault(c => c.Agent?.Id == detail.Choice.Agent?.Id && c.Template == detail.Choice.Template);
            if (choice != null) DetailPanel.DataContext = Writing.Describe(choice);
        }
    }
    private void CardHistory(object sender, RoutedEventArgs e)
    {
        var card = (WritingViewModel.Card)((Button)sender).DataContext;
        ShowActivity(sender, e);
        Writing.FilterAgent(card.Choice);
    }
    private void RunCard(WritingViewModel.Card card)
    {
        if (!CanSwitch()) return;
        Writing.Current = card.Choice;
        StartWriting(this, new());
    }
    private async void CardAction(object sender, RoutedEventArgs e)
    {
        var card = (WritingViewModel.Card)((Button)sender).DataContext;
        if (card.Available) RunCard(card);
        else if (card.Disabled)
        {
            if (!CanSwitch()) return;
            Writing.Current = card.Choice;
            await Writing.UpdateProfileAsync(false);
        }
        else
        {
            if (card.Model == null && Writing.Targets.Any(t => t.Local)) RunCard(card);
            else OpenSetup(Writing.LocalOnly || card.Model?.Local == true);
        }
    }
    private void MoreActions(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var card = (WritingViewModel.Card)button.DataContext;
        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Background = (System.Windows.Media.Brush)Resources["Surface"],
            Foreground = (System.Windows.Media.Brush)Resources["Ink"],
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom
        };
        menu.Resources = Resources;
        void Item(string title, Action action)
        {
            var item = new MenuItem { Header = title, Style = (Style)Resources["ActionItem"] };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        void Manage(Action action)
        {
            if (!CanSwitch()) return;
            Writing.Current = card.Choice;
            action();
        }
        Item("Details", () => ShowAgent(card.Choice));
        if (!card.Disabled) Item("Run task", () => RunCard(card));
        Item("Duplicate", () => Manage(() => { StartWriting(button, e); Writing.Edit(false, true); }));
        if (card.Choice.Agent != null)
        {
            Item("Edit", () => Manage(() => { StartWriting(button, e); Writing.Edit(false, false); }));
            Item(card.Disabled ? "Enable" : "Disable", () => Manage(() => ToggleProfile(button, e)));
            Item("Remove", () => Manage(() => RemoveProfile(button, e)));
        }
        menu.IsOpen = true;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NervOS.Application.Ports;
using NervOS.Core.Settings;

namespace NervOS.Desktop.Shell;

public partial class MainWindow : Window
{
    private readonly ShellViewModel model;

    public MainWindow(ShellViewModel model, IResourceMonitor? monitor = null)
    {
        this.model = model;
        DataContext = model;
        InitializeComponent();
        InitializeMonitor(monitor);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        ApplyTheme(SystemParameters.HighContrast);
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.Theme)) ApplyTheme(SystemParameters.HighContrast);
        };
        SystemParameters.StaticPropertyChanged += SystemSettingsChanged;
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= SystemSettingsChanged;
        Loaded += (_, _) => Home.Focus();
        Writing.PropertyChanged += RefreshDirectory;
        Closed += (_, _) => { Writing.PropertyChanged -= RefreshDirectory; Writing.Detach(); };
        RefreshCards();
    }

    private void RefreshDirectory(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != null) return;
        if (MyAgents.IsSelected && !TaskPanel.IsVisible) RefreshCards();
        LayoutReader();
        ResumeActivation();
    }

    private void SystemSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.InvokeAsync(() => ApplyTheme(SystemParameters.HighContrast));
    }

    internal void ApplyTheme(bool highContrast)
    {
        bool dark = model.Theme == Theme.Dark;
        void Set(string key, string light, string night, Brush contrast)
        {
            Resources[key] = highContrast ? contrast :
                new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
        }

        Set("LightPreview", "#FFFFFF", "#FFFFFF", SystemColors.WindowBrush);
        Set("DarkPreview", "#201F35", "#201F35", SystemColors.WindowBrush);
        Set("LightInk", "#12132F", "#12132F", SystemColors.WindowTextBrush);
        Set("DarkInk", "#F6F5FF", "#F6F5FF", SystemColors.WindowTextBrush);
        Set("LightLink", "#6034DA", "#6034DA", SystemColors.HighlightBrush);
        Set("DarkLink", "#B9A2FF", "#B9A2FF", SystemColors.HighlightBrush);
        Set("Canvas", "#F8F8FE", "#111120", SystemColors.WindowBrush);
        Set("Sidebar", "#F1EFFF", "#19182C", SystemColors.WindowBrush);
        Set("Surface", "#FFFFFF", "#201F35", SystemColors.WindowBrush);
        Set("Hover", "#F4F0FF", "#2B2846", SystemColors.ControlBrush);
        Set("Line", "#DEDCF3", "#413E60", SystemColors.WindowTextBrush);
        Set("Edge", "#777594", "#9491B6", SystemColors.WindowTextBrush);
        Set("Ink", "#12132F", "#F6F5FF", SystemColors.WindowTextBrush);
        Set("Muted", "#505270", "#C3C1DA", SystemColors.WindowTextBrush);
        Set("Link", "#5B32D6", "#BEA9FF", SystemColors.WindowTextBrush);
        Set("Accent", "#6034DA", "#B9A2FF", SystemColors.HighlightBrush);
        Set("OnAccent", "#FFFFFF", "#17112B", SystemColors.HighlightTextBrush);
        Set("Tint", "#E8DFFF", "#382B60", SystemColors.ControlBrush);
        Set("Success", "#DDF9EF", "#123C33", SystemColors.WindowBrush);
        Set("SuccessText", "#08634D", "#86E7C3", SystemColors.WindowTextBrush);
        Set("Waiting", "#FFF0DE", "#452B19", SystemColors.WindowBrush);
        Set("WaitingText", "#874009", "#FFC68D", SystemColors.WindowTextBrush);
        Set("Attention", "#FFF7CC", "#403816", SystemColors.WindowBrush);
        Set("AttentionText", "#705700", "#FFE487", SystemColors.WindowTextBrush);
        Set("Failure", "#FEE8EC", "#451F30", SystemColors.WindowBrush);
        Set("FailureText", "#A51D40", "#FFA8BC", SystemColors.WindowTextBrush);
        Resources[SystemColors.WindowBrushKey] = Resources["Surface"];
        Resources[SystemColors.WindowTextBrushKey] = Resources["Ink"];
        Resources[SystemColors.ControlBrushKey] = Resources["Sidebar"];
        Resources[SystemColors.ControlTextBrushKey] = Resources["Ink"];
        Resources[SystemColors.HighlightBrushKey] = Resources["Accent"];
        Resources[SystemColors.HighlightTextBrushKey] = Resources["OnAccent"];
        Resources[SystemColors.GrayTextBrushKey] = Resources["Muted"];
        ThemeTray();
    }

    internal void Restore()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private WritingViewModel Writing => model.Writing;

    private void Navigate(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != sender || MyAgents == null) return;
        activationVersion++;
        pendingResult = null;
        ApiKey?.Clear();
        PairCode?.Clear();
        if (Plugins != null && e.RemovedItems.Contains(Plugins)) Writing.ClearMail(true);
        if (!MyAgents.IsSelected && CompanionPanel?.Visibility == Visibility.Visible) Writing.EditAppText();
        if (MyAgents.IsSelected) RefreshCards();
        Writing.Navigate(MyAgents.IsSelected && (TaskPanel?.Visibility == Visibility.Visible || ChatPanel?.Visibility == Visibility.Visible));
        if (Tabs?.IsLoaded == true) Page.ScrollToTop();
    }

    private void StartWriting(object sender, RoutedEventArgs e)
    {
        SwitchPanel(TaskPanel);
        Writing.Navigate(true);
    }
    private void ShowActivity(object sender, RoutedEventArgs e)
    {
        Writing.AgentFilter = Writing.AgentFilters[0];
        Writing.StageFilter = Writing.StageFilters[0];
        Activity.IsSelected = true;
    }
    private async void Inspect(object sender, RoutedEventArgs e)
    {
        var entry = (Entry)((Button)sender).DataContext;
        if (Writing.Inspected == entry.Id) Writing.CloseTimeline();
        else await Writing.InspectAsync(entry);
    }
    private async void CancelTask(object sender, RoutedEventArgs e) => await Writing.CancelAsync(((Entry)((Button)sender).DataContext).Id);
    private void CancelAll(object sender, RoutedEventArgs e) => RequestCancelAll();
    private void RunAgain(object sender, RoutedEventArgs e)
    {
        var entry = (Entry)((Button)sender).DataContext;
        if (!CanSwitch()) return;
        StartWriting(sender, e);
        Writing.Again(entry);
    }
    private async void SetOption(object sender, RoutedEventArgs e) => await Writing.SetOptionAsync((string)((Button)sender).Tag);
    private void QuitClick(object sender, RoutedEventArgs e) => RequestQuit();
    private void ShowResults(object sender, RoutedEventArgs e) { ResetResults(sender, e); Results.IsSelected = true; }
    private void SettingsClick(object sender, RoutedEventArgs e) => OpenSetup(Writing.Local || Writing.LocalOnly);
    private void LocalSetup(object sender, RoutedEventArgs e) => OpenSetup(true);
    private void CloudSetup(object sender, RoutedEventArgs e) => OpenSetup(false);

    private void OpenSetup(bool local)
    {
        Settings.IsSelected = true;
        Dispatcher.InvokeAsync(() =>
        {
            if (!Settings.IsSelected) return;
            Control target = local ? CheckLocal : CloudModels;
            if (!target.IsEnabled) target = PrivacyButton;
            target.Focus();
            target.BringIntoView();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private async void PrivacyClick(object sender, RoutedEventArgs e)
    {
        ApiKey.Clear();
        await Writing.TogglePrivacyAsync();
    }
    private async void Discover(object sender, RoutedEventArgs e) => await Writing.DiscoverAsync();
    private void NewProfile(object sender, RoutedEventArgs e)
    {
        if (!CanSwitch()) return;
        StartWriting(sender, e);
        Writing.Edit(true, false);
        Dispatcher.InvokeAsync(() => { if (SetupName.IsVisible) SetupName.Focus(); },
            System.Windows.Threading.DispatcherPriority.Loaded);
    }
    private void DuplicateProfile(object sender, RoutedEventArgs e) => Writing.Edit(false, true);

    private void Starter(object sender, RoutedEventArgs e)
    {
        if ((Writing.Prompt.Length > 0 || Writing.Purpose.Length > 0) &&
            !Confirm("Replace the purpose and instructions with this example?")) return;
        Writing.UseStarter(Enum.Parse<Core.Agents.Template>((string)((Button)sender).Tag));
        SetupName.Focus();
    }

    private void EditorConnection(object sender, RoutedEventArgs e) =>
        OpenSetup(Writing.LocalOnly || Writing.EditorTarget?.Local == true);
    private void EditProfile(object sender, RoutedEventArgs e) => Writing.Edit(false, false);
    private void CloseEditor(object sender, RoutedEventArgs e)
    {
        var installing = Writing.Installing;
        Writing.CloseEditor();
        if (installing) DirectoryBack(sender, e);
    }
    private async void SaveProfile(object sender, RoutedEventArgs e)
    {
        if (Writing.CopyWithDraft && !Confirm("Save this copy and clear the current draft? The copy starts with an empty task. Cancel to keep editing.")) return;
        await Writing.SaveAsync();
        if (!TaskPanel.IsVisible) return;
        if (Writing.EditorOpen) SetupError.BringIntoView();
        else Page.ScrollToTop();
    }
    private async void ToggleProfile(object sender, RoutedEventArgs e) => await Writing.UpdateProfileAsync(false);
    private async void RemoveProfile(object sender, RoutedEventArgs e)
    {
        var question = Writing.Current.Agent?.Package == null
            ? $"Remove {Writing.AgentTitle} and its instructions? Existing tasks and results will remain."
            : $"Remove this copy of {Writing.AgentTitle} and its instructions? Other copies, the original package file, tasks and results will remain.";
        if (Confirm(question))
        {
            await Writing.UpdateProfileAsync(true);
            DirectoryBack(sender, e);
        }
    }
    private void ModelChanged(object sender, SelectionChangedEventArgs e) => ApiKey?.Clear();
    private bool ConfirmReplacement() =>
        Confirm("Replace your current draft with this file? Unsaved edits will be lost.");

    private static Microsoft.Win32.OpenFileDialog DocumentPicker() => new()
    {
        Filter = "Text PDF or UTF-8 TXT|*.pdf;*.txt",
        DereferenceLinks = false,
        AddToRecent = false
    };
    private async void ChooseDocument(object sender, RoutedEventArgs e)
    {
        var dialog = DocumentPicker();
        if (dialog.ShowDialog(this) == true) await Writing.ImportAsync([dialog.FileName], ConfirmReplacement);
        if (IsActive) ((Button)sender).Focus();
    }

    private void DocumentDrag(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = Writing.AcceptsDocuments && e.Data.GetDataPresent(DataFormats.FileDrop, false)
            ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private async void DocumentDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        await Writing.ImportDropAsync(e.Data, ConfirmReplacement);
    }

    private void RemoveDocument(object sender, RoutedEventArgs e)
    {
        if (Confirm("Clear the file and any edited text? The original file stays on disk.")) Writing.RemoveDocument();
    }

    private async void Export(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Plain text|*.txt|Markdown|*.md",
            AddExtension = true,
            OverwritePrompt = false,
            DereferenceLinks = false,
            AddToRecent = false,
            CreateTestFile = false
        };
        var path = dialog.ShowDialog(this) == true ? dialog.FileName : null;
        await Writing.ExportAsync(((Button)sender).Tag as string == "SavedText", path,
            () => Confirm($"Replace the existing file {System.IO.Path.GetFileName(path)}?"));
        if (IsActive) ((Button)sender).Focus();
    }

    private void Prepare(object sender, RoutedEventArgs e)
    {
        Writing.Prepare();
        if (Writing.Reviewing) Dispatcher.InvokeAsync(() =>
        {
            if (ChatPanel.IsVisible) { ChatApproval.BringIntoView(); return; }
            if (!ReviewPanel.IsVisible) return;
            if (ReviewPanel.ActualHeight < Page.ViewportHeight) ReviewPanel.BringIntoView();
            else ReviewTop.BringIntoView();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }
    private void Cancel(object sender, RoutedEventArgs e)
    {
        if (!Writing.Reviewing || !Writing.HasDocument || Confirm("Cancel review and clear the document and any edited text?")) Writing.Cancel();
    }
    private async void Run(object sender, RoutedEventArgs e) => await Writing.SubmitAsync();
    private void Clear(object sender, RoutedEventArgs e)
    {
        if (!Writing.Unsaved || Confirm("Discard the only unsaved copy of this result?"))
            Writing.ClearComparison();
    }

    private async void TestConnection(object sender, RoutedEventArgs e)
    {
        var operation = Writing.ConnectAsync(ApiKey.Password, Remember.IsChecked == true);
        ApiKey.Clear();
        await operation;
    }

    private async void TestExisting(object sender, RoutedEventArgs e)
    {
        ApiKey.Clear();
        await Writing.ConnectAsync(null, false);
    }

    private async void RemoveConnection(object sender, RoutedEventArgs e)
    {
        if (Confirm("Remove the active connection and its key from this PC? Saved results will remain."))
        {
            ApiKey.Clear();
            await Writing.DisconnectAsync();
        }
    }

    private async void OpenResult(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).DataContext is Entry entry)
        {
            if (Writing.Busy) { pendingResult = entry.Id; return; }
            if (Home.IsSelected) ResetResults(sender, e);
            Results.IsSelected = true;
            await Writing.OpenAsync(entry);
            if (Results.IsSelected && Writing.ShowingResult) Page.ScrollToTop();
        }
    }

    private async void Delete(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Entry entry } button) return;
        bool history = button.Tag as string == "History";
        string what = history ? "this task, its events and any saved result" : "this saved result only, keeping the task history";
        await Writing.DeleteAsync(entry, history, Confirm($"Delete {what} from this PC?\n{entry.Summary}\nExports remain unchanged. Backups may still contain data."));
    }

    private bool Confirm(string message) => MessageBox.Show(this, message, "NervOS",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Copy(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string source }) return;
        try { Writing.Copy(source, Clipboard.SetText); }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            MessageBox.Show(this, "Clipboard unavailable. Select the text and copy again.", "NervOS");
        }
    }
}

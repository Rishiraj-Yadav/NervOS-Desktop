using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NervOS.Application.Ports;
using NervOS.Core.Settings;

namespace NervOS.Desktop.Shell;

public partial class MainWindow : Window
{
    private readonly ShellViewModel model;

    public MainWindow(ShellViewModel model)
    {
        this.model = model;
        DataContext = model;
        InitializeComponent();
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

        Set("Canvas", "#F5F7FA", "#101721", SystemColors.WindowBrush);
        Set("Surface", "#FFFFFF", "#192331", SystemColors.WindowBrush);
        Set("Ink", "#16273B", "#F4F7FA", SystemColors.WindowTextBrush);
        Set("Muted", "#50637A", "#B3C3D7", SystemColors.WindowTextBrush);
        Set("Line", "#DEE5EA", "#314151", SystemColors.WindowTextBrush);
        Set("Accent", "#09695F", "#73E1C4", SystemColors.HighlightBrush);
        Set("OnAccent", "#FFFFFF", "#092F2A", SystemColors.HighlightTextBrush);
        Set("Tint", "#DEF3ED", "#21403F", SystemColors.ControlBrush);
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
        ApiKey?.Clear();
        Writing.Navigate(MyAgents.IsSelected);
    }

    private void StartWriting(object sender, RoutedEventArgs e) => MyAgents.IsSelected = true;
    private void ShowActivity(object sender, RoutedEventArgs e) => Activity.IsSelected = true;
    private async void Inspect(object sender, RoutedEventArgs e) => await Writing.InspectAsync((Entry)((Button)sender).DataContext);
    private async void CancelTask(object sender, RoutedEventArgs e) => await Writing.CancelAsync(((Entry)((Button)sender).DataContext).Id);
    private void CancelAll(object sender, RoutedEventArgs e) => RequestCancelAll();
    private void RunAgain(object sender, RoutedEventArgs e)
    {
        var entry = (Entry)((Button)sender).DataContext;
        MyAgents.IsSelected = true;
        Writing.Again(entry);
    }
    private async void SetOption(object sender, RoutedEventArgs e) => await Writing.SetOptionAsync((string)((Button)sender).Tag);
    private void QuitClick(object sender, RoutedEventArgs e) => RequestQuit();
    private void ShowResults(object sender, RoutedEventArgs e) => Results.IsSelected = true;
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
    private void NewProfile(object sender, RoutedEventArgs e) => Writing.Edit(true, false);
    private void DuplicateProfile(object sender, RoutedEventArgs e) => Writing.Edit(false, true);
    private void EditProfile(object sender, RoutedEventArgs e) => Writing.Edit(false, false);
    private void CloseEditor(object sender, RoutedEventArgs e) => Writing.CloseEditor();
    private async void SaveProfile(object sender, RoutedEventArgs e) => await Writing.SaveAsync();
    private async void ToggleProfile(object sender, RoutedEventArgs e) => await Writing.UpdateProfileAsync(false);
    private async void RemoveProfile(object sender, RoutedEventArgs e)
    {
        if (Confirm($"Remove {Writing.AgentTitle} and its instructions? Existing tasks and results will remain."))
            await Writing.UpdateProfileAsync(true);
    }
    private void ModelChanged(object sender, SelectionChangedEventArgs e) => ApiKey?.Clear();
    private async void ChooseDocument(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Text PDF or UTF-8 TXT|*.pdf;*.txt",
            DereferenceLinks = false,
            AddToRecent = false
        };
        if (dialog.ShowDialog(this) == true) await Writing.ImportAsync([dialog.FileName]);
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
        await Writing.ImportDropAsync(e.Data);
    }

    private void RemoveDocument(object sender, RoutedEventArgs e) => Writing.RemoveDocument();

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

    private void Prepare(object sender, RoutedEventArgs e) => Writing.Prepare();
    private void Cancel(object sender, RoutedEventArgs e) => Writing.Cancel();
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
        if (Confirm("Remove the active connection and its key from this PC? Saved rewrites will remain."))
        {
            ApiKey.Clear();
            await Writing.DisconnectAsync();
        }
    }

    private async void OpenResult(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).DataContext is Entry entry)
        {
            Results.IsSelected = true;
            await Writing.OpenAsync(entry);
        }
    }

    private async void Delete(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Entry entry } button) return;
        bool history = button.Tag as string == "History";
        string what = history ? "this task, its events and any saved result" : "this saved result only, keeping the task history";
        await Writing.DeleteAsync(entry, history, Confirm($"Delete {what} from this PC?\n{entry.Summary}\nBackups may still contain data."));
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

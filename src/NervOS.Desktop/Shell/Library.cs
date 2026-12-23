using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using NervOS.Core.Writing;

namespace NervOS.Desktop.Shell;

public sealed class AgentIcon : IValueConverter
{
    public object Convert(object value, Type type, object parameter, CultureInfo culture) =>
        value is Application.Ports.Entry e ? e.Connected ? "\uE71B" : e.AgentId != null ? "\uE77B" : e.IsRewrite ? "\uE70F" :
            e.InstanceKey == Core.Agents.AgentKeys.Study ? "\uE82D" : "\uE8A5" : "";

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class HistoryFormat : IValueConverter, IMultiValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        DateTime time => time.ToLocalTime().ToString("g"),
        Application.Ports.Entry { Connected: true, Stage: Stage.Interrupted } e => e.Status,
        Application.Ports.Entry e when e.Stage == Stage.Queued || e.Stage == Stage.Cancelling || (e.Stage == Stage.Completed && !e.HasResult) => e.Status,
        Application.Ports.Entry { Stage: Stage.Interrupted } => "This request may have reached the provider. Check before running again.",
        Failure failure => WritingViewModel.Explain(failure),
        _ => ""
    };
    public object Convert(object[] values, Type type, object parameter, CultureInfo culture) =>
        values is [Guid id, Guid selected, string timeline] && id == selected ? timeline : "";
    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => throw new NotSupportedException();
    public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public partial class MainWindow
{
    private async void RetryRead(object sender, RoutedEventArgs e) => await Writing.RetryReadAsync();
    private async void Retry(object sender, RoutedEventArgs e) => await Writing.Reload();
    private void FilterResults(object sender, RoutedEventArgs e)
    {
        if (Sort == null) return;
        Writing.ResultQuery = ResultQuery.Text;
        Writing.Oldest = Sort.SelectedIndex == 1;
        Writing.DateIndex = Dates.SelectedIndex;
        Writing.UpdateResults();
    }
    private void ResetResults(object sender, RoutedEventArgs e)
    {
        Writing.ResultAgent = Writing.AgentFilters[0];
        ResultQuery.Clear();
        Dates.SelectedIndex = Sort.SelectedIndex = 0;
        Writing.CloseResult();
    }
    private void CloseRead(object sender, RoutedEventArgs e) => Writing.CloseResult();
    private void ActivitySize(object sender, SizeChangedEventArgs e) => TaskRows.Tag = e.NewSize.Width >= 780 ? 3 : 1;
    private void ReaderSize(object sender, SizeChangedEventArgs e) => LayoutReader();
    private void LayoutReader()
    {
        bool wide = Tabs.ActualWidth >= 990;
        ResultList.Width = wide ? Library.ActualWidth * .38 : double.NaN;
        ResultList.Visibility = wide || !Writing.ShowingResult ? Visibility.Visible : Visibility.Collapsed;
        Reader.Visibility = wide || Writing.ShowingResult ? Visibility.Visible : Visibility.Collapsed;
        Reader.Margin = new Thickness(wide ? 16 : 0, 0, 0, 0);
        ReaderBack.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;
        ReaderHint.Visibility = Writing.ShowingResult ? Visibility.Collapsed : Visibility.Visible;
    }
}

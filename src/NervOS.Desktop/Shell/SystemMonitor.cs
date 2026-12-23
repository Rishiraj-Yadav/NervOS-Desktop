using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NervOS.Application.Ports;

namespace NervOS.Desktop.Shell;

public partial class MainWindow
{
    private readonly DispatcherTimer meterTimer = new();
    private bool sampling, onBatteryHold, inGame;
    private TextBox[] LimitFields => [Limit0, Limit1, Limit2, Limit3, Limit4, Limit5, Limit6, Limit7];

    private void InitializeMonitor(IResourceMonitor? monitor)
    {
        var p = Writing.Policy;
        decimal[] values = [p.Capacity, p.Seconds, p.DailyCalls, p.WarnAt, p.DailyUsd, p.MonthlyUsd, p.InputRate, p.OutputRate];
        foreach (var (field, value) in LimitFields.Zip(values)) field.Text = value.ToString();
        SavePower.IsChecked = p.SavePower;
        HoldBattery.IsChecked = p.PauseOnBattery;
        async void Sample(object? sender, EventArgs e)
        {
            if (sampling) return;
            sampling = true;
            try
            {
                if (!IsVisible) return;
                Writing.CheckAppConnection();
                if (Writing.NewDay && !Writing.StorageUnavailable) await Writing.Reload();
                if (inGame != Writing.Gaming)
                {
                    inGame = Writing.Gaming;
                    Writing.RefreshQueue();
                }
                if (onBatteryHold != Writing.BatteryHold)
                {
                    onBatteryHold = Writing.BatteryHold;
                    await Writing.Reload();
                }
                if (!MonitorPanel.IsVisible) return;
                var read = monitor == null ? new ResourcesSample(null, null, null, null) : await Task.Run(monitor.Sample);
                if (!MonitorPanel.IsVisible) return;
                var warnings = new List<string>();
                void Meter(string name, int? value, TextBlock label, ProgressBar bar)
                {
                    label.Text = value == null ? "Unavailable" : $"{value}%";
                    bar.Value = value ?? 0;
                    bar.Visibility = value == null ? Visibility.Hidden : Visibility.Visible;
                    if (Writing.Policy.WarnAt > 0 && value >= Writing.Policy.WarnAt) warnings.Add(name);
                }
                Meter("CPU", read.Cpu, CPULabel, CPUMeter);
                Meter("Memory", read.Ram, MemoryLabel, MemoryMeter);
                Meter("GPU", read.Gpu, GPULabel, GPUMeter);
                PowerStatus.Text = read.OnBattery switch { true => "On battery", false => "Plugged in", _ => "Power unknown" };
                WarningText.Text = warnings.Count == 0 ? "" : $"High usage  ·  {string.Join(", ", warnings)} at or above {Writing.Policy.WarnAt}%";
            }
            finally { sampling = false; }
        }
        meterTimer.Tick += Sample;
        void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs args)
        {
            meterTimer.Stop();
            if (IsVisible)
            {
                RefreshManager();
                StartMeters();
                Sample(null, EventArgs.Empty);
            }
        }
        IsVisibleChanged += VisibilityChanged;
        MonitorPanel.IsVisibleChanged += VisibilityChanged;
        ManagerPanel.IsVisibleChanged += VisibilityChanged;
        ProfilePanel.IsVisibleChanged += VisibilityChanged;
        Closed += (_, _) => { meterTimer.Stop(); monitor?.Dispose(); };
    }

    private void StartMeters()
    {
        meterTimer.Interval = TimeSpan.FromSeconds(Writing.Policy.SavePower ? 10 : 2);
        meterTimer.Start();
    }

    private void OpenMonitor(object sender, RoutedEventArgs e) => SwitchPanel(MonitorPanel);

    private async void SaveMonitor(object sender, RoutedEventArgs e)
    {
        ApplyLimits.IsEnabled = false;
        LimitsFeedback.Text = await Writing.SaveLimitsAsync(LimitFields.Select(f => f.Text).ToArray(),
            SavePower.IsChecked == true, HoldBattery.IsChecked == true);
        ApplyLimits.IsEnabled = true;
        if (IsVisible) StartMeters();
    }
}

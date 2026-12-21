using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Scanning;
using FenoUpdater.Core.Sources;
using FenoUpdater.Gui.Resources;
using FenoUpdater.Windows.Scanning;

namespace FenoUpdater.Gui.ViewModels;

/// <summary>Minimal shell view model: runs the shared Core scan and reports a summary.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ScanService _scanService = new(
        new WmiDeviceScanner(),
        Array.Empty<IDriverProvider>(), // real providers are added as they are implemented
        new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)));

    public string WindowTitle => Strings.App_Title;
    public string Heading => Strings.Main_Heading;
    public string Intro => Strings.Main_Intro;
    public string ScanButtonText => Strings.Main_ScanButton;
    public string CancelButtonText => Strings.Main_CancelButton;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        Status = Strings.Main_Scanning;
        try
        {
            var result = await _scanService.ScanAsync(cancellationToken);
            var withDriver = result.Devices.Count(d => d.Device.InstalledDriver is not null);
            Status = string.Format(CultureInfo.CurrentCulture, Strings.Main_ScanResult,
                $"{result.System.Manufacturer} {result.System.Model}", result.Devices.Count, withDriver);
        }
        catch (OperationCanceledException)
        {
            Status = Strings.Main_ScanCancelled;
        }
#pragma warning disable CA1031 // Show a plain-language message instead of crashing; details go to the trace log.
        catch (Exception ex)
        {
            Trace.TraceError("Scan failed: {0}", ex);
            Status = Strings.Main_ScanFailed;
        }
#pragma warning restore CA1031
    }
}

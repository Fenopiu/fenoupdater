using System.CommandLine;
using System.Globalization;
using FenoUpdater.Cli.Demo;
using FenoUpdater.Cli.Output;
using FenoUpdater.Cli.Resources;
using FenoUpdater.Core;
using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Scanning;
using FenoUpdater.Core.Sources;
using FenoUpdater.Windows;
using FenoUpdater.Windows.Scanning;

// The language must be set before any localised text (including --help) is built.
ApplyLanguage(args);

var jsonOption = new Option<bool>("--json") { Description = Strings.Option_Json };
var allOption = new Option<bool>("--all") { Description = Strings.Option_All };
var langOption = new Option<string?>("--lang") { Description = Strings.Option_Lang, Recursive = true };
langOption.AcceptOnlyFromAmong("en", "it");
var demoOption = new Option<bool>("--demo") { Description = Strings.Option_Demo, Hidden = true };
// Accepted now so scripts can pass it; output has no colours yet (NO_COLOR is honoured when they arrive).
var noColorOption = new Option<bool>("--no-color") { Description = Strings.Option_NoColor, Recursive = true };

var scanCommand = new Command("scan", Strings.Scan_Description) { jsonOption, allOption, demoOption };
scanCommand.SetAction(async (parseResult, cancellationToken) =>
{
    var demo = parseResult.GetValue(demoOption);
    if (!demo && !OperatingSystem.IsWindows())
    {
        await Console.Error.WriteLineAsync(Strings.Error_WindowsOnly).ConfigureAwait(false);
        return ExitCodes.Error;
    }

    IDeviceScanner scanner = demo ? new DemoScanner() : new WmiDeviceScanner();
    using var http = HttpCatalogFetcher.CreateHttpClient();
    IReadOnlyList<IDriverProvider> providers = demo ? DemoProvider.All() : ProviderFactory.CreateAll(http);

    var service = new ScanService(scanner, providers, new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)));
    ScanResult result;
    try
    {
        result = await service.ScanAsync(cancellationToken).ConfigureAwait(false);
    }
    catch (OperationCanceledException)
    {
        await Console.Error.WriteLineAsync(Strings.Error_Cancelled).ConfigureAwait(false);
        return ExitCodes.Error;
    }
#pragma warning disable CA1031 // Plain-language message instead of a stack trace.
    catch (Exception ex)
    {
        await Console.Error.WriteLineAsync(string.Format(CultureInfo.CurrentCulture, Strings.Error_Unexpected, ex.GetType().Name)).ConfigureAwait(false);
        return ExitCodes.Error;
    }
#pragma warning restore CA1031

    var showAll = parseResult.GetValue(allOption);
    if (parseResult.GetValue(jsonOption))
    {
        JsonReport.Write(Console.Out, result, showAll);
    }
    else
    {
        TextReport.WriteSourceErrors(Console.Error, result);
        TextReport.Write(Console.Out, result, showAll);
    }

    // 2 wins over 4: there is something to install either way. 0 is never returned when a source
    // could not be checked, so "nothing to do" cannot be a false negative.
    var plan = UpdatePlanner.PlanUpdateAll(result.Devices);
    return plan.Items.Count + plan.PendingConfirmation.Count > 0 ? ExitCodes.UpdatesAvailable
        : result.ProviderErrors.Count > 0 ? ExitCodes.Partial
        : ExitCodes.Ok;
});

var root = new RootCommand(Strings.Root_Description) { scanCommand, langOption, noColorOption };
return await root.Parse(args).InvokeAsync().ConfigureAwait(false);

static void ApplyLanguage(string[] args)
{
    var index = Array.FindIndex(args, a => a is "--lang");
    var lang = index >= 0 && index + 1 < args.Length ? args[index + 1]
        : args.FirstOrDefault(a => a.StartsWith("--lang=", StringComparison.Ordinal))?["--lang=".Length..];
    if (lang is "en" or "it")
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(lang);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(lang);
    }
}

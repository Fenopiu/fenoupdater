using System.Globalization;
using FenoUpdater.Cli.Resources;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Scanning;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Cli.Output;

/// <summary>
/// Human-readable scan output. Plain text only: no colours or animations, so it reads well in
/// screen readers and when redirected. Every status is written as words, never as colour.
/// </summary>
internal static class TextReport
{
    public static void Write(TextWriter output, ScanResult result, bool showAll)
    {
        var plan = UpdatePlanner.PlanUpdateAll(result.Devices);
        var targets = plan.Items.Concat(plan.PendingConfirmation).ToDictionary(i => i.Analysis.Device.InstanceId, i => i.Target, StringComparer.OrdinalIgnoreCase);
        var s = result.System;
        output.WriteLine(Format(Strings.Header_System, s.Manufacturer, s.Model, s.OsVersion, s.Architecture));
        output.WriteLine();

        foreach (var analysis in result.Devices.Where(a => showAll || a.HasUpdates))
        {
            WriteDevice(output, analysis, targets.GetValueOrDefault(analysis.Device.InstanceId));
        }

        output.WriteLine(plan.Items.Count + plan.PendingConfirmation.Count > 0
            ? Format(Strings.Summary_Updates, plan.Items.Count + plan.PendingConfirmation.Count, result.Devices.Count)
            : Format(Strings.Summary_None, result.Devices.Count));
    }

    /// <summary>Sources that could not be checked, in plain words. Written to stderr so stdout stays the report.</summary>
    public static void WriteSourceErrors(TextWriter errors, ScanResult result)
    {
        foreach (var error in result.ProviderErrors)
        {
            var text = error.Reason switch
            {
                ProviderFailure.Integrity => Strings.SourceError_Integrity,
                ProviderFailure.Network => Strings.SourceError_Network,
                ProviderFailure.Timeout => Strings.SourceError_Timeout,
                _ => Strings.SourceError_Unexpected,
            };
            errors.WriteLine(Format(text, error.Source.DisplayName));
        }
    }

    private static void WriteDevice(TextWriter output, DeviceAnalysis analysis, DriverCandidate? updateAllTarget)
    {
        var device = analysis.Device;
        output.WriteLine($"{CategoryName(device.ClassName)}: {device.Name}");

        var installed = device.InstalledDriver;
        output.WriteLine("  " + (installed is null
            ? Strings.Device_NoDriver
            : Format(Strings.Device_Installed, installed.Version,
                installed.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? Strings.Device_DateUnknown)));
        output.WriteLine("  " + DescribeSource(analysis.Detection));

        foreach (var option in analysis.Updates)
        {
            output.WriteLine("  " + Format(Strings.Option_Update, option.Candidate.Version, option.Candidate.Source.DisplayName)
                + TagList(UpdateTags(option, analysis, updateAllTarget)));
            WriteDetails(output, option.Candidate);
        }

        foreach (var option in analysis.PreviousVersions)
        {
            var tags = option.Candidate.IsInformational ? [InfoOnlyTag(option.Candidate)] : new List<string>();
            output.WriteLine("  " + Format(Strings.Option_Previous, option.Candidate.Version, option.Candidate.Source.DisplayName)
                + TagList(tags));
            WriteDetails(output, option.Candidate);
        }

        output.WriteLine();
    }

    /// <summary>
    /// Informational versions get only "newest" and the not-installable tag: never "recommended",
    /// "same source" or "Update all" wording, which would suggest Feno Updater installs them.
    /// </summary>
    private static List<string> UpdateTags(VersionOption option, DeviceAnalysis analysis, DriverCandidate? updateAllTarget)
    {
        var candidate = option.Candidate;
        var tags = new List<string>();
        if (candidate.IsInformational)
        {
            if (option.IsNewest) tags.Add(Strings.Tag_Newest);
            tags.Add(InfoOnlyTag(candidate));
            return tags;
        }

        if (option.IsRecommended) tags.Add(Strings.Tag_Recommended);
        if (option.IsNewest) tags.Add(Strings.Tag_Newest);
        if (option.IsFromCurrentSource) tags.Add(Strings.Tag_SameSource);
        else if (!analysis.IsFirmware) tags.Add(Strings.Tag_SourceChange);
        if (analysis.IsFirmware) tags.Add(Strings.Tag_Firmware);
        if (ReferenceEquals(candidate, updateAllTarget)) tags.Add(Strings.Tag_UpdateAllTarget);
        return tags;
    }

    private static string InfoOnlyTag(DriverCandidate candidate) => Format(Strings.Tag_InfoOnly, candidate.Source.DisplayName);

    private static string TagList(List<string> tags) => tags.Count > 0 ? $" [{string.Join("; ", tags)}]" : string.Empty;

    /// <summary>Informational versions get the vendor page on its own line, so it can be copied.</summary>
    private static void WriteDetails(TextWriter output, DriverCandidate candidate)
    {
        if (candidate.IsInformational && candidate.InfoUri is { } page)
        {
            output.WriteLine("    " + Format(Strings.Option_Details, page.AbsoluteUri));
        }
    }

    private static string DescribeSource(SourceDetection detection) => detection.Confidence switch
    {
        SourceConfidence.Certain => Format(Strings.Source_Certain, detection.Source!.DisplayName),
        SourceConfidence.Probable => Format(Strings.Source_Probable, detection.Source!.DisplayName,
            string.Join(", ", detection.AlsoMatchedBy.Select(x => x.DisplayName))),
        _ => Strings.Source_Unknown,
    };

    /// <summary>Localised friendly name for a Windows device setup class; unknown classes are shown as-is.</summary>
    private static string CategoryName(string className) =>
        string.IsNullOrEmpty(className)
            ? Strings.Class_Other
            : Strings.ResourceManager.GetString("Class_" + className, CultureInfo.CurrentUICulture) ?? className;

    private static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);
}

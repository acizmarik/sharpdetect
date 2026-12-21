// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;
using System.Text.RegularExpressions;
using HandlebarsDotNet;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Plugins;
using SharpDetect.Core.Reporting;
using SharpDetect.Core.Reporting.Model;

namespace SharpDetect.Reporting.Services;

internal sealed partial class HtmlReportRenderer : IReportSummaryRenderer
{
    private readonly DirectoryInfo _primaryDirectory;
    private readonly string _template;

    public HtmlReportRenderer(DirectoryInfo directory)
    {
        _primaryDirectory = directory;
        var baseTemplateFile = _primaryDirectory.GetFiles("_base.html").Single();
        _template = File.ReadAllText(baseTemplateFile.FullName);
    }

    public string Render(SummaryRenderingContext context)
    {
        var environment = CreateEnvironment(context.AdditionalPartials);
        var dataContent = BuildDataContext(context.Plugin, context.Summary, context.ConfigurationJson, context.AnalysisWarnings);
        var compiledTemplate = environment.Compile(_template);
        return compiledTemplate(dataContent);
    }

    private IHandlebars CreateEnvironment(DirectoryInfo additionalPartials)
    {
        var stylesTemplateFile = _primaryDirectory.GetFiles("styles.css").Single();
        var htmlTemplateFiles = _primaryDirectory.GetFiles("*.html");
        var additionalHtmlTemplateFiles = additionalPartials.GetFiles("*.html");
        var htmlTemplates = htmlTemplateFiles
            .Concat(additionalHtmlTemplateFiles)
            .Concat([stylesTemplateFile])
            .Select(file => (
                Path.GetFileNameWithoutExtension(file.FullName),
                File.ReadAllText(file.FullName)))
            .ToDictionary(kv => kv.Item1, kv => kv.Item2);

        var environment = Handlebars.CreateSharedEnvironment();
        environment.RegisterHelper("slugify", (output, _, arguments) =>
        {
            var value = arguments[0]?.ToString() ?? string.Empty;
            output.WriteSafeString(Slugify(value));
        });
        foreach (var (templateName, templateContent) in htmlTemplates)
            environment.RegisterTemplate(templateName, templateContent);

        return environment;
    }

    private static object BuildDataContext(IPlugin plugin, Summary summary, string configurationJson, IReadOnlyList<string> analysisWarnings)
    {
        var sharpDetectVersion = SharpDetectVersion.Current;
        
        var rawReports = summary.GetAllReports().ToArray();
        var allReports = plugin.CreateReportDataContext(rawReports).ToArray();
        return new
        {
            title = summary.Title,
            description = summary.Description,
            reportCount = rawReports.Length,
            analysisWarnings,
            environmentInfo = new
            {
                sharpDetectVersion,
                operatingSystem = summary.EnvironmentInfo.OperatingSystem,
                architecture = summary.EnvironmentInfo.ProcessorArchitecture,
                processorCount = summary.EnvironmentInfo.ProcessorCount,
                totalMemory = FormatBytes(summary.EnvironmentInfo.TotalPhysicalMemoryBytes),
                machineName = summary.EnvironmentInfo.MachineName,
                userName = summary.EnvironmentInfo.UserName,
                workingDirectory = summary.EnvironmentInfo.WorkingDirectory
            },
            runtimeInfo = new
            {
                timingInfo = new
                {
                    startTime = summary.TimingInfo.AnalysisStartTime.ToString("o", CultureInfo.InvariantCulture),
                    endTime = summary.TimingInfo.AnalysisEndTime.ToString("o", CultureInfo.InvariantCulture),
                    duration = FormatDuration(summary.TimingInfo.AnalysisDuration),
                    durationSeconds = summary.TimingInfo.AnalysisDuration.TotalSeconds.ToString("F2")
                },
                rewritingProperties = new KeyValuePair<string, string>[]
                {
                    new("Analyzed Methods Count", summary.RewritingInfo.AnalyzedMethodsCount.ToString()),
                    new("Injected Types Count", summary.RewritingInfo.InjectedTypesCount.ToString()),
                    new("Injected Methods Count", summary.RewritingInfo.InjectedMethodsCount.ToString()),
                    new("Rewritten Methods Count", summary.RewritingInfo.RewrittenMethodsCount.ToString()),
                },
                runtimeProperties = summary.GetRuntimeProperties()
                    .Select(p => new { key = p.Key, value = p.Value }),
                collectionProperties = summary.GetCollectionProperties()
                    .Select(kv => new { key = kv.Key, value = kv.Value })
            },
            assemblies = summary.GetAllModules().Select(moduleInfo => new
            {
                name = moduleInfo.Name,
                version = moduleInfo.Version,
                path = moduleInfo.Path,
                publicKey = moduleInfo.PublicKey,
                culture = moduleInfo.Culture,
                processId = moduleInfo.ProcessId.ToString()
            }),
            reports = allReports,
            suppressions = summary.GetSuppressions().Select(suppression => new
            {
                suppression = suppression.Suppression,
                justification = suppression.Justification,
                raceCount = suppression.RaceCount.ToString(),
                occurrenceCount = suppression.OccurrenceCount.ToString(),
                fields = suppression.Fields.ToArray()
            }).ToArray(),
            configurationJson
        };
    }

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalSeconds < 1)
            return $"{duration.TotalMilliseconds:F0}ms";
        if (duration.TotalMinutes < 1)
            return $"{duration.TotalSeconds:F2}s";
        if (duration.TotalHours < 1)
            return $"{duration.Minutes}m {duration.Seconds}s";
        return $"{(int)duration.TotalHours}h {duration.Minutes}m {duration.Seconds}s";
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes == 0)
            return "N/A";
        
        string[] sizes = ["B", "KB", "MB", "GB", "TB"];
        var order = 0;
        double size = bytes;
        
        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        
        return $"{size:F2} {sizes[order]}";
    }
    
    internal static string Slugify(string value)
    {
        return UnsafeCharacters().Replace(value, "_");
    }

    [GeneratedRegex(@"[^a-zA-Z0-9\-_]")]
    private static partial Regex UnsafeCharacters();
}

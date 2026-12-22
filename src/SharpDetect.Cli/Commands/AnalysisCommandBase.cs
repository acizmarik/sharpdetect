// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using SharpDetect.Cli.Output;
using SharpDetect.Worker.Commands.Run;

namespace SharpDetect.Cli.Commands;

public abstract partial class AnalysisCommandBase(PassThroughArguments passThroughArguments) : ICommand
{
    [CommandOption("plugin", 'p', Description = $"Analysis plugin name or plugin type full name. Default: {AnalysisOptions.DefaultPlugin}.")]
    public string? PluginType { get; set; }

    [CommandOption("target", 't', Description = "Target application or test assembly (.dll)")]
    public string? TargetPath { get; set; }

    [CommandOption("test", Description = "Treat the target as a test assembly")]
    public bool IsTest { get; set; }

    [CommandOption("filter", 'f', Description = "Test filter expression (requires --test)")]
    public string? TestFilter { get; set; }

    [CommandOption("runner", Description = "Test runner. Default: detected from the target (requires --test).")]
    public TestRunner? TestRunner { get; set; }

    [CommandOption("instrument-system-libraries", Description = "Instrument system assemblies (System, Microsoft, test frameworks..)")]
    public bool InstrumentSystemLibraries { get; set; }

    [CommandOption("no-stack-traces", Description = "Report a single frame for racing accesses instead of a stack trace")]
    public bool NoStackTraces { get; set; }

    [CommandOption("stack-trace-depth", Description = "Maximum number of frames per collected stack trace. Default: 5.")]
    public int? StackTraceDepth { get; set; }

    [CommandOption("suppressions", Description = "Files with rules for known issues that should not be reported")]
    public IReadOnlyList<string> SuppressionFiles { get; set; } = [];

    [CommandOption("verbosity", 'v', Description = "Console output detail. Default: Normal.")]
    public Verbosity? Verbosity { get; set; }

    [CommandOption("report", Description = "Report file or folder. Default: SharpDetect_Report_<local time>.html in the current directory.")]
    public string? ReportPath { get; set; }

    [CommandOption("no-report", Description = "Do not write report")]
    public bool NoReport { get; set; }

    public abstract ValueTask ExecuteAsync(IConsole console);
    
    protected IEnumerable<string> GetSpecifiedInlineOptions()
    {
        if (!string.IsNullOrEmpty(PluginType))
            yield return "--plugin";
        if (!string.IsNullOrEmpty(TargetPath))
            yield return "--target";
        if (IsTest)
            yield return "--test";
        if (InstrumentSystemLibraries)
            yield return "--instrument-system-libraries";
        if (NoStackTraces)
            yield return "--no-stack-traces";
        if (StackTraceDepth is not null)
            yield return "--stack-trace-depth";
        if (passThroughArguments.IsSpecified)
            yield return "-- <arguments>";
    }

    protected void ValidateSharedOptions()
    {
        if (!IsTest && TestFilter is not null)
            throw UsageError("--filter requires --test.");

        if (!IsTest && TestRunner is not null)
            throw UsageError("--runner requires --test.");

        if (NoStackTraces && StackTraceDepth is not null)
            throw UsageError("--stack-trace-depth cannot be combined with --no-stack-traces.");

        if (StackTraceDepth is < 1)
            throw UsageError("--stack-trace-depth must be at least 1.");

        if (NoReport && ReportPath is not null)
            throw UsageError("--report cannot be combined with --no-report.");
    }

    internal AnalysisOptions ToAnalysisOptions()
    {
        if (string.IsNullOrEmpty(TargetPath))
            throw UsageError("--target is required.");

        return new AnalysisOptions(
            PluginNameOrTypeFullName: string.IsNullOrEmpty(PluginType) ? AnalysisOptions.DefaultPlugin : PluginType,
            TargetPath: TargetPath,
            IsTest: IsTest,
            TestRunner: TestRunner,
            TestFilter: TestFilter,
            InstrumentSystemLibraries: InstrumentSystemLibraries,
            CollectStackTraces: !NoStackTraces,
            StackTraceDepth: StackTraceDepth,
            SuppressionFiles: [.. SuppressionFiles],
            TargetArguments: passThroughArguments.Arguments,
            Output: ToOutputOptions());
    }

    internal OutputOptions ToOutputOptions()
        => new(Verbosity, ReportPath, NoReport);

    protected static CommandException UsageError(string message)
        => new(message, (int)ExitCode.ConfigurationError, showHelp: true);
}

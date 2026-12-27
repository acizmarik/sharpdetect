// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Worker.Commands.Run;

namespace SharpDetect.Worker.Services;

public static class TargetArgumentsBuilder
{
    public static List<string> Build(
        RunCommandArgs arguments,
        TestRun? testRun,
        IReadOnlyDictionary<string, string>? environmentVariables = null) => arguments.Target.Kind switch
    {
        TargetKind.Executable => BuildExecutableArguments(arguments),
        TargetKind.TestAssembly => testRun switch
        {
            { Runner: TestRunner.Mtp } => BuildMtpTestArguments(arguments, testRun.ApplicationKind),
            { Runner: TestRunner.VsTest } => BuildVsTestArguments(arguments, environmentVariables ?? EmptyEnv),
            _ => throw new ArgumentException($"Target.Test must be specified when Target.Kind is \"{TargetKind.TestAssembly}\".")
        },
        _ => throw new ArgumentOutOfRangeException(nameof(arguments))
    };

    private static readonly IReadOnlyDictionary<string, string> EmptyEnv =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public static bool RequiresEnvironmentInjection(TestRun? testRun) =>
        testRun is { Runner: TestRunner.VsTest };

    private static List<string> BuildExecutableArguments(RunCommandArgs arguments)
    {
        var argsBuilder = new List<string>(capacity: 3);
        if (arguments.Runtime.Host is { } host)
            argsBuilder.AddRange(host.Args);
        
        argsBuilder.Add(arguments.Target.Path);
        argsBuilder.AddRange(arguments.Target.Args);
        
        return argsBuilder;
    }

    private static List<string> BuildMtpTestArguments(RunCommandArgs arguments, TestApplicationKind applicationKind)
    {
        var test = arguments.Target.Test!;
        var argsBuilder = new List<string>(capacity: 5);
        if (arguments.Runtime.Host is { } host)
            argsBuilder.AddRange(host.Args);
        
        argsBuilder.Add(arguments.Target.Path);
        
        if (test.Filter is { } filter)
        {
            argsBuilder.Add(GetMtpFilterOption(applicationKind));
            argsBuilder.Add(filter);
        }
        
        argsBuilder.AddRange(test.AdditionalRunnerArgs);
        
        argsBuilder.AddRange(arguments.Target.Args);
        
        return argsBuilder;
    }

    private static string GetMtpFilterOption(TestApplicationKind applicationKind) => applicationKind switch
    {
        TestApplicationKind.XunitV3TestingPlatform => "--filter-query",
        TestApplicationKind.XunitV3Console => "-filter",
        TestApplicationKind.NUnit or TestApplicationKind.MSTest => "--filter",
        _ => "--treenode-filter"
    };

    private static List<string> BuildVsTestArguments(
        RunCommandArgs arguments,
        IReadOnlyDictionary<string, string> environmentVariables)
    {
        var test = arguments.Target.Test!;
        var argsBuilder = new List<string>(capacity: 8 + environmentVariables.Count * 2);
        if (arguments.Runtime.Host is { } host)
            argsBuilder.AddRange(host.Args);
        
        argsBuilder.Add("test");
        argsBuilder.Add(arguments.Target.Path);
        
        foreach (var (key, value) in environmentVariables)
        {
            argsBuilder.Add("-e");
            argsBuilder.Add($"{key}={value}");
        }
        
        if (test.Filter is { } filter)
        {
            argsBuilder.Add("--filter");
            argsBuilder.Add(filter);
        }
        
        argsBuilder.AddRange(test.AdditionalRunnerArgs);
        
        argsBuilder.AddRange(arguments.Target.Args);
        
        return argsBuilder;
    }
}

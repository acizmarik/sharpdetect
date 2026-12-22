// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using SharpDetect.Worker.Commands.Run;

namespace SharpDetect.Worker.Services;

public sealed record TestRun(TestRunner Runner, TestApplicationKind ApplicationKind)
{
    private const string TestingPlatformAssemblyName = "Microsoft.Testing.Platform";
    private const string XunitConsoleRunnerAssemblyName = "xunit.v3.runner.inproc.console";

    // Only the entry point that xUnit v3 generates for its console runner switches to the testing platform on this argument
    private const string XunitConsoleEntryPointMarker = "--internal-msbuild-node";

    private static readonly (string AssemblyName, TestApplicationKind Kind)[] ApplicationKindAssemblyNames =
    [
        ("TUnit.Engine", TestApplicationKind.TUnit),
        ("xunit.v3.core", TestApplicationKind.XunitV3TestingPlatform),
        ("NUnit3.TestAdapter", TestApplicationKind.NUnit),
        ("MSTest.TestAdapter", TestApplicationKind.MSTest),
        ("Microsoft.VisualStudio.TestPlatform.MSTest.TestAdapter", TestApplicationKind.MSTest) // MSTest 3
    ];

    public static TestRun? Resolve(TargetConfigurationArgs target)
    {
        if (target is not { Kind: TargetKind.TestAssembly, Test: { } test })
            return null;

        var detected = Detect(target.Path);
        return detected with { Runner = test.Runner ?? detected.Runner };
    }

    public static TestRun Detect(string assemblyPath)
    {
        using var stream = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var peReader = new PEReader(stream);
        if (!peReader.HasMetadata)
            return new TestRun(TestRunner.VsTest, TestApplicationKind.Unknown);

        var metadata = peReader.GetMetadataReader();
        var references = metadata.AssemblyReferences
            .Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var usesTestingPlatform = references.Contains(TestingPlatformAssemblyName);
        var usesXunitConsoleRunner = references.Contains(XunitConsoleRunnerAssemblyName) &&
            (!usesTestingPlatform || ContainsUserString(metadata, XunitConsoleEntryPointMarker));

        return new TestRun(
            usesTestingPlatform || usesXunitConsoleRunner ? TestRunner.Mtp : TestRunner.VsTest,
            usesXunitConsoleRunner
                ? TestApplicationKind.XunitV3Console
                : ApplicationKindAssemblyNames.FirstOrDefault(entry => references.Contains(entry.AssemblyName)).Kind);
    }

    private static bool ContainsUserString(MetadataReader metadata, string value)
    {
        for (var handle = MetadataTokens.UserStringHandle(1); !handle.IsNil; handle = metadata.GetNextHandle(handle))
        {
            if (metadata.GetUserString(handle) == value)
                return true;
        }

        return false;
    }
}

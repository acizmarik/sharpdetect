// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Worker.Commands.Run;
using SharpDetect.Worker.Services;
using Xunit;

namespace SharpDetect.Cli.Tests;

public class TestRunTests
{
    private static readonly string VsTestAssembly = typeof(TestRunTests).Assembly.Location;

    [Fact]
    public void Detect_VsTestAssembly_DetectsRunner()
    {
        Assert.Equal(new TestRun(TestRunner.VsTest, TestApplicationKind.Unknown), TestRun.Detect(VsTestAssembly));
    }

    [Theory]
    [InlineData(null, TestRunner.VsTest)]
    [InlineData(TestRunner.VsTest, TestRunner.VsTest)]
    [InlineData(TestRunner.Mtp, TestRunner.Mtp)]
    public void Resolve_PrefersConfiguredRunnerOverDetectedOne(TestRunner? configuredRunner, TestRunner expectedRunner)
    {
        var testRun = TestRun.Resolve(new TargetConfigurationArgs(
            path: VsTestAssembly,
            kind: TargetKind.TestAssembly,
            test: new TestTargetConfigurationArgs(runner: configuredRunner)));

        Assert.Equal(expectedRunner, testRun?.Runner);
    }

    [Fact]
    public void Resolve_Executable_IsNull()
    {
        Assert.Null(TestRun.Resolve(new TargetConfigurationArgs(path: "MyApp.dll")));
    }
}

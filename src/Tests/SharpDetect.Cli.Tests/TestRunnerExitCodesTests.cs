// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Worker;
using SharpDetect.Worker.Commands.Run;
using SharpDetect.Worker.Services;
using Xunit;

namespace SharpDetect.Cli.Tests;

public class TestRunnerExitCodesTests
{
    [Theory]
    [InlineData(TestApplicationKind.TUnit, 0, null)]
    [InlineData(TestApplicationKind.TUnit, 2, null)]
    [InlineData(TestApplicationKind.TUnit, 14, null)]
    [InlineData(TestApplicationKind.TUnit, null, null)]
    [InlineData(TestApplicationKind.TUnit, 8, AnalysisGapKind.NoTestsRan)]
    [InlineData(TestApplicationKind.TUnit, 9, AnalysisGapKind.TooFewTestsRan)]
    [InlineData(TestApplicationKind.TUnit, 13, AnalysisGapKind.TestRunNotCompleted)]
    [InlineData(TestApplicationKind.TUnit, 1, AnalysisGapKind.TestRunNotCompleted)]
    [InlineData(TestApplicationKind.TUnit, 5, AnalysisGapKind.TestRunNotCompleted)]
    [InlineData(TestApplicationKind.TUnit, 134, AnalysisGapKind.TestRunNotCompleted)]
    [InlineData(TestApplicationKind.XunitV3TestingPlatform, 1, AnalysisGapKind.TestRunNotCompleted)]
    [InlineData(TestApplicationKind.XunitV3Console, 1, null)]
    [InlineData(TestApplicationKind.XunitV3Console, 3, AnalysisGapKind.TestRunNotCompleted)]
    public void GetGap_Mtp_DependsOnTheExitCode(TestApplicationKind applicationKind, int? exitCode, AnalysisGapKind? expected)
    {
        Assert.Equal(expected, TestRunnerExitCodes.GetGap(new TestRun(TestRunner.Mtp, applicationKind), exitCode)?.Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void GetGap_VsTest_ReportsNothing(int exitCode)
    {
        Assert.Null(TestRunnerExitCodes.GetGap(new TestRun(TestRunner.VsTest, TestApplicationKind.Unknown), exitCode));
    }
}

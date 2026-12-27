// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Worker.Commands.Run;

namespace SharpDetect.Worker.Services;

public static class TestRunnerExitCodes
{
    private const int Success = 0;
    private const int XunitConsoleTestsFailed = 1;
    private const int MtpTestsFailed = 2;
    private const int MtpZeroTests = 8;
    private const int MtpMinimumExpectedTestsNotReached = 9;
    private const int MtpMaximumFailedTestsReached = 13;
    private const int MtpCoverageThresholdNotReached = 14;

    public static AnalysisGap? GetGap(TestRun? testRun, int? exitCode)
    {
        if (testRun is not { Runner: TestRunner.Mtp })
            return null;

        return exitCode switch
        {
            null or Success or MtpTestsFailed or MtpCoverageThresholdNotReached => null,
            // The console runner of xUnit v3 exits with 1 for failed tests, while the testing platform uses 1 for unknown errors
            XunitConsoleTestsFailed when testRun.ApplicationKind == TestApplicationKind.XunitV3Console => null,
            MtpZeroTests => new AnalysisGap(AnalysisGapKind.NoTestsRan, "No tests ran. The test filter matched no tests, or the test assembly has none."),
            MtpMinimumExpectedTestsNotReached => new AnalysisGap(AnalysisGapKind.TooFewTestsRan, "Fewer tests ran than the test runner was told to expect."),
            MtpMaximumFailedTestsReached => new AnalysisGap(AnalysisGapKind.TestRunNotCompleted, "The test runner stopped before running all tests, because too many of them failed."),
            _ => new AnalysisGap(AnalysisGapKind.TestRunNotCompleted, $"The test runner did not complete the test run (exit code {exitCode}).")
        };
    }
}

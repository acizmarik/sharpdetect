// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.DependencyInjection;
using SharpDetect.E2ETests.Utils;
using SharpDetect.Plugins.DataRace.Common;
using SharpDetect.Worker;
using SharpDetect.Worker.Commands.Run;
using Xunit;
using Xunit.Abstractions;

namespace SharpDetect.E2ETests;

[Collection(CollectionName)]
public class TestProjectIntegrationTests(ITestOutputHelper testOutput)
{
    public const string CollectionName = "E2E_TestProjectIntegrationTests";

    private const string MtpRelativePath =
        "../../../../../Samples/SimpleDataRaceTestsMtp/bin/%BUILD_CONFIGURATION%/%SDK%/SimpleDataRaceTestsMtp.dll";

    private const string VsTestRelativePath =
        "../../../../../Samples/SimpleDataRaceTestsVSTest/bin/%BUILD_CONFIGURATION%/%SDK%/SimpleDataRaceTestsVSTest.dll";

    private const string XunitV3ConsoleRelativePath =
        "../../../../SharpDetect.E2ETests.Subject.XunitV3Console/bin/%BUILD_CONFIGURATION%/%SDK%/SharpDetect.E2ETests.Subject.XunitV3Console.dll";

    private const string XunitV3MtpOffRelativePath =
        "../../../../SharpDetect.E2ETests.Subject.XunitV3MtpOff/bin/%BUILD_CONFIGURATION%/%SDK%/SharpDetect.E2ETests.Subject.XunitV3MtpOff.dll";

    private const string MSTestRelativePath =
        "../../../../SharpDetect.E2ETests.Subject.MSTest/bin/%BUILD_CONFIGURATION%/%SDK%/SharpDetect.E2ETests.Subject.MSTest.dll";

    private const string NUnitRelativePath =
        "../../../../SharpDetect.E2ETests.Subject.NUnit/bin/%BUILD_CONFIGURATION%/%SDK%/SharpDetect.E2ETests.Subject.NUnit.dll";

    private const string XunitV3RelativePath =
        "../../../../SharpDetect.E2ETests.Subject.XunitV3/bin/%BUILD_CONFIGURATION%/%SDK%/SharpDetect.E2ETests.Subject.XunitV3.dll";

    private static readonly string[] SkipSystemAssemblies = [ .. WellKnownModules.SystemAndTestFrameworksModulePrefixes, "Newtonsoft." ];

    [Theory]
    [InlineData(MtpRelativePath, "/*/*/*/RaceFact")]
    [InlineData(VsTestRelativePath, "FullyQualifiedName~RaceFact")]
    [InlineData(XunitV3RelativePath, "/*/*/*/RaceFact")]
    [InlineData(XunitV3ConsoleRelativePath, "/*/*/*/RaceFact")]
    [InlineData(XunitV3MtpOffRelativePath, "/*/*/*/RaceFact")]
    [InlineData(MSTestRelativePath, "FullyQualifiedName~RaceFact")]
    [InlineData(NUnitRelativePath, "FullyQualifiedName~RaceFact")]
    public Task DetectedRunner_RaceFact_Detects_Race(string relativePath, string filter)
        => RunAndAssert(relativePath, filter, expectRace: true);

    [Theory]
    [InlineData(MtpRelativePath, "/*/*/*/CleanFact")]
    [InlineData(VsTestRelativePath, "FullyQualifiedName~CleanFact")]
    [InlineData(XunitV3RelativePath, "/*/*/*/CleanFact")]
    [InlineData(XunitV3ConsoleRelativePath, "/*/*/*/CleanFact")]
    [InlineData(XunitV3MtpOffRelativePath, "/*/*/*/CleanFact")]
    [InlineData(MSTestRelativePath, "FullyQualifiedName~CleanFact")]
    [InlineData(NUnitRelativePath, "FullyQualifiedName~CleanFact")]
    public Task DetectedRunner_CleanFact_Detects_No_Race(string relativePath, string filter)
        => RunAndAssert(relativePath, filter, expectRace: false);

    [Theory]
    [InlineData(MtpRelativePath, "/*/*/*/NoSuchFact")]
    [InlineData(XunitV3RelativePath, "/*/*/*/NoSuchFact")]
    [InlineData(MSTestRelativePath, "FullyQualifiedName~NoSuchFact")]
    [InlineData(NUnitRelativePath, "FullyQualifiedName~NoSuchFact")]
    public async Task Mtp_FilterMatchingNoTests_ReportsNoTestsRan(string relativePath, string filter)
    {
        // Arrange
        using var services = E2ETestBuilder
            .ForSubject(subjectArgs: string.Empty)
            .WithCustomTarget(
                relativeAssemblyPath: relativePath,
                kind: TargetKind.TestAssembly,
                test: new TestTargetConfigurationArgs(runner: TestRunner.Mtp, filter: filter))
            .WithTestPlugin(typeof(TestFastTrackPlugin).FullName!)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = SkipSystemAssemblies })
            .Build("net10.0", testOutput, TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled());
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Act
        var outcome = await analysisWorker.ExecuteAsync(CancellationToken.None);

        // Assert
        var gap = Assert.Single(outcome.Gaps);
        Assert.Equal(AnalysisGapKind.NoTestsRan, gap.Kind);
    }

    [Fact]
    public async Task Mtp_RunnerRejectingTheCommandLine_ReportsIncompleteTestRun()
    {
        // Arrange
        using var services = E2ETestBuilder
            .ForSubject(subjectArgs: string.Empty)
            .WithCustomTarget(
                relativeAssemblyPath: MtpRelativePath,
                kind: TargetKind.TestAssembly,
                test: new TestTargetConfigurationArgs(additionalRunnerArgs: ["--no-such-option"]))
            .WithTestPlugin(typeof(TestFastTrackPlugin).FullName!)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = SkipSystemAssemblies })
            .Build("net10.0", testOutput, TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled());
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Act
        var outcome = await analysisWorker.ExecuteAsync(CancellationToken.None);

        // Assert
        var gap = Assert.Single(outcome.Gaps);
        Assert.Equal(AnalysisGapKind.TestRunNotCompleted, gap.Kind);
    }

    private async Task RunAndAssert(string relativePath, string filter, bool expectRace)
    {
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject(subjectArgs: string.Empty)
            .WithCustomTarget(
                relativeAssemblyPath: relativePath,
                kind: TargetKind.TestAssembly,
                test: new TestTargetConfigurationArgs(filter: filter))
            .WithTestPlugin(typeof(TestFastTrackPlugin).FullName!)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = SkipSystemAssemblies })
            .Build("net10.0", testOutput, additionalData);
        var plugin = services.GetRequiredService<TestFastTrackPlugin>();
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        var outcome = await analysisWorker.ExecuteAsync(CancellationToken.None);

        var subjectReports = plugin.GetSubjectReports().ToList();
        if (expectRace)
        {
            Assert.NotEmpty(subjectReports);
            Assert.Equal(plugin.ReportCategory, subjectReports[0].Category);
        }
        else
        {
            Assert.Empty(outcome.Gaps);
            Assert.Empty(subjectReports);
        }
    }
}

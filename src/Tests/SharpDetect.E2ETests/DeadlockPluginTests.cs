// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.DependencyInjection;
using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;
using SharpDetect.Core.Reporting;
using SharpDetect.Core.Reporting.Model;
using SharpDetect.E2ETests.Utils;
using SharpDetect.Worker;
using Xunit;
using Xunit.Abstractions;

namespace SharpDetect.E2ETests;

[Collection(CollectionName)]
public class DeadlockPluginTests(ITestOutputHelper testOutput)
{
    public const string CollectionName = "E2E_DeadlockPluginTests";
    private const string DefaultSynchronizationMutexName = "SharpDetect_E2E_Tests";
    private const string ExternalDeadlockPluginTypeName = "SharpDetect.Plugins.Deadlock.DeadlockPlugin";

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public async Task DeadlockPlugin_NoDeadlock(string sdk)
    {
        // Arrange
        using var services = E2ETestBuilder
            .ForSubject("Test_NoDeadlock")
            .WithExternalPlugin(ExternalDeadlockPluginTypeName)
            .Build(sdk, testOutput);
        var plugin = services.GetRequiredService<IPlugin>();
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        var outcome = await analysisWorker.ExecuteAsync(CancellationToken.None);
        var report = plugin.CreateDiagnostics().GetAllReports().FirstOrDefault();

        // Assert
        Assert.Empty(outcome.Gaps);
        Assert.Null(report);
    }

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectMonitorDeadlock(string sdk)
        => CanDetectDeadlock("Test_Deadlock_SimpleDeadlock_UsingMonitor", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.Net9AndAbove), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectLockDeadlock(string sdk)
        => CanDetectDeadlock("Test_Deadlock_SimpleDeadlock_UsingLock", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectReaderWriterLockSlimWriteLockDeadlock(string sdk)
        => CanDetectDeadlock("Test_Deadlock_SimpleDeadlock_UsingReaderWriterLockSlimWriteLocks", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public async Task DeadlockPlugin_ReaderWriterLockSlimReadLocksInOppositeOrder_IsNotADeadlock(string sdk)
    {
        // Arrange
        using var services = E2ETestBuilder
            .ForSubject("Test_NoDeadlock_ReaderWriterLockSlimReadLocksInOppositeOrder")
            .WithExternalPlugin(ExternalDeadlockPluginTypeName)
            .Build(sdk, testOutput);
        var plugin = services.GetRequiredService<IPlugin>();
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var report = plugin.CreateDiagnostics().GetAllReports().FirstOrDefault();

        // Assert
        Assert.Null(report);
    }

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectThreadJoinDeadlock(string sdk)
        => CanDetectDeadlock("Test_Deadlock_ThreadJoinDeadlock", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectMixedDeadlock(string sdk)
        => CanDetectDeadlock("Test_Deadlock_MixedMonitorAndThreadJoinDeadlock", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public async Task DeadlockPlugin_ThreeThreadLockCycle_ReportsWaitEdges(string sdk)
    {
        // Act
        var report = await DetectDeadlock("Test_Deadlock_ThreeThreadLockCycle", sdk);

        // Assert
        var threads = report.GetReportedThreads().ToArray();
        Assert.Equal(3, threads.Length);
        AssertBlockedOn("TEST_Thread1", "TEST_Thread2");
        AssertBlockedOn("TEST_Thread2", "TEST_Thread3");
        AssertBlockedOn("TEST_Thread3", "TEST_Thread1");

        void AssertBlockedOn(string blockedThread, string ownerThread)
        {
            var thread = Assert.Single(threads, t => t.Name.EndsWith($"({blockedThread})"));
            Assert.True(report.TryGetReportReason(thread, out var reason));
            Assert.EndsWith($"({ownerThread})", reason!);
        }
    }

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectDeadlockAfterReentrantMonitorExit(string sdk)
        => CanDetectDeadlock("Test_Deadlock_AfterReentrantMonitorExit", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectDeadlockAfterMonitorWaitInReentrantLock(string sdk)
        => CanDetectDeadlock("Test_Deadlock_AfterMonitorWaitInReentrantLock", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public Task DeadlockPlugin_CanDetectDeadlockAfterReaderWriterLockSlimDowngrade(string sdk)
        => CanDetectDeadlock("Test_Deadlock_AfterReaderWriterLockSlimDowngrade", sdk);

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public async Task DeadlockPlugin_JoinExitedThreadThatWaitedForLock_IsNotADeadlock(string sdk)
    {
        // Arrange
        var mutexName = $"SharpDetect_E2E_Deadlock_{Guid.NewGuid():N}";
        using var services = E2ETestBuilder
            .ForSubject("Test_NoDeadlock_JoinExitedThreadThatWaitedForLock")
            .WithPlugin<TestDeadlockPlugin>()
            .WithTargetEnvironmentVariables(new KeyValuePair<string, string>("SHARPDETECT_DEADLOCK_MUTEX", mutexName))
            .Build(sdk, testOutput);
        using var mutex = new Mutex(initiallyOwned: true, mutexName);
        var plugin = services.GetRequiredService<TestDeadlockPlugin>();
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();
        plugin.ThreadDestroyed += threadName =>
        {
            if (threadName.EndsWith("(TEST_ExitedThread)"))
                mutex.ReleaseMutex();
        };

        // Execute
        var outcome = await analysisWorker.ExecuteAsync(CancellationToken.None);
        var report = plugin.CreateDiagnostics().GetAllReports().FirstOrDefault();

        // Assert
        Assert.Empty(outcome.Gaps);
        Assert.Null(report);
    }

    [Theory]
    [MemberData(nameof(SdkVersions.Net10Only), MemberType = typeof(SdkVersions))]
    public async Task DeadlockPlugin_CanRenderReport(string sdk)
    {
        // Arrange
        var timeProvider = new TestTimeProvider(DateTimeOffset.MinValue);
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject("Test_Deadlock_SimpleDeadlock_UsingLock")
            .WithExternalPlugin(ExternalDeadlockPluginTypeName)
            .WithRenderReport()
            .Build(sdk, testOutput, additionalData, timeProvider);
        var plugin = services.GetRequiredService<IPlugin>();
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();
        var reportRenderer = services.GetRequiredService<IReportSummaryRenderer>();
        var reportWriter = services.GetRequiredService<IReportSummaryWriter>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var summary = plugin.CreateDiagnostics();
        var context = new SummaryRenderingContext(summary, plugin, plugin.ReportTemplates, ConfigurationJson: string.Empty, AnalysisWarnings: []);
        var exception = await Record.ExceptionAsync(() => reportWriter.Write(context, reportRenderer, CancellationToken.None));

        // Assert
        Assert.Null(exception);
    }

    private Task CanDetectDeadlock(string subjectArgs, string sdk)
        => DetectDeadlock(subjectArgs, sdk);

    private async Task<Report> DetectDeadlock(string subjectArgs, string sdk)
    {
        // Arrange
        var mutexName = $"SharpDetect_E2E_Deadlock_{Guid.NewGuid():N}";
        using var services = E2ETestBuilder
            .ForSubject(subjectArgs)
            .WithPlugin<TestDeadlockPlugin>()
            .WithTargetEnvironmentVariables(new KeyValuePair<string, string>("SHARPDETECT_DEADLOCK_MUTEX", mutexName))
            .Build(sdk, testOutput);
        using var mutex = new Mutex(initiallyOwned: true, mutexName);
        var plugin = services.GetRequiredService<TestDeadlockPlugin>();
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();
        StackTraceSnapshotRecordedEvent[]? snapshots = null;
        plugin.StackTraceSnapshotsCreated += e =>
        {
            snapshots = e.Args.Snapshots;
            mutex.ReleaseMutex();
        };

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var report = plugin.CreateDiagnostics().GetAllReports().FirstOrDefault();

        // Assert
        Assert.NotNull(report);
        Assert.Equal(plugin.ReportCategory, report.Category);
        Assert.StartsWith("Deadlock between ", report.Title);
        Assert.All(report.GetReportedThreads(), thread =>
        {
            Assert.True(report.TryGetReportReason(thread, out var reason));
            Assert.StartsWith("Waits for ", reason);
        });
        Assert.NotNull(snapshots);
        Assert.NotEmpty(snapshots);
        Assert.All(snapshots, snapshot => Assert.NotEmpty(snapshot.ModuleIds));
        return report;
    }
}

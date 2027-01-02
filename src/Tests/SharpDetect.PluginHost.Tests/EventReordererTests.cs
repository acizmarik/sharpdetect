// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;
using SharpDetect.PluginHost.Services.Pipeline;
using Xunit;

namespace SharpDetect.PluginHost.Tests;

public class EventReordererTests
{
    private const uint T1 = 1;
    private const uint T2 = 2;
    private const uint T3 = 3;
    private const uint TReaper = 9;
    private const nuint L1 = 0x1000;
    private const nuint L2 = 0x1001;
    private const nuint Task1 = 0x2000;
    private const nuint Task2 = 0x2001;
    private const nuint Task3 = 0x2002;

    private static EventReorderer Build(out EventRecorder recorder)
    {
        recorder = new EventRecorder();
        return new EventReorderer(recorder.ProcessEvent, NullLogger<EventReorderer>.Instance);
    }

    private static EventReorderer Build(out EventRecorder recorder, out CapturingLogger<EventReorderer> logger)
    {
        recorder = new EventRecorder();
        logger = new CapturingLogger<EventReorderer>();
        return new EventReorderer(recorder.ProcessEvent, logger);
    }

    [Fact]
    public void EventReorderer_AcquireResultAfterReleaseEnter_NotDeferred()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1)); // releases shadow
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        var kinds = recorder.Dispatched.Select(ClassifyDispatched).ToArray();
        
        // Assert
        Assert.Equal(new[]
        {
            (T1, RecordedEventType.LockAcquire),
            (T2, RecordedEventType.LockAcquire),
            (T2, RecordedEventType.LockAcquireResult),
            (T2, RecordedEventType.InstanceFieldRead),
            (T2, RecordedEventType.LockRelease),
            (T1, RecordedEventType.LockAcquireResult),
            (T1, RecordedEventType.InstanceFieldRead),
            (T2, RecordedEventType.LockReleaseResult),
        }, kinds);
    }

    [Fact]
    public void EventReorderer_ReentrantLocking_NotDeferred_NotReordered()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));

        // Assert
        Assert.Equal(8, recorder.Dispatched.Count);
        Assert.All(recorder.Dispatched, e => Assert.Equal(T1, e.Metadata.Tid.Value));
    }

    [Fact]
    public void EventReorderer_FailedTryEnter_NotDeferred_NotReordered()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockTryAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T2, RecordedEventType.LockAcquireResult, success: false));

        // Assert
        Assert.Equal(4, recorder.Dispatched.Count);
        Assert.Equal((T2, RecordedEventType.LockAcquireResult), ClassifyDispatched(recorder.Dispatched[^1]));
    }

    [Fact]
    public void EventReorderer_MultipleWaiters_DrainInFifoOrder()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [1st in wake queue]
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult)); // deferred [2nd in wake queue]
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // wakes T2
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        var t1ReleaseEnter = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T1, RecordedEventType.LockRelease));
        var firstT2Acq = recorder.Dispatched.FindIndex(e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));

        // Assert
        Assert.True(firstT2Acq > t1ReleaseEnter, "T2's acquire result should dispatch after T1's release enter");
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_CascadingDefer_DrainedAcquireDefersAgainOnAnotherLock()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L2));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [waiting on T1 to release L1]
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L2));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [waiting on T3 to release L2]
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult)); // wakes T2 to acquire L1
        var t2Acquires = recorder.Dispatched.Where(e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e)).ToList();
        Assert.Single(t2Acquires);
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockRelease, L2));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockReleaseResult)); // wakes T2 to acquire L2
        t2Acquires = recorder.Dispatched.Where(e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e)).ToList();
        Assert.Equal(2, t2Acquires.Count);
    }

    [Fact]
    public void EventReorderer_TaskJoin_DeferredUntilTaskComplete()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.TaskJoinFinish)); // deferred [wait on task complete]
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T1)); // also deferred
        Assert.DoesNotContain(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.TaskComplete)); // wake up
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
    }

    [Fact]
    public void EventReorderer_TaskComplete_Unwound_ReleasesJoinWaiters()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.TaskJoinFinish)); // deferred [wait on task complete]
        Assert.DoesNotContain(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
        reorderer.ProcessEvent(SyncEventBuilder.Unwound(T2, RecordedEventType.TaskComplete)); // faulted body completes
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
    }

    [Fact]
    public void EventReorderer_AcquireUnwound_PopsTarget_SoLaterTaskCompletePopsCorrectTarget()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.TaskJoinFinish)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Unwound(T1, RecordedEventType.LockAcquireResult)); // must drop L1 target
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.TaskComplete));
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T2 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
    }

    [Fact]
    public void EventReorderer_AcquireUnwound_DoesNotHoldLock()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Unwound(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        Assert.Contains(recorder.Dispatched, e => ClassifyDispatched(e) == (T2, RecordedEventType.LockAcquireResult));
    }

    [Fact]
    public void EventReorderer_MonitorWaitUnwound_PopsTarget_SoLaterTaskCompletePopsCorrectTarget()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.TaskJoinFinish)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Unwound(T1, RecordedEventType.MonitorWaitResult)); // must drop L1 target
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.TaskComplete));
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T2 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
    }

    [Fact]
    public void EventReorderer_MonitorWaitUnwound_ReacquiresShadowLockForOwner()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.Unwound(T1, RecordedEventType.MonitorWaitResult)); // reacquires for T1, then throws
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult));
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_MonitorWaitUnwound_AfterReleaseEnter_NotDeferred()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1)); // releases shadow
        reorderer.ProcessEvent(SyncEventBuilder.Unwound(T1, RecordedEventType.MonitorWaitResult)); // reacquires immediately
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        Assert.Equal(8, recorder.Dispatched.Count);
        var releaseEnter = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T2, RecordedEventType.LockRelease));
        var waitResult = recorder.Dispatched.FindIndex(e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodUnwoundRecordedEvent)?.Interpretation == (ushort)RecordedEventType.MonitorWaitResult);
        Assert.True(waitResult > releaseEnter, "T1's unwound wait result should dispatch after T2's release enter");
    }

    [Fact]
    public void EventReorderer_TaskJoin_QueuesSubsequentPlainMethodExitOnSameThread()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.TaskJoinFinish)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.MethodExit)); // must also defer
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.TaskComplete)); // wake T1

        // Assert
        var t1Exits = recorder.Dispatched
            .Where(e => e.Metadata.Tid.Value == T1 && e.EventArgs is MethodExitRecordedEvent)
            .Select(e => (RecordedEventType)((MethodExitRecordedEvent)e.EventArgs).Interpretation)
            .ToArray();
        Assert.Equal(new[]
        {
            RecordedEventType.TaskJoinFinish,
            RecordedEventType.MethodExit,
        }, t1Exits);
    }

    [Fact]
    public void EventReorderer_MonitorWait_ReleasesAndReacquires()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.MonitorWaitResult, true));

        // Assert
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            ClassifyDispatched(e) == (T1, RecordedEventType.MonitorWaitResult));
    }
    
    [Fact]
    public void EventReorderer_MonitorWaitResultAfterReleaseEnter_NotDeferred()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1)); // releases shadow
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.MonitorWaitResult, true)); // reacquires immediately
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));

        // Assert
        Assert.Equal(8, recorder.Dispatched.Count);
        var releaseEnter = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T2, RecordedEventType.LockRelease));
        var waitResult = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T1, RecordedEventType.MonitorWaitResult));
        Assert.True(waitResult > releaseEnter, "T1's wait result should dispatch after T2's release enter");
    }

    [Fact]
    public void EventReorderer_FailedMonitorWaitResultAfterReleaseEnter_NotDeferred()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1)); // releases shadow
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.MonitorWaitResult, false)); // wait timeout still reacquires immediately
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));

        // Assert
        Assert.Equal(8, recorder.Dispatched.Count);
        var releaseEnter = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T2, RecordedEventType.LockRelease));
        var waitResult = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T1, RecordedEventType.MonitorWaitResult));
        Assert.True(waitResult > releaseEnter, "T1's wait result should dispatch after T2's release enter");
    }

    [Fact]
    public void EventReorderer_FailedMonitorWait_ReacquiresShadowLockForOwner()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.MonitorWaitResult, false));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult));
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_AbandonedLock_ReleasesAndWakesWaiters()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T1));

        // Assert
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T2 &&
            (e.EventArgs as MethodExitRecordedEvent)?.Interpretation == (ushort)RecordedEventType.LockAcquireResult);
    }

    [Fact]
    public void EventReorderer_MonitorWaitReentrancy_RestoresOwnedDepth()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.MonitorWaitResult, true));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult));
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_MonitorWaitWithoutOwnership_DispatchesWithoutCorruptingShadow()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorWaitAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.MonitorWaitResult, false));
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 && ClassifyDispatched(e) == (T1, RecordedEventType.MonitorWaitAttempt));
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 && ClassifyDispatched(e) == (T1, RecordedEventType.MonitorWaitResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult));

        // Assert
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_PulseOne_PassThrough()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.MonitorPulseOneAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.MonitorPulseOneResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));

        // Assert
        Assert.Equal(6, recorder.Dispatched.Count);
        Assert.Equal((T1, RecordedEventType.MonitorPulseOneAttempt), ClassifyDispatched(recorder.Dispatched[2]));
        Assert.Equal((T1, RecordedEventType.MonitorPulseOneResult), ClassifyDispatched(recorder.Dispatched[3]));
    }

    [Fact]
    public void EventReorderer_ThreadJoin_PassThrough()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.ThreadJoinAttempt, L1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.ThreadJoinResult, true));

        // Assert
        Assert.Equal(2, recorder.Dispatched.Count);
        Assert.Equal((T1, RecordedEventType.ThreadJoinAttempt), ClassifyDispatched(recorder.Dispatched[0]));
        Assert.Equal((T1, RecordedEventType.ThreadJoinResult), ClassifyDispatched(recorder.Dispatched[1]));
    }

    [Fact]
    public void EventReorderer_UnobservedTaskJoin_PassThrough()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task2));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.TaskJoinFinish, true));

        // Assert
        Assert.Equal(2, recorder.Dispatched.Count);
        Assert.Equal((T1, RecordedEventType.TaskJoinFinish), ClassifyDispatched(recorder.Dispatched[1]));
    }

    [Fact]
    public void EventReorderer_FailedTaskJoin_NotDeferred()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.TaskJoinFinish, false));

        // Assert
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitWithArgumentsRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_PurgesDestroyedFromLockWaiterQueue()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [1st in wake queue]
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult)); // deferred [2nd in wake queue]
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T2, TReaper)); // dead before being woken; destroy fires from a different thread
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult)); // would have woken T2 — must now wake T3

        // Assert
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_OwnedTask_CompletesAndDrainsJoiners()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.TaskJoinFinish, true)); // deferred
        Assert.DoesNotContain(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitWithArgumentsRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T2));

        // Assert
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitWithArgumentsRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_DrainsAllPendingEventsOfWokenThread()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // also deferred behind T2's BlockedOn
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T1));

        // Assert
        var t2Events = recorder.Dispatched
            .Where(e => e.Metadata.Tid.Value == T2)
            .Select(ClassifyDispatched)
            .ToArray();
        Assert.Equal(new[]
        {
            (T2, RecordedEventType.LockAcquire),
            (T2, RecordedEventType.LockAcquireResult),
            (T2, RecordedEventType.InstanceFieldRead),
        }, t2Events);
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_WithNonEmptyPendingQueue_LogsError()
    {
        // Arrange
        var reorderer = Build(out _, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // also deferred behind T2's BlockedOn
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T2, TReaper)); // destroyed while still blocked with a pending queue

        // Assert
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Error && e.Message.Contains("destroyed with") && e.Message.Contains("(lock)"));
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_SelfEmittedWhileBlocked_AbandonsOwnedLock_NoResidualGcWarning()
    {
        // Arrange
        var reorderer = Build(out var recorder, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L2));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // T2 blocked on L1
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T2));
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, L2)); // L2 collected once T2 is gone

        // Assert
        Assert.Contains(recorder.Dispatched, e => e.EventArgs is ThreadDestroyRecordedEvent);
        Assert.DoesNotContain(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("garbage collected with residual state"));
    }

    [Fact]
    public void EventReorderer_ThreadDestroy_ParentWithDeferredThreadStartCore_DrainsBlockedChild()
    {
        // Arrange
        var reorderer = Build(out var recorder, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // T2 blocked on L1
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.ThreadStartCore, T3)); // deferred in T2's pending queue
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.ThreadStartCallback, T3)); // child defers awaiting parent's core
        Assert.DoesNotContain(recorder.Dispatched, e => ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        reorderer.ProcessEvent(SyncEventBuilder.ThreadDestroy(T2, TReaper)); // parent dies; its dropped queue takes ThreadStartCore with it

        // Assert: the child is rescued and drains instead of blocking forever
        Assert.Contains(recorder.Dispatched, e => ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("waking blocked child"));
    }

    [Fact]
    public void EventReorderer_GarbageCollected_CleanLock_RemovesShadowAndForwardsEvent()
    {
        // Arrange
        var reorderer = Build(out var recorder, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        Assert.Equal(1, reorderer.ShadowLockCount);
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, L1));

        // Assert
        Assert.Equal(0, reorderer.ShadowLockCount);
        Assert.Contains(recorder.Dispatched, e => e.EventArgs is GarbageCollectedTrackedObjectsRecordedEvent);
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public void EventReorderer_GarbageCollected_CleanTask_RemovesShadowAndForwardsEvent()
    {
        // Arrange
        var reorderer = Build(out var recorder, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.TaskComplete));
        Assert.Equal(1, reorderer.ShadowTaskCount);
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, Task1));

        // Assert
        Assert.Equal(0, reorderer.ShadowTaskCount);
        Assert.Contains(recorder.Dispatched, e => e.EventArgs is GarbageCollectedTrackedObjectsRecordedEvent);
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public void EventReorderer_GarbageCollected_MixedObjects_RemovesAllMatchingShadows()
    {
        // Arrange
        var reorderer = Build(out _, out _);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.TaskComplete));
        Assert.Equal(1, reorderer.ShadowLockCount);
        Assert.Equal(1, reorderer.ShadowTaskCount);
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, L1, Task1));

        // Assert
        Assert.Equal(0, reorderer.ShadowLockCount);
        Assert.Equal(0, reorderer.ShadowTaskCount);
    }

    [Fact]
    public void EventReorderer_GarbageCollected_LockWithWaiters_DrainsWaiters()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // also deferred behind T2's BlockedOn
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, L1)); // owner's release was never observed

        // Assert
        var t2Events = recorder.Dispatched
            .Where(e => e.Metadata.Tid.Value == T2)
            .Select(ClassifyDispatched)
            .ToArray();
        Assert.Equal(new[]
        {
            (T2, RecordedEventType.LockAcquire),
            (T2, RecordedEventType.LockAcquireResult),
            (T2, RecordedEventType.InstanceFieldRead),
        }, t2Events);
    }

    [Fact]
    public void EventReorderer_GarbageCollected_TaskWithJoiners_DrainsJoiners()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.TaskJoinStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.TaskJoinFinish, true)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T1)); // also deferred behind T1's BlockedOn
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, Task1)); // task's completion was never observed

        // Assert
        Assert.Contains(recorder.Dispatched, e =>
            e.Metadata.Tid.Value == T1 &&
            (e.EventArgs as MethodExitWithArgumentsRecordedEvent)?.Interpretation == (ushort)RecordedEventType.TaskJoinFinish);
        Assert.Contains(recorder.Dispatched, e => ClassifyDispatched(e) == (T1, RecordedEventType.InstanceFieldRead));
    }

    [Fact]
    public void EventReorderer_LargePendingQueue_LogsWarningWithBlockTargetKind()
    {
        // Arrange
        var reorderer = Build(out _, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [1]
        for (var i = 0; i < 63; i++)
            reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // deferred [2..64]

        // Assert
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("(lock)"));
    }

    [Fact]
    public void EventReorderer_GarbageCollected_LockWithOwner_LogsWarning()
    {
        // Arrange
        var reorderer = Build(out _, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, L1));

        // Assert
        Assert.Equal(0, reorderer.ShadowLockCount);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Lock"));
    }

    [Fact]
    public void EventReorderer_GarbageCollected_TaskNotCompleted_LogsWarning()
    {
        // Arrange
        var reorderer = Build(out _, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.TaskStart, Task1));
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, Task1));

        // Assert
        Assert.Equal(0, reorderer.ShadowTaskCount);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Task"));
    }

    [Fact]
    public void EventReorderer_GarbageCollected_UnknownObject_NoOp()
    {
        // Arrange
        var reorderer = Build(out var recorder, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.GarbageCollected(TReaper, L1, Task1));

        // Assert
        Assert.Equal(0, reorderer.ShadowLockCount);
        Assert.Equal(0, reorderer.ShadowTaskCount);
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
        Assert.Contains(recorder.Dispatched, e => e.EventArgs is GarbageCollectedTrackedObjectsRecordedEvent);
    }

    [Fact]
    public void EventReorderer_ThreadStartCore_NotBlocked_ThreadStartCallback_ProcessedImmediately()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.ThreadStartCore, T3));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.ThreadStartCallback, T3));
        Assert.Contains(recorder.Dispatched, e =>
            ClassifyDispatched(e) == (T1, RecordedEventType.ThreadStartCore));
        Assert.Contains(recorder.Dispatched, e =>
            ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        var coreIdx = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T1, RecordedEventType.ThreadStartCore));
        var callbackIdx = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        Assert.True(coreIdx < callbackIdx);
    }

    [Fact]
    public void EventReorderer_ThreadStartCallback_DeferredUntilParentThreadStartCoreProcessed()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.ThreadStartCore, T3));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.ThreadStartCallback, T3));
        Assert.DoesNotContain(recorder.Dispatched, e =>
            ClassifyDispatched(e) == (T2, RecordedEventType.ThreadStartCore));
        Assert.DoesNotContain(recorder.Dispatched, e =>
            ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        Assert.Contains(recorder.Dispatched, e =>
            ClassifyDispatched(e) == (T2, RecordedEventType.ThreadStartCore));
        Assert.Contains(recorder.Dispatched, e =>
            ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        var coreIdx = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T2, RecordedEventType.ThreadStartCore));
        var callbackIdx = recorder.Dispatched.FindIndex(e => ClassifyDispatched(e) == (T3, RecordedEventType.ThreadStartCallback));
        Assert.True(coreIdx < callbackIdx);
    }

    [Fact]
    public void EventReorderer_FailedTryEnterViaByRef_NotDeferred_NotReordered()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockTryAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithByRefSuccess(T2, RecordedEventType.LockAcquireResult, success: false));

        // Assert
        Assert.Equal(4, recorder.Dispatched.Count);
        Assert.Equal((T2, RecordedEventType.LockAcquireResult), ClassifyDispatched(recorder.Dispatched[^1]));
    }

    [Fact]
    public void EventReorderer_FailedTryEnterViaByRef_DoesNotCreatePhantomOwner()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockTryAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithByRefSuccess(T2, RecordedEventType.LockAcquireResult, success: false));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult));

        // Assert
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_SuccessfulTryEnterViaByRef_IsDeferred_IsReordered()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockTryAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.ExitWithByRefSuccess(T2, RecordedEventType.LockAcquireResult, success: true)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // wakes T2
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));

        // Assert
        var kinds = recorder.Dispatched.Select(ClassifyDispatched).ToArray();
        Assert.Equal(new[]
        {
            (T1, RecordedEventType.LockAcquire),
            (T1, RecordedEventType.LockAcquireResult),
            (T2, RecordedEventType.LockTryAcquire),
            (T1, RecordedEventType.LockRelease),
            (T2, RecordedEventType.LockAcquireResult),
            (T2, RecordedEventType.InstanceFieldRead),
            (T1, RecordedEventType.LockReleaseResult),
        }, kinds);
    }

    [Fact]
    public void EventReorderer_ReleaseEnter_WakesWaiter_WithoutReleaseResult()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [T1 owns]
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // also deferred
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // wakes T2; ReleaseResult never arrives
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
        Assert.Contains(recorder.Dispatched, e => ClassifyDispatched(e) == (T2, RecordedEventType.InstanceFieldRead));
    }

    [Fact]
    public void EventReorderer_ReentrantRelease_OnlyLastReleaseEnterWakesWaiter()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult)); // depth 2
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // depth 2 -> 1
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // depth 1 -> 0, wakes T2
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_ReleaseEnterFromNonOwner_IsNoOp()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockRelease, L1)); // non-owner; must not free the shadow
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T3, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T3, RecordedEventType.LockAcquireResult)); // deferred [T1 still owns]
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // owner releases, wakes T3
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T3 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_ExitIfLockTaken_FlagFalse_DoesNotReleaseShadow()
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act & Assert
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTargetAndFlag(T1, RecordedEventType.LockRelease, L1, flag: false)); // lockTaken == false
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockReleaseResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [shadow still owned]
        Assert.DoesNotContain(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTargetAndFlag(T1, RecordedEventType.LockRelease, L1, flag: true)); // wakes T2
        Assert.Contains(recorder.Dispatched, e => e.Metadata.Tid.Value == T2 && IsAcquireResult(e));
    }

    [Fact]
    public void EventReorderer_Dispose_WithUndeliveredDeferredEvents_LogsError()
    {
        // Arrange
        var reorderer = Build(out _, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred, never delivered
        reorderer.Dispose();

        // Assert
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("(lock)"));
    }

    [Fact]
    public void EventReorderer_LargePendingQueue_WarningsBackOffExponentially()
    {
        // Arrange
        var reorderer = Build(out _, out var logger);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred [1]
        for (var i = 0; i < 255; i++)
            reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // deferred [2..256]

        // Assert: warned at 64, 128 and 256 deferred events only
        Assert.Equal(3, logger.Entries.Count(e => e.Level == LogLevel.Warning && e.Message.Contains("pending queue")));
    }

    public static TheoryData<RecordedEvent> ProcessWideMetadataEvents => new()
    {
        SyncEventBuilder.FieldAccessInstrumentation(T2, instrumentationId: 1),
        SyncEventBuilder.AssemblyLoad(T2),
        SyncEventBuilder.ModuleLoad(T2),
        SyncEventBuilder.MethodWrapperInjection(T2)
    };

    [Theory]
    [MemberData(nameof(ProcessWideMetadataEvents))]
    public void EventReorderer_ProcessWideMetadata_OnBlockedThread_NotDeferred(RecordedEvent metadataEvent)
    {
        // Arrange
        var reorderer = Build(out var recorder);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T2)); // deferred
        var state = reorderer.ProcessEvent(metadataEvent);
        reorderer.ProcessEvent(SyncEventBuilder.FieldRead(T1)); // may already depend on the metadata
        var dispatchedWhileBlocked = recorder.Dispatched.ToArray();
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // unblocks T2

        // Assert
        Assert.Equal(RecordedEventState.Executed, state);
        Assert.Same(metadataEvent, dispatchedWhileBlocked[^2]);
        Assert.Equal((T1, RecordedEventType.InstanceFieldRead), ClassifyDispatched(dispatchedWhileBlocked[^1]));
        Assert.Single(recorder.Dispatched, metadataEvent);
        Assert.Equal(new[]
        {
            (T1, RecordedEventType.LockRelease),
            (T2, RecordedEventType.LockAcquireResult),
            (T2, RecordedEventType.InstanceFieldRead),
        }, recorder.Dispatched.Skip(dispatchedWhileBlocked.Length).Select(ClassifyDispatched));
    }

    [Fact]
    public void EventReorderer_AssemblyAndModuleLoad_OnBlockedThread_KeepTheirOrder()
    {
        // Arrange
        var reorderer = Build(out var recorder);
        var assemblyLoad = SyncEventBuilder.AssemblyLoad(T2);
        var moduleLoad = SyncEventBuilder.ModuleLoad(T2);

        // Act
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T2, RecordedEventType.LockAcquire, L1));
        reorderer.ProcessEvent(SyncEventBuilder.Exit(T2, RecordedEventType.LockAcquireResult)); // deferred
        reorderer.ProcessEvent(assemblyLoad);
        reorderer.ProcessEvent(moduleLoad); // refers to the assembly
        reorderer.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, L1)); // unblocks T2

        // Assert
        Assert.Equal(
            new[] { assemblyLoad, moduleLoad },
            recorder.Dispatched.Where(e => e.EventArgs is AssemblyLoadRecordedEvent or ModuleLoadRecordedEvent));
    }

    private static (uint Tid, RecordedEventType Type) ClassifyDispatched(RecordedEvent e)
    {
        var tid = e.Metadata.Tid.Value;
        var type = e.EventArgs switch
        {
            MethodEnterWithArgumentsRecordedEvent enter => (RecordedEventType)enter.Interpretation,
            MethodExitRecordedEvent exit => (RecordedEventType)exit.Interpretation,
            MethodExitWithArgumentsRecordedEvent exit => (RecordedEventType)exit.Interpretation,
            MethodUnwoundRecordedEvent unwound => (RecordedEventType)unwound.Interpretation,
            ProfilerDestroyRecordedEvent => RecordedEventType.ProfilerDestroy,
            ThreadDestroyRecordedEvent => RecordedEventType.ThreadDestroy,
            _ => RecordedEventType.NotSpecified
        };
        return ((uint)tid, type);
    }

    private static bool IsAcquireResult(RecordedEvent e)
    {
        switch (e.EventArgs)
        {
            case MethodExitRecordedEvent exit:
            {
                var t = (RecordedEventType)exit.Interpretation;
                return t is RecordedEventType.LockAcquireResult or RecordedEventType.LockAcquireResult;
            }
            case MethodExitWithArgumentsRecordedEvent exitArg:
            {
                var t = (RecordedEventType)exitArg.Interpretation;
                return t is RecordedEventType.LockAcquireResult or RecordedEventType.LockAcquireResult;
            }
            default:
                return false;
        }
    }


}

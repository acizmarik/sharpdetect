// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.PluginHost.Services.Pipeline;
using Xunit;

namespace SharpDetect.PluginHost.Tests;

public class IgnoredLocksFilterTests
{
    private const uint T1 = 1;
    private const uint T2 = 2;
    private const nuint Lock1 = 0x1000;
    private const nuint WaitHandle1 = 0x1900;

    private readonly EventRecorder _recorder = new();
    private readonly IgnoredLocksFilter _filter;

    public IgnoredLocksFilterTests()
    {
        _filter = new IgnoredLocksFilter(_recorder.ProcessEvent);
    }

    [Fact]
    public void IgnoredLocksFilter_LockOperationsInsideIgnoredLocks_AreDiscarded()
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        AcquireAndRelease(T1);
        _filter.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.IgnoredLocksExit));

        // Assert
        Assert.Empty(_recorder.Dispatched);
    }

    [Fact]
    public void IgnoredLocksFilter_ContendedLockInsideIgnoredLocks_IsDiscarded()
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        _filter.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockAcquire, Lock1));
        _filter.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.WaitHandleWait, WaitHandle1));
        _filter.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.WaitHandleWaitResult, success: true));
        _filter.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.LockAcquireResult));
        _filter.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.LockRelease, Lock1));
        _filter.ProcessEvent(SyncEventBuilder.EnterWithTarget(T1, RecordedEventType.EventWaitHandleSet, WaitHandle1));
        _filter.ProcessEvent(SyncEventBuilder.ExitWithSuccess(T1, RecordedEventType.EventWaitHandleSetResult, success: true));
        _filter.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.IgnoredLocksExit));

        // Assert
        Assert.Empty(_recorder.Dispatched);
    }

    [Fact]
    public void IgnoredLocksFilter_OtherEventsInsideIgnoredLocks_AreForwarded()
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        _filter.ProcessEvent(SyncEventBuilder.FieldRead(T1));
        _filter.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.IgnoredLocksExit));

        // Assert
        Assert.Single(_recorder.Dispatched);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IgnoredLocksFilter_LockOperationsAfterIgnoredLocks_AreForwarded(bool isUnwound)
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        _filter.ProcessEvent(isUnwound
            ? SyncEventBuilder.Unwound(T1, RecordedEventType.IgnoredLocksExit)
            : SyncEventBuilder.Exit(T1, RecordedEventType.IgnoredLocksExit));
        AcquireAndRelease(T1);

        // Assert
        Assert.Equal(3, _recorder.Dispatched.Count);
    }

    [Fact]
    public void IgnoredLocksFilter_AfterNestedIgnoredLocks_KeepsDiscarding()
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        _filter.ProcessEvent(SyncEventBuilder.Exit(T1, RecordedEventType.IgnoredLocksExit));
        AcquireAndRelease(T1);

        // Assert
        Assert.Empty(_recorder.Dispatched);
    }

    [Fact]
    public void IgnoredLocksFilter_LockOperationsOfOtherThread_AreForwarded()
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        AcquireAndRelease(T2);

        // Assert
        Assert.Equal(3, _recorder.Dispatched.Count);
    }

    [Fact]
    public void IgnoredLocksFilter_ThreadDestroyed_ForgetsIgnoredLocks()
    {
        // Act
        _filter.ProcessEvent(SyncEventBuilder.Enter(T1, RecordedEventType.IgnoredLocksEnter));
        _filter.ProcessEvent(SyncEventBuilder.ThreadDestroy(T1));
        AcquireAndRelease(T1);

        // Assert
        Assert.Equal(4, _recorder.Dispatched.Count);
    }

    private void AcquireAndRelease(uint threadId)
    {
        _filter.ProcessEvent(SyncEventBuilder.EnterWithTarget(threadId, RecordedEventType.LockAcquire, Lock1));
        _filter.ProcessEvent(SyncEventBuilder.Exit(threadId, RecordedEventType.LockAcquireResult));
        _filter.ProcessEvent(SyncEventBuilder.EnterWithTarget(threadId, RecordedEventType.LockRelease, Lock1));
    }
}

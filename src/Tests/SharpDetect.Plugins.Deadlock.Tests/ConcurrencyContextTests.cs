// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Plugins;
using Xunit;

namespace SharpDetect.Plugins.Deadlock.Tests;

public class ConcurrencyContextTests
{
    private const uint Pid = 1;
    private static readonly ProcessThreadId Thread1 = new(Pid, new ThreadId(1));
    private static readonly ProcessThreadId Thread2 = new(Pid, new ThreadId(2));
    private static readonly ProcessTrackedObjectId Lock1 = new(Pid, new TrackedObjectId(1));
    private readonly ConcurrencyContext _context = new();

    public ConcurrencyContextTests()
    {
        _context.RecordThreadCreated(Thread1);
        _context.RecordThreadCreated(Thread2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void LockRelease_FreesLockAfterLastRelease(int depth)
    {
        Acquire(Thread1, times: depth);

        for (var i = 1; i < depth; i++)
        {
            _context.RecordLockReleaseReturned(Thread1, Lock1);
            AssertOwner(Thread1);
        }

        _context.RecordLockReleaseReturned(Thread1, Lock1);
        AssertNoOwner();
    }

    [Fact]
    public void LockRelease_ByThreadThatDoesNotOwnLock_KeepsOwner()
    {
        Acquire(Thread1);

        _context.RecordLockReleaseReturned(Thread2, Lock1);

        AssertOwner(Thread1);
    }

    [Fact]
    public void FailedLockAcquire_DoesNotChangeDepth()
    {
        Acquire(Thread1);
        _context.RecordLockAcquireCalled(Thread1, Lock1);
        _context.RecordLockAcquireReturned(Thread1, Lock1, success: false);

        _context.RecordLockReleaseReturned(Thread1, Lock1);

        AssertNoOwner();
    }

    [Fact]
    public void ObjectWait_ReleasesAllLevels()
    {
        Acquire(Thread1, times: 2);

        _context.RecordObjectWaitCalled(Thread1, Lock1);

        AssertNoOwner();
    }

    [Fact]
    public void ObjectWait_RestoresDepthOnReturn()
    {
        Acquire(Thread1, times: 2);
        _context.RecordObjectWaitCalled(Thread1, Lock1);
        Acquire(Thread2);
        _context.RecordLockReleaseReturned(Thread2, Lock1);
        _context.RecordObjectWaitReturned(Thread1, Lock1);

        _context.RecordLockReleaseReturned(Thread1, Lock1);
        AssertOwner(Thread1);

        _context.RecordLockReleaseReturned(Thread1, Lock1);
        AssertNoOwner();
    }

    [Fact]
    public void ObjectWait_ByThreadThatDoesNotOwnLock_KeepsOwner()
    {
        Acquire(Thread1);

        _context.RecordObjectWaitCalled(Thread2, Lock1);
        AssertOwner(Thread1);

        _context.RecordObjectWaitReturned(Thread2, Lock1);
        AssertOwner(Thread1);
    }

    private void Acquire(ProcessThreadId threadId, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            _context.RecordLockAcquireCalled(threadId, Lock1);
            _context.RecordLockAcquireReturned(threadId, Lock1, success: true);
        }
    }

    private void AssertOwner(ProcessThreadId expected)
    {
        Assert.True(_context.TryGetLockOwner(Lock1, out var owner));
        Assert.Equal(expected, owner);
    }

    private void AssertNoOwner() => Assert.False(_context.TryGetLockOwner(Lock1, out _));
}

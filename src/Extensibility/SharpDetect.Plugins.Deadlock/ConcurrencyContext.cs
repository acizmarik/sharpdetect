// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.CodeAnalysis;
using SharpDetect.Core.Plugins;

namespace SharpDetect.Plugins.Deadlock;

public sealed class ConcurrencyContext
{
    private readonly Dictionary<ProcessThreadId, ShadowThreadState> _threads = [];
    private readonly Dictionary<ProcessTrackedObjectId, ShadowLockOwnership> _lockOwnerships = [];

    public bool HasThread(ProcessThreadId id) => _threads.ContainsKey(id);

    public bool TryGetWaitingLock(ProcessThreadId id, [NotNullWhen(true)] out ProcessTrackedObjectId? lockId)
    {
        lockId = _threads.GetValueOrDefault(id)?.WaitingForLock;
        return lockId is not null;
    }
    
    public bool TryGetLockOwner(ProcessTrackedObjectId lockId, out ProcessThreadId owner)
    {
        var isOwned = _lockOwnerships.TryGetValue(lockId, out var ownership);
        owner = ownership.Owner;
        return isOwned;
    }
    
    public bool TryGetWaitingThread(ProcessThreadId id, [NotNullWhen(true)] out ProcessThreadId? processThreadId)
    {
        processThreadId = _threads.GetValueOrDefault(id)?.WaitingForThread;
        return processThreadId is not null;
    }
    
    public void RecordLockAcquireCalled(ProcessThreadId id, ProcessTrackedObjectId lockId)
    {
        if (_threads.TryGetValue(id, out var thread))
            thread.WaitingForLock = lockId;
    }

    public void RecordLockAcquireReturned(ProcessThreadId id, ProcessTrackedObjectId lockId, bool success)
    {
        if (!_threads.TryGetValue(id, out var thread))
            return;

        thread.WaitingForLock = null;
        if (success)
            _lockOwnerships[lockId] = new ShadowLockOwnership(id, GetRecursionDepth(id, lockId) + 1);
    }

    public void RecordLockReleaseReturned(ProcessThreadId id, ProcessTrackedObjectId lockId)
    {
        var depth = GetRecursionDepth(id, lockId);
        if (depth > 1)
            _lockOwnerships[lockId] = new ShadowLockOwnership(id, depth - 1);
        else if (depth == 1)
            _lockOwnerships.Remove(lockId);
    }
    
    public void RecordObjectWaitCalled(ProcessThreadId id, ProcessTrackedObjectId lockId)
    {
        var depth = GetRecursionDepth(id, lockId);
        if (depth == 0 || !_threads.TryGetValue(id, out var thread))
            return;

        thread.RecursionDepthBeforeWait = depth;
        _lockOwnerships.Remove(lockId);
    }
    
    public void RecordObjectWaitReturned(ProcessThreadId id, ProcessTrackedObjectId lockId)
    {
        if (!_threads.TryGetValue(id, out var thread) || thread.RecursionDepthBeforeWait is not { } depth)
            return;

        thread.RecursionDepthBeforeWait = null;
        _lockOwnerships[lockId] = new ShadowLockOwnership(id, depth);
    }
    
    public void RecordThreadCreated(ProcessThreadId id)
    {
        _threads[id] = new ShadowThreadState();
    }

    public void RecordThreadDestroyed(ProcessThreadId id)
    {
        _threads.Remove(id);
        foreach (var (lockId, ownership) in _lockOwnerships)
        {
            if (ownership.Owner == id)
                _lockOwnerships.Remove(lockId);
        }
    }
    
    public void RecordThreadJoinCalled(ProcessThreadId id, ProcessThreadId processJoiningThreadId)
    {
        if (_threads.TryGetValue(id, out var thread))
            thread.WaitingForThread = processJoiningThreadId;
    }
    
    public void RecordThreadJoinReturned(ProcessThreadId id)
    {
        if (_threads.TryGetValue(id, out var thread))
            thread.WaitingForThread = null;
    }

    private int GetRecursionDepth(ProcessThreadId id, ProcessTrackedObjectId lockId)
    {
        return _lockOwnerships.TryGetValue(lockId, out var ownership) && ownership.Owner == id
            ? ownership.RecursionDepth
            : 0;
    }

    private sealed class ShadowThreadState
    {
        public ProcessTrackedObjectId? WaitingForLock { get; set; }
        public ProcessThreadId? WaitingForThread { get; set; }
        public int? RecursionDepthBeforeWait { get; set; }
    }

    private readonly record struct ShadowLockOwnership(ProcessThreadId Owner, int RecursionDepth);
}

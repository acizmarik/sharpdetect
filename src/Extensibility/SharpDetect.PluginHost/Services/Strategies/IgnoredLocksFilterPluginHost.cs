// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;

namespace SharpDetect.PluginHost.Services.Strategies;

internal sealed class IgnoredLocksFilterPluginHost(IPluginHost inner) : IPluginHost, IDisposable
{
    private readonly Dictionary<ProcessThreadId, int> _ignoredLocksDepths = [];
    private bool _isDisposed;

    public RecordedEventState ProcessEvent(RecordedEvent recordedEvent)
    {
        if (recordedEvent.EventArgs is ICustomizableEventType { Interpretation: var interpretation })
        {
            var type = (RecordedEventType)interpretation;
            if (type is RecordedEventType.IgnoredLocksEnter)
            {
                CollectionsMarshal.GetValueRefOrAddDefault(_ignoredLocksDepths, GetThreadId(recordedEvent), out _)++;
                return RecordedEventState.Discarded;
            }

            if (type is RecordedEventType.IgnoredLocksExit)
            {
                LeaveIgnoredLocks(GetThreadId(recordedEvent));
                return RecordedEventState.Discarded;
            }

            if (_ignoredLocksDepths.Count > 0 &&
                IsPartOfLockOperation(type) &&
                _ignoredLocksDepths.ContainsKey(GetThreadId(recordedEvent)))
            {
                return RecordedEventState.Discarded;
            }
        }
        else if (recordedEvent.EventArgs is ThreadDestroyRecordedEvent destroy)
        {
            _ignoredLocksDepths.Remove(new ProcessThreadId(recordedEvent.Metadata.Pid, destroy.ThreadId));
        }

        return inner.ProcessEvent(recordedEvent);
    }

    private static ProcessThreadId GetThreadId(RecordedEvent recordedEvent)
        => new(recordedEvent.Metadata.Pid, recordedEvent.Metadata.Tid);

    private void LeaveIgnoredLocks(ProcessThreadId threadId)
    {
        ref var depth = ref CollectionsMarshal.GetValueRefOrNullRef(_ignoredLocksDepths, threadId);
        if (Unsafe.IsNullRef(ref depth))
            return;

        depth--;
        if (depth == 0)
            _ignoredLocksDepths.Remove(threadId);
    }

    // On .NET 11+, a contended lock waits for an event that the releasing thread sets
    private static bool IsPartOfLockOperation(RecordedEventType type)
        => type is
            RecordedEventType.LockAcquire or
            RecordedEventType.LockTryAcquire or
            RecordedEventType.LockAcquireResult or
            RecordedEventType.LockRelease or
            RecordedEventType.LockReleaseResult or
            RecordedEventType.WaitHandleWait or
            RecordedEventType.WaitHandleWaitResult or
            RecordedEventType.EventWaitHandleSet or
            RecordedEventType.EventWaitHandleSetResult;

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        if (inner is IDisposable disposable)
            disposable.Dispose();
    }
}

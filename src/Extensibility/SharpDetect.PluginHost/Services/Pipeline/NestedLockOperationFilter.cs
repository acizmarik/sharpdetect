// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;

namespace SharpDetect.PluginHost.Services.Pipeline;

internal sealed class NestedLockOperationFilter(RecordedEventDelegate next) : IRecordedEventPipelineStage
{
    private const ushort FirstRuntimeWithNestedLockOperations = 11;

    private enum ActiveOperation
    {
        ForwardedLockOperation,
        DiscardedLockOperation,
        WaitHandleWait
    }

    private readonly HashSet<uint> _filteredProcesses = [];
    private readonly Dictionary<ProcessThreadId, Stack<ActiveOperation>> _activeOperations = [];

    public RecordedEventState ProcessEvent(RecordedEvent recordedEvent)
    {
        var pid = recordedEvent.Metadata.Pid;
        if (recordedEvent.EventArgs is ProfilerLoadRecordedEvent { MajorVersion: >= FirstRuntimeWithNestedLockOperations })
            _filteredProcesses.Add(pid);

        if (!_filteredProcesses.Contains(pid))
            return next(recordedEvent);

        if (recordedEvent.EventArgs is ThreadDestroyRecordedEvent destroy)
        {
            _activeOperations.Remove(new ProcessThreadId(pid, destroy.ThreadId));
        }
        else if (recordedEvent.EventArgs is ICustomizableEventType { Interpretation: var interpretation })
        {
            var threadId = new ProcessThreadId(pid, recordedEvent.Metadata.Tid);
            switch ((RecordedEventType)interpretation)
            {
                case RecordedEventType.LockRelease:
                    if (IsNestedInLockOperation(threadId))
                        return RecordedEventState.Discarded;
                    break;

                case RecordedEventType.LockAcquire:
                case RecordedEventType.LockTryAcquire:
                case RecordedEventType.MonitorWaitAttempt:
                case RecordedEventType.MonitorPulseOneAttempt:
                case RecordedEventType.MonitorPulseAllAttempt:
                    if (EnterLockOperation(threadId) == ActiveOperation.DiscardedLockOperation)
                        return RecordedEventState.Discarded;
                    break;

                case RecordedEventType.LockAcquireResult:
                case RecordedEventType.MonitorWaitResult:
                case RecordedEventType.MonitorPulseOneResult:
                case RecordedEventType.MonitorPulseAllResult:
                    if (ExitLockOperation(threadId) == ActiveOperation.DiscardedLockOperation)
                        return RecordedEventState.Discarded;
                    break;

                case RecordedEventType.WaitHandleWait:
                case RecordedEventType.WaitHandleWaitMultiple:
                case RecordedEventType.WaitHandleSignalAndWait:
                    EnterWaitHandleWait(threadId);
                    break;

                case RecordedEventType.WaitHandleWaitResult:
                case RecordedEventType.WaitHandleWaitMultipleResult:
                case RecordedEventType.WaitHandleSignalAndWaitResult:
                    ExitWaitHandleWait(threadId);
                    break;
            }
        }

        return next(recordedEvent);
    }

    private bool IsNestedInLockOperation(ProcessThreadId threadId)
    {
        return _activeOperations.TryGetValue(threadId, out var stack) &&
            stack.TryPeek(out var enclosing) &&
            enclosing != ActiveOperation.WaitHandleWait;
    }

    private ActiveOperation EnterLockOperation(ProcessThreadId threadId)
    {
        var operation = IsNestedInLockOperation(threadId)
            ? ActiveOperation.DiscardedLockOperation
            : ActiveOperation.ForwardedLockOperation;
        GetOrCreateStack(threadId).Push(operation);
        return operation;
    }

    private ActiveOperation? ExitLockOperation(ProcessThreadId threadId)
        => IsNestedInLockOperation(threadId) ? _activeOperations[threadId].Pop() : null;

    private void EnterWaitHandleWait(ProcessThreadId threadId)
    {
        if (_activeOperations.TryGetValue(threadId, out var stack) && stack.Count > 0)
            stack.Push(ActiveOperation.WaitHandleWait);
    }

    private void ExitWaitHandleWait(ProcessThreadId threadId)
    {
        if (_activeOperations.TryGetValue(threadId, out var stack) &&
            stack.TryPeek(out var active) &&
            active == ActiveOperation.WaitHandleWait)
        {
            stack.Pop();
        }
    }

    private Stack<ActiveOperation> GetOrCreateStack(ProcessThreadId threadId)
    {
        if (!_activeOperations.TryGetValue(threadId, out var stack))
            _activeOperations[threadId] = stack = new Stack<ActiveOperation>();
        return stack;
    }
}

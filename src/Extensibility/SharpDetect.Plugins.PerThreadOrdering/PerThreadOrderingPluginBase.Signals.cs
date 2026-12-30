// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Plugins;

namespace SharpDetect.Plugins.PerThreadOrdering;

public abstract partial class PerThreadOrderingPluginBase
{
    private void RegisterSignalBindings()
    {
        Bind<MethodEnterWithArgumentsRecordedEvent>(RecordedEventType.SignalSet, OnSignalSetEnter);
        Bind<MethodExitRecordedEvent>(RecordedEventType.SignalSetResult, OnSignalSetExit);
        Bind<MethodEnterWithArgumentsRecordedEvent>(RecordedEventType.SignalWait, OnSignalWaitEnter);
        Bind<MethodExitWithArgumentsRecordedEvent>(RecordedEventType.SignalWaitResult, OnSignalWaitExit);
    }

    private void OnSignalSetEnter(RecordedEventMetadata metadata, MethodEnterWithArgumentsRecordedEvent args)
    {
        var (id, _, signalId) = PushSynchronizationContext(metadata, args);
        RaiseSignaled(new(id, args.ModuleId, args.MethodToken, signalId, IsAutoReset: false));
    }

    private void OnSignalSetExit(RecordedEventMetadata metadata, MethodExitRecordedEvent args)
        => PopFrame(metadata, args.ModuleId, args.MethodToken);

    private void OnSignalWaitEnter(RecordedEventMetadata metadata, MethodEnterWithArgumentsRecordedEvent args)
        => PushSynchronizationContext(metadata, args);

    private void OnSignalWaitExit(RecordedEventMetadata metadata, MethodExitWithArgumentsRecordedEvent args)
    {
        var isSuccess = DetermineSuccessFromExitEvent(metadata, args);
        var id = new ProcessThreadId(metadata.Pid, metadata.Tid);
        using var frameLease = _callStackTracker.PopFrame(id, args.ModuleId, args.MethodToken);
        var signalId = ExtractSynchronizationObjectIdFromFrame(id, frameLease.Frame);
        RaiseSignalWaitReturned(new(id, args.ModuleId, args.MethodToken, signalId, IsAutoReset: false, isSuccess));
    }
}

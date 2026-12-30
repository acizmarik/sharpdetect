// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Plugins;

namespace SharpDetect.Plugins.PerThreadOrdering;

public abstract partial class PerThreadOrderingPluginBase
{
    private void RegisterSemaphoreBindings()
    {
        Bind<MethodEnterWithArgumentsRecordedEvent>(RecordedEventType.SemaphoreCreate, OnSemaphoreCreateEnter);
        Bind<MethodEnterWithArgumentsRecordedEvent>(RecordedEventType.SemaphoreRelease, OnSemaphoreReleaseEnter);
        Bind<MethodExitRecordedEvent>(RecordedEventType.SemaphoreReleaseResult, OnSemaphoreReleaseExit);
    }

    private void OnSemaphoreCreateEnter(RecordedEventMetadata metadata, MethodEnterWithArgumentsRecordedEvent args)
    {
        var (id, arguments, semaphoreId) = ExtractSynchronizationContext(metadata, args);
        using var _ = arguments;
        var initialCount = (int)arguments[1].Value.AsPrimitive;
        var maximumCount = arguments.Count > 2 ? (int)arguments[2].Value.AsPrimitive : int.MaxValue;
        _waitHandleKinds[semaphoreId] = WaitHandleKind.Semaphore;
        RaisePermitsCreated(new(id, args.ModuleId, args.MethodToken, semaphoreId, initialCount, maximumCount));
    }

    private void OnSemaphoreReleaseEnter(RecordedEventMetadata metadata, MethodEnterWithArgumentsRecordedEvent args)
    {
        var (id, arguments, semaphoreId) = PushSynchronizationContext(metadata, args);
        var releaseCount = (int)arguments[1].Value.AsPrimitive;
        RaisePermitsReleased(new(id, args.ModuleId, args.MethodToken, semaphoreId, releaseCount));
    }

    private void OnSemaphoreReleaseExit(RecordedEventMetadata metadata, MethodExitRecordedEvent args)
        => PopFrame(metadata, args.ModuleId, args.MethodToken);
}

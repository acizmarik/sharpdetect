// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Frozen;
using Microsoft.Extensions.Logging;
using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;
using SharpDetect.PluginHost.Services.Pipeline;

namespace SharpDetect.PluginHost.Services;

internal sealed class PipelinePluginHost : IPluginHost, IDisposable
{
    private readonly IPlugin _plugin;
    private readonly ILogger<PipelinePluginHost> _logger;
    private readonly FrozenDictionary<RecordedEventHandlerType, RecordedEventHandler> _customEventHandlers;
    private readonly RecordedEventPipeline _pipeline;
    private bool _isDisposed;

    public PipelinePluginHost(IPlugin plugin, ILoggerFactory loggerFactory)
    {
        _plugin = plugin;
        _logger = loggerFactory.CreateLogger<PipelinePluginHost>();
        _customEventHandlers = plugin.CustomEventHandlers.ToFrozenDictionary();

        // Filters must run before the reorderer, otherwise it defers events because of locks that they discard
        _pipeline = new RecordedEventPipelineBuilder()
            .Use(next => new IgnoredLocksFilter(next))
            .Use(next => new NestedLockOperationFilter(next))
            .Use(next => new EventReorderer(next, loggerFactory.CreateLogger<EventReorderer>()))
            .Build(DispatchToPlugin);
    }

    public RecordedEventState ProcessEvent(RecordedEvent recordedEvent)
        => _pipeline.ProcessEvent(recordedEvent);

    private RecordedEventState DispatchToPlugin(RecordedEvent recordedEvent)
    {
        if (!ShouldDispatchEvent(recordedEvent))
            return RecordedEventState.Discarded;

        RecordedEventHandler? customHandler = null;
        if (recordedEvent.EventArgs is ICustomizableEventType customizableEventType)
        {
            var handlerType = new RecordedEventHandlerType((RecordedEventType)customizableEventType.Interpretation, recordedEvent.EventArgs.GetType());
            _customEventHandlers.TryGetValue(handlerType, out customHandler);
        }

        try
        {
            customHandler?.Invoke(recordedEvent.Metadata, recordedEvent.EventArgs);
            _plugin.EventsVisitor.Visit(recordedEvent.Metadata, recordedEvent.EventArgs);
            return RecordedEventState.Executed;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "[PID={Pid}][Plugin={Plugin}] An unhandled exception was thrown during a callback for event \"{Event}\".",
                recordedEvent.Metadata.Pid, _plugin.GetType().Name, recordedEvent.EventArgs.GetType().Name);
            return RecordedEventState.Failed;
        }
    }

    private static bool ShouldDispatchEvent(RecordedEvent recordedEvent)
    {
        // Native threads don't have managed thread ID (native threads are represented with Tid = 0)
        // Profiler initialize & load are sent from native thread during runtime initialization
        // Command responses are emitted by the profiler's command dispatcher thread
        // Garbage collections run on native threads under Server GC and for background collections
        return recordedEvent.Metadata.Tid != default ||
               recordedEvent.Metadata.CommandId is not null ||
               recordedEvent.EventArgs is ProfilerInitializeRecordedEvent ||
               recordedEvent.EventArgs is ProfilerLoadRecordedEvent ||
               recordedEvent.EventArgs is GarbageCollectionStartRecordedEvent ||
               recordedEvent.EventArgs is GarbageCollectionFinishRecordedEvent ||
               recordedEvent.EventArgs is GarbageCollectedTrackedObjectsRecordedEvent ||
               recordedEvent.EventArgs is FinalizationQueuedTrackedObjectsRecordedEvent;
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _pipeline.Dispose();
        if (_plugin is IDisposable disposable)
            disposable.Dispose();
    }
}

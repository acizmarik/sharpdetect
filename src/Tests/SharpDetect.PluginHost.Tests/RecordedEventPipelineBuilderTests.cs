// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;
using SharpDetect.PluginHost.Services.Pipeline;
using Xunit;

namespace SharpDetect.PluginHost.Tests;

public class RecordedEventPipelineBuilderTests
{
    private const uint T1 = 1;

    private readonly EventRecorder _recorder = new();
    private readonly List<string> _calls = [];

    [Fact]
    public void RecordedEventPipelineBuilder_Stages_RunInRegistrationOrder()
    {
        // Arrange
        using var pipeline = new RecordedEventPipelineBuilder()
            .Use(next => new TracingStage("first", _calls, next))
            .Use(next => new TracingStage("second", _calls, next))
            .Build(_recorder.ProcessEvent);
        var recordedEvent = SyncEventBuilder.FieldRead(T1);

        // Act
        var state = pipeline.ProcessEvent(recordedEvent);

        // Assert
        Assert.Equal(RecordedEventState.Executed, state);
        Assert.Equal(["first", "second"], _calls);
        Assert.Equal([recordedEvent], _recorder.Dispatched);
    }

    [Fact]
    public void RecordedEventPipelineBuilder_WithoutStages_ReachesTerminal()
    {
        // Arrange
        using var pipeline = new RecordedEventPipelineBuilder().Build(_recorder.ProcessEvent);

        // Act
        pipeline.ProcessEvent(SyncEventBuilder.FieldRead(T1));

        // Assert
        Assert.Single(_recorder.Dispatched);
    }

    [Fact]
    public void RecordedEventPipeline_Dispose_DisposesStagesOnce()
    {
        // Arrange
        var pipeline = new RecordedEventPipelineBuilder()
            .Use(next => new IgnoredLocksFilter(next))
            .Use(next => new TracingStage("disposable", _calls, next))
            .Build(_recorder.ProcessEvent);

        // Act
        pipeline.Dispose();
        pipeline.Dispose();

        // Assert
        Assert.Equal(["disposable disposed"], _calls);
    }

    private sealed class TracingStage(string name, List<string> calls, RecordedEventDelegate next)
        : IRecordedEventPipelineStage, IDisposable
    {
        public RecordedEventState ProcessEvent(RecordedEvent recordedEvent)
        {
            calls.Add(name);
            return next(recordedEvent);
        }

        public void Dispose() => calls.Add($"{name} disposed");
    }
}

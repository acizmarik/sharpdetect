// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

namespace SharpDetect.PluginHost.Services.Pipeline;

internal sealed class RecordedEventPipelineBuilder
{
    private readonly List<Func<RecordedEventDelegate, IRecordedEventPipelineStage>> _stageFactories = [];

    public RecordedEventPipelineBuilder Use(Func<RecordedEventDelegate, IRecordedEventPipelineStage> stageFactory)
    {
        _stageFactories.Add(stageFactory);
        return this;
    }

    public RecordedEventPipeline Build(RecordedEventDelegate terminal)
    {
        var stages = new IRecordedEventPipelineStage[_stageFactories.Count];
        var next = terminal;
        for (var i = stages.Length - 1; i >= 0; i--)
        {
            stages[i] = _stageFactories[i](next);
            next = stages[i].ProcessEvent;
        }

        return new RecordedEventPipeline(next, stages);
    }
}

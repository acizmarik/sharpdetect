// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;

namespace SharpDetect.PluginHost.Services.Pipeline;

internal sealed class RecordedEventPipeline(
    RecordedEventDelegate entry,
    IReadOnlyList<IRecordedEventPipelineStage> stages) : IDisposable
{
    private bool _isDisposed;

    public RecordedEventState ProcessEvent(RecordedEvent recordedEvent)
        => entry(recordedEvent);

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        foreach (var stage in stages.OfType<IDisposable>())
            stage.Dispose();
    }
}

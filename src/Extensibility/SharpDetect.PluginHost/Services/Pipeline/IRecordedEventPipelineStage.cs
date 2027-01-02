// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;

namespace SharpDetect.PluginHost.Services.Pipeline;

internal interface IRecordedEventPipelineStage
{
    RecordedEventState ProcessEvent(RecordedEvent recordedEvent);
}

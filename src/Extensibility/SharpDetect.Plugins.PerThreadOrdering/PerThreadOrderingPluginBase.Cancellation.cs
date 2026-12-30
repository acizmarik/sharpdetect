// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;
using SharpDetect.Core.Plugins;

namespace SharpDetect.Plugins.PerThreadOrdering;

public abstract partial class PerThreadOrderingPluginBase
{
    private const int CancellationSourceArgumentIndex = 0;
    private const int CancellationCallbackArgumentIndex = 1;
    private const int CancellationStateArgumentIndex = 2;

    private void RegisterCancellationBindings()
    {
        Bind<MethodEnterWithArgumentsRecordedEvent>(RecordedEventType.CancellationCallbackRegister, OnCancellationCallbackRegistered);
        Bind<MethodEnterWithArgumentsRecordedEvent>(RecordedEventType.CancellationCallbackInvoke, OnCancellationCallbackInvoked);
    }

    // Registrations of the same callback and state are indistinguishable once invoked - each invocation follows all of them
    private void OnCancellationCallbackRegistered(RecordedEventMetadata metadata, MethodEnterWithArgumentsRecordedEvent args)
        => RaiseCancellationCallbackPublication(metadata, args, ValuePublicationKind.JoiningStore);

    private void OnCancellationCallbackInvoked(RecordedEventMetadata metadata, MethodEnterWithArgumentsRecordedEvent args)
        => RaiseCancellationCallbackPublication(metadata, args, ValuePublicationKind.Load);

    private void RaiseCancellationCallbackPublication(
        RecordedEventMetadata metadata,
        MethodEnterWithArgumentsRecordedEvent args,
        ValuePublicationKind kind)
    {
        var id = new ProcessThreadId(metadata.Pid, metadata.Tid);
        using var arguments = ParseArguments(metadata, args);
        var source = GetCapturedObject(id, arguments, CancellationSourceArgumentIndex);
        var state = GetCapturedObject(id, arguments, CancellationStateArgumentIndex);
        var callback = GetCapturedObject(id, arguments, CancellationCallbackArgumentIndex);
        RaiseValuePublication(id, source, callback, kind, qualifier: state.ObjectId.Value != 0 ? state : null);
    }
}

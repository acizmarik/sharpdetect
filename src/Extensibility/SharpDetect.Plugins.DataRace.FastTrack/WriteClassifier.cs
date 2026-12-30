// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using dnlib.DotNet;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Metadata;
using SharpDetect.Core.Plugins;
using SharpDetect.Plugins.DataRace.Common;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace SharpDetect.Plugins.DataRace.FastTrack;

internal sealed class WriteClassifier(
    IMetadataContext metadataContext,
    TypeInitializationClocks typeInitializations,
    ILogger logger) : ITrackedObjectState
{
    private readonly MethodResolver _methodResolver = new(metadataContext, logger);
    private readonly Dictionary<ProcessTrackedObjectId, ObjectEscapeState> _escapeStates = [];
    private readonly HashSet<ProcessTrackedObjectId> _finalizationQueuedObjects = [];
    private readonly Dictionary<ProcessThreadId, int> _handOffCounts = [];

    private readonly record struct ObjectEscapeState(ProcessThreadId Instantiator, int HandOffCount, bool Escaped);

    // Reads participate in escape analysis without being classified themselves
    public void NoteAccess(ProcessThreadId threadId, ProcessTrackedObjectId? objectId)
        => UpdateEscapeState(threadId, objectId);

    public WriteKind Classify(
        ProcessThreadId threadId,
        FieldDef fieldDef,
        ProcessTrackedObjectId? objectId,
        CapturedStackTrace stack)
    {
        var processId = threadId.ProcessId;
        var declaringType = fieldDef.DeclaringTypeOrThrow;
        var isInstantiatorExclusive = UpdateEscapeState(threadId, objectId);

        if (IsFinalizationQueued(objectId))
            return WriteKind.Finalization;

        if (objectId == null)
        {
            return typeInitializations.IsRunningInitializerOf(threadId, declaringType)
                ? WriteKind.Instantiation
                : WriteKind.Regular;
        }

        if (!isInstantiatorExclusive)
            return WriteKind.Regular;

        return IsInitializedByConstructor(processId, declaringType, stack)
            ? WriteKind.Instantiation
            : WriteKind.Regular;
    }

    public void NoteHandOff(ProcessThreadId threadId)
        => _handOffCounts[threadId] = _handOffCounts.GetValueOrDefault(threadId) + 1;

    public void RemoveThread(ProcessThreadId threadId)
        => _handOffCounts.Remove(threadId);

    public void RecordFinalizationQueued(uint processId, ReadOnlySpan<TrackedObjectId> queuedObjectIds)
    {
        foreach (var objectId in queuedObjectIds)
            _finalizationQueuedObjects.Add(new ProcessTrackedObjectId(processId, objectId));
    }

    public bool IsFinalizationQueued(ProcessTrackedObjectId? objectId)
        => objectId is { } id && _finalizationQueuedObjects.Contains(id);

    public void RemoveTrackedObject(ProcessTrackedObjectId objectId)
    {
        _escapeStates.Remove(objectId);
        _finalizationQueuedObjects.Remove(objectId);
    }

    // Reports whether the object is still visible only to the thread that instantiated it
    private bool UpdateEscapeState(ProcessThreadId threadId, ProcessTrackedObjectId? objectId)
    {
        if (objectId is not { } objId)
            return false;

        if (!_escapeStates.TryGetValue(objId, out var state))
        {
            _escapeStates[objId] = new ObjectEscapeState(threadId, _handOffCounts.GetValueOrDefault(threadId), Escaped: false);
            return true;
        }

        if (state.Escaped)
            return false;

        if (state.Instantiator == threadId && state.HandOffCount == _handOffCounts.GetValueOrDefault(threadId))
            return true;

        _escapeStates[objId] = state with { Escaped = true };
        return false;
    }

    private bool IsInitializedByConstructor(
        uint processId,
        TypeDef declaringType,
        CapturedStackTrace stack)
    {
        return IsConstructor(stack.Top.ModuleId, stack.Top.MethodToken) ||
               stack.GetDeeperFrames().Any(frame => IsConstructor(frame.ModuleId, frame.MethodToken));

        bool IsConstructor(ModuleId moduleId, MdMethodDef methodToken)
            => _methodResolver.IsInstanceConstructorOf(processId, moduleId, methodToken, declaringType);
    }
}

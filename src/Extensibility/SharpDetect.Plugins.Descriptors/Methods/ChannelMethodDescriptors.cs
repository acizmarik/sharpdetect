// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;

namespace SharpDetect.Plugins.Descriptors.Methods;

public static class ChannelMethodDescriptors
{
    private const string AsyncOperationTypeName = "System.Threading.Channels.AsyncOperation";
    private const string AsyncOperationTResultTypeName = AsyncOperationTypeName + "`1";

    private static readonly MethodDescriptor[] AllMethods =
    [
        SignalCompletion(AsyncOperationTResultTypeName),
        SignalCompletion(AsyncOperationTypeName),
        IsCompleted(AsyncOperationTResultTypeName),
        IsCompleted(AsyncOperationTypeName),
    ];

    public static IEnumerable<MethodDescriptor> GetAllMethods() => AllMethods;

    private static MethodDescriptor SignalCompletion(string declaringTypeName)
    {
        return AsyncOperation(declaringTypeName, "SignalCompletion")
            .OnEnter(RecordedEventType.SignalSet)
            .OnExit(RecordedEventType.SignalSetResult)
            .Build();
    }

    private static MethodDescriptor IsCompleted(string declaringTypeName)
    {
        return AsyncOperation(declaringTypeName, "get_IsCompleted")
            .Returns(Sig.Boolean)
            .CaptureReturnValue(Capture.Boolean)
            .OnEnter(RecordedEventType.SignalWait)
            .OnExit(RecordedEventType.SignalWaitResult)
            .Build();
    }

    private static MethodDescriptorBuilder AsyncOperation(string declaringTypeName, string methodName)
    {
        return MethodDescriptor.ForInstanceMethod(declaringTypeName, methodName)
            .InAssembly(DeclaringAssemblies.ThreadingChannels)
            .AllowMissing()
            .CaptureThis();
    }
}

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;

namespace SharpDetect.Plugins.Descriptors.Methods;

public static class ThreadPoolMethodDescriptors
{
    private const string WorkStealingQueueTypeName = "System.Threading.ThreadPoolWorkQueue+WorkStealingQueue";

    private static readonly MethodDescriptor[] AllMethods =
    [
        WorkStealingQueue("LocalPush")
            .Parameters(Sig.Object)
            .CaptureParameter(0, Capture.Reference)
            .OnEnter(RecordedEventType.ValuePublicationStore)
            .Build(),
        Take("LocalPop"),
        Take("TrySteal", Sig.ByRef(Sig.Boolean)),
    ];

    public static IEnumerable<MethodDescriptor> GetAllMethods() => AllMethods;

    private static MethodDescriptor Take(string methodName, params ArgumentTypeDescriptor[] parameterTypes)
    {
        return WorkStealingQueue(methodName)
            .Parameters(parameterTypes)
            .Returns(Sig.Object)
            .CaptureReturnValue(Capture.Reference)
            .OnEnter(RecordedEventType.ValuePublicationContainerEnter)
            .OnExit(RecordedEventType.ValuePublicationLoad)
            .Build();
    }

    private static MethodDescriptorBuilder WorkStealingQueue(string methodName)
    {
        return MethodDescriptor.ForInstanceMethod(WorkStealingQueueTypeName, methodName)
            .CaptureThis();
    }
}

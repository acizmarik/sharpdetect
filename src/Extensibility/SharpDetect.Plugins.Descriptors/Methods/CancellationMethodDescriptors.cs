// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;

namespace SharpDetect.Plugins.Descriptors.Methods;

public static class CancellationMethodDescriptors
{
    private const string CancellationTokenSourceTypeName = "System.Threading.CancellationTokenSource";

    private static readonly MethodDescriptor[] AllMethods =
    [
        MethodDescriptor.ForInstanceMethod(CancellationTokenSourceTypeName, "Register")
            .Parameters(
                Sig.Class("System.Delegate"),
                Sig.Object,
                Sig.Class("System.Threading.SynchronizationContext"),
                Sig.Class("System.Threading.ExecutionContext"))
            .Returns(Sig.ValueType("System.Threading.CancellationTokenRegistration"))
            .CaptureThis()
            .CaptureParameter(0, Capture.Reference)
            .CaptureParameter(1, Capture.Reference)
            .OnEnter(RecordedEventType.CancellationCallbackRegister)
            .Build(),
        
        MethodDescriptor.ForStaticMethod(CancellationTokenSourceTypeName, "Invoke")
            .Parameters(
                Sig.Class("System.Delegate"),
                Sig.Object,
                Sig.Class(CancellationTokenSourceTypeName))
            .CaptureParameter(2, Capture.Reference)
            .CaptureParameter(0, Capture.Reference)
            .CaptureParameter(1, Capture.Reference)
            .OnEnter(RecordedEventType.CancellationCallbackInvoke)
            .Build(),
    ];

    public static IEnumerable<MethodDescriptor> GetAllMethods() => AllMethods;
}

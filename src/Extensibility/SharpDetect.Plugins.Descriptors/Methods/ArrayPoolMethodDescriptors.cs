// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;

namespace SharpDetect.Plugins.Descriptors.Methods;

// Unrelated code shares the pool, so its locks must not order threads.
// Rent and Return are not hooked, because they rarely take a lock
public static class ArrayPoolMethodDescriptors
{
    private const string SharedArrayPoolTypeName = "System.Buffers.SharedArrayPool`1";
    private const string PartitionsTypeName = "System.Buffers.SharedArrayPoolPartitions";
    private const string ThreadLocalArrayTypeName = "System.Buffers.SharedArrayPoolThreadLocalArray";
    private const string Net8PartitionsTypeName = SharedArrayPoolTypeName + "+Partitions";
    private const string Net8ThreadLocalArrayTypeName = SharedArrayPoolTypeName + "+ThreadLocalArray";

    private static readonly ArgumentTypeDescriptor Net8Array = Sig.ArrayOf(Sig.TypeParameter(0));
    private static readonly ArgumentTypeDescriptor Array = Sig.Class("System.Array");

    private static readonly MethodDescriptor[] AllMethods =
    [
        LockingMethod(Net8PartitionsTypeName, "TryPush", RuntimeVersions.Net8, returnType: Sig.Boolean, Net8Array),
        LockingMethod(Net8PartitionsTypeName, "TryPop", RuntimeVersions.Net8, returnType: Net8Array),
        LockingMethod(
            SharedArrayPoolTypeName,
            "InitializeTlsBucketsAndTrimming",
            RuntimeVersions.Net8,
            returnType: Sig.ArrayOf(Sig.GenericValueType(Net8ThreadLocalArrayTypeName, Sig.TypeParameter(0)))),

        LockingMethod(PartitionsTypeName, "TryPush", RuntimeVersions.Net9To11, returnType: Sig.Boolean, Array),
        LockingMethod(PartitionsTypeName, "TryPop", RuntimeVersions.Net9To11, returnType: Array),
        LockingMethod(
            SharedArrayPoolTypeName,
            "InitializeTlsBucketsAndTrimming",
            RuntimeVersions.Net9To11,
            returnType: Sig.ArrayOf(Sig.ValueType(ThreadLocalArrayTypeName))),
    ];

    public static IEnumerable<MethodDescriptor> GetAllMethods() => AllMethods;

    private static MethodDescriptor LockingMethod(
        string typeName,
        string methodName,
        MethodVersionDescriptor version,
        ArgumentTypeDescriptor returnType,
        params ArgumentTypeDescriptor[] parameterTypes)
    {
        return MethodDescriptor.ForInstanceMethod(typeName, methodName)
            .OnRuntime(version)
            .Parameters(parameterTypes)
            .Returns(returnType)
            .OnEnter(RecordedEventType.IgnoredLocksEnter)
            .OnExit(RecordedEventType.IgnoredLocksExit)
            .Build();
    }
}

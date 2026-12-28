// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events;

namespace SharpDetect.Plugins.Descriptors.Methods;

public static class ConcurrentDictionaryMethodDescriptors
{
    private const string ConcurrentDictionaryTypeName = "System.Collections.Concurrent.ConcurrentDictionary`2";
    private const string TablesTypeName = ConcurrentDictionaryTypeName + "+Tables";
    private const string FuncTypeName = "System.Func`2";
    private const string Func3TypeName = "System.Func`3";

    private static ArgumentTypeDescriptor TKey => Sig.TypeParameter(0);
    private static ArgumentTypeDescriptor TValue => Sig.TypeParameter(1);
    private static ArgumentTypeDescriptor TArg => Sig.MethodTypeParameter(0);
    private static ArgumentTypeDescriptor Tables => Sig.Generic(TablesTypeName, TKey, TValue);
    private static ArgumentTypeDescriptor HashCode => Sig.Nullable(Sig.Int32);
    private static ArgumentTypeDescriptor ValueFactory => Sig.Generic(FuncTypeName, TKey, TValue);
    private static ArgumentTypeDescriptor ValueFactoryWithArgument => Sig.Generic(Func3TypeName, TKey, TArg, TValue);

    private static readonly MethodDescriptor[] AllMethods =
    [
        .. CreateAll(DeclaringAssemblies.CollectionsConcurrent, RuntimeVersions.Net8To10),
        .. CreateAll(DeclaringAssemblies.CoreLib, RuntimeVersions.Net11),
    ];

    public static IEnumerable<MethodDescriptor> GetAllMethods() => AllMethods;

    private static IEnumerable<MethodDescriptor> CreateAll(string declaringAssemblyName, MethodVersionDescriptor version)
    {
        MethodDescriptorBuilder ConcurrentDictionary(string methodName)
        {
            return MethodDescriptor.ForInstanceMethod(ConcurrentDictionaryTypeName, methodName)
                .InAssembly(declaringAssemblyName)
                .OnRuntime(version)
                .CaptureThis();
        }

        // Other threads can observe a value before the public method that stored it returns
        yield return CreateStore(ConcurrentDictionary("TryAddInternal"), Tables, TKey, HashCode, TValue, Sig.Boolean, Sig.Boolean, Sig.ByRef(TValue));
        yield return CreateReplace(ConcurrentDictionary("TryUpdateInternal"), Tables, TKey, HashCode, TValue, TValue);
        yield return CreateLoad(ConcurrentDictionary("get_Item"), TKey);
        yield return CreateLoad(ConcurrentDictionary("GetOrAdd"), TKey, TValue);
        yield return CreateLoad(ConcurrentDictionary("GetOrAdd"), TKey, ValueFactory);
        yield return CreateLoad(ConcurrentDictionary("GetOrAdd").GenericParameters(1), TKey, ValueFactoryWithArgument, TArg);
        yield return CreateLoadByRef(ConcurrentDictionary("TryGetValue"));
        yield return CreateLoadByRef(ConcurrentDictionary("TryRemove"));
    }

    // (Tables tables, TKey key, int? hashcode, TValue value, ...): the stored value is the fourth parameter.
    private static MethodDescriptor CreateStore(
        MethodDescriptorBuilder method,
        params ArgumentTypeDescriptor[] parameterTypes)
    {
        return method
            .Parameters(parameterTypes)
            .Returns(Sig.Boolean)
            .CaptureParameter(3, Capture.Reference)
            .OnEnter(RecordedEventType.ValuePublicationStore)
            .Build();
    }

    // The replaced value is the fifth parameter. The stored value may reference it.
    private static MethodDescriptor CreateReplace(
        MethodDescriptorBuilder method,
        params ArgumentTypeDescriptor[] parameterTypes)
    {
        return method
            .Parameters(parameterTypes)
            .Returns(Sig.Boolean)
            .CaptureParameter(3, Capture.Reference)
            .CaptureParameter(4, Capture.Reference)
            .OnEnter(RecordedEventType.ValuePublicationStore)
            .Build();
    }

    // The loaded value is the return value.
    private static MethodDescriptor CreateLoad(
        MethodDescriptorBuilder method,
        params ArgumentTypeDescriptor[] parameterTypes)
    {
        return method
            .Parameters(parameterTypes)
            .Returns(TValue)
            .CaptureReturnValue(Capture.Reference)
            .OnEnter(RecordedEventType.ValuePublicationContainerEnter)
            .OnExit(RecordedEventType.ValuePublicationLoad)
            .Build();
    }

    private static MethodDescriptor CreateLoadByRef(MethodDescriptorBuilder method)
    {
        return method
            .Parameters(TKey, Sig.ByRef(TValue))
            .Returns(Sig.Boolean)
            .CaptureParameter(1, Capture.OutReference)
            .OnEnter(RecordedEventType.ValuePublicationContainerEnter)
            .OnExit(RecordedEventType.ValuePublicationLoadByRef)
            .Build();
    }
}

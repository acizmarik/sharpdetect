// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.DependencyInjection;
using SharpDetect.Core.Reporting;
using SharpDetect.E2ETests.Utils;
using SharpDetect.Worker;
using Xunit;
using Xunit.Abstractions;

namespace SharpDetect.E2ETests;

[Collection(CollectionName)]
public class DataRacePluginTests(ITestOutputHelper testOutput)
{
    public const string CollectionName = "E2E_DataRacePluginTests";

    private const string IndirectReferenceGap = "Known gap: Interlocked calls are recognized only when the ref argument is a direct field address";
    private const string StructFieldReceiverGap = "Known gap: a field address is not recognized when its receiver is a managed pointer (field of a struct)";
    private const string LazyInitializerGap = "Known gap: LazyInitializer.EnsureInitialized is not modeled";
    private const string ArrayElementGap = "Known gap: array element accesses are not instrumented";
    private const string EmbeddedStructFieldGap = "Known gap: accesses to a field of a struct embedded in an object are not tracked";
    private const string IndirectAccessGap = "Known gap: accesses through a managed pointer (ref parameter) are not tracked";
    private const string ConstructorEscapeGap = "Known gap: a constructor write stays exempt when `this` escaped before the constructor touched any field of the object, or through a channel other than a thread or task start or a modeled publication";
    private const string ThreadKeyedClocksGap = "Known limitation of thread-keyed clocks: tasks that share a pool thread are ordered by program order, so races between them are missed";
    private const string SynchronizedMethodGap = "Known gap: [MethodImpl(MethodImplOptions.Synchronized)] is not modeled on .NET 8 and .NET 9";
    private const string ValueTypePublicationGap = "Known gap: value publication is keyed by the published object, so a value-type item carries no happens-before edge";
    private const string ParallelQueryMergeGap = "Known gap: results of a PLINQ query enumerated while it still runs are handed over by a runtime type that is not modeled";
    private const string RuntimeCounterGap = "Known gap: with system libraries instrumented, static counters of the runtime order threads that merely use them";
    private const string SpinLockGap = "Known gap: SpinLock is not modeled, because it is a struct and atomics on a field of a struct are not recognized";

    private static readonly KeyValuePair<string, string>[] SingleArrayPoolPartition =
        [new("DOTNET_SYSTEM_BUFFERS_SHAREDARRAYPOOL_MAXPARTITIONCOUNT", "1")];

    private static readonly KeyValuePair<string, string>[] SinglePoolWorker =
    [
        new("DOTNET_PROCESSOR_COUNT", "1"),
        new("DOTNET_ThreadPool_ForceMaxWorkerThreads", "1")
    ];
    private const string Net11ExceptionDispatchInLockOperationGap =
        "Known gap (.NET 11): lock operations of user code running during exception dispatch out of a lock operation are filtered as runtime-internal";

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReferenceType_Static_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReferenceType_Static_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ValueType_Static_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ValueType_Static_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReferenceType_Static_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReferenceType_Static_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ValueType_Static_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ValueType_Static_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReferenceType_Instance_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReferenceType_Instance_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ValueType_Instance_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ValueType_Instance_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CrossAssembly_Instance_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CrossAssembly_Instance_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CrossAssembly_Static_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CrossAssembly_Static_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CrossAssembly_ChildProcessWithOwnAssemblyCopies(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CrossAssembly_ChildProcessWithOwnAssemblyCopies", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_GenericSelfReference_Instance_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_GenericSelfReference_Instance_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_GenericSelfReference_Static_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_GenericSelfReference_Static_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_GenericSelfReference_SharedCode_Static_ReadWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_GenericSelfReference_SharedCode_Static_ReadWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReferenceType_Instance_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReferenceType_Instance_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ValueType_Instance_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ValueType_Instance_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReferenceType_Instance_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReferenceType_Instance_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ValueType_Instance_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ValueType_Instance_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_StaticReadonlyReceiver_Instance_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_StaticReadonlyReceiver_Instance_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_VolatileStaticReceiver_Instance_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_VolatileStaticReceiver_Instance_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_VolatileReceiver_Instance_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_VolatileReceiver_Instance_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InitOnlyValueType_Instance_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_InitOnlyValueType_Instance_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Finalizer_ClearsHandleWrittenInConstructor(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Finalizer_ClearsHandleWrittenInConstructor", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_FinalizableObject_ConcurrentWrites(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_FinalizableObject_ConcurrentWrites", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReferenceType_Instance_SingleWriterWriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReferenceType_Instance_SingleWriterWriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ValueType_Instance_SingleWriterWriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ValueType_Instance_SingleWriterWriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_AutoProperty_Instance_PostPublicationWriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_AutoProperty_Instance_PostPublicationWriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Static_WrittenInInstanceCtor_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Static_WrittenInInstanceCtor_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Static_AutoProperty_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Static_AutoProperty_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConstructorWrite_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConstructorWrite_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConstructorAutoPropertyWrite_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConstructorAutoPropertyWrite_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadLocalObjects_UnderCompactingGc(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadLocalObjects_UnderCompactingGc", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_StaticCctorHelperWrite_WithoutStackTraces(string sdk, string plugin)
        => AssertDoesNotDetectDataRace(
            "Test_NoDataRace_StaticCctorHelperWrite_ConcurrentFirstAccess", sdk, plugin,
            enableStackTraceCollection: false);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_StaticCctorHelperWrite_WithStackTraces(string sdk, string plugin)
        => AssertDoesNotDetectDataRace(
            "Test_NoDataRace_StaticCctorHelperWrite_ConcurrentFirstAccess", sdk, plugin,
            enableStackTraceCollection: true);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_StaticReadonlyHierarchy_ConcurrentFirstAccess(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_StaticReadonlyHierarchy_ConcurrentFirstAccess", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_StaticMutableHierarchy_ConcurrentFirstAccess(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_StaticMutableHierarchy_ConcurrentFirstAccess", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_StaticHierarchy_PostInitializationWriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_StaticHierarchy_PostInitializationWriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_StaticFirstTouchWrite_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_StaticFirstTouchWrite_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net10WithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CtorSetterWrite_PublishThenRead_WithoutStackTraces(string sdk, string plugin)
        => AssertDoesNotDetectDataRace(
            "Test_NoDataRace_CtorSetterWrite_PublishThenRead", sdk, plugin,
            enableStackTraceCollection: false);

    [Theory]
    [MemberData(nameof(SdkVersions.Net10WithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CtorSetterWrite_PublishThenRead_WithStackTraces(string sdk, string plugin)
        => AssertDoesNotDetectDataRace(
            "Test_NoDataRace_CtorSetterWrite_PublishThenRead", sdk, plugin,
            enableStackTraceCollection: true);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_StaticHelperWrite_NotFromCctor_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_StaticHelperWrite_NotFromCctor_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ObjectInitializerThenPostPublicationWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ObjectInitializerThenPostPublicationWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryPublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryPublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryGetOrAddFactoryThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryGetOrAddFactoryThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConcurrentDictionaryPostPublicationWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConcurrentDictionaryPostPublicationWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryContendedGetOrAdd(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryContendedGetOrAdd", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryContendedGetOrAddFactory(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactory", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryContendedGetOrAddFactoryWithArgument(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactoryWithArgument", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConcurrentDictionaryGetOrAddPostPublicationWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConcurrentDictionaryGetOrAddPostPublicationWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryAddOrUpdateKeepsReplacedValue(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryAddOrUpdateKeepsReplacedValue", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConcurrentDictionaryAddOrUpdateReplacedValueWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConcurrentDictionaryAddOrUpdateReplacedValueWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryMissingKeyThrows(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryMissingKeyThrows", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LazyPublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LazyPublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LazyValueTypePublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LazyValueTypePublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LazyFactoryThrows(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LazyFactoryThrows", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_LazyPostPublicationWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_LazyPostPublicationWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionaryLockFreeReaderObservesPublication(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionaryLockFreeReaderObservesPublication", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LazyLockFreeReaderObservesPublication(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LazyLockFreeReaderObservesPublication", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_WriteValueFromGenericMethodCall(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_WriteValueFromGenericMethodCall", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReadValueThroughGenericField(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReadValueThroughGenericField", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReadValueThroughGenericReturn(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReadValueThroughGenericReturn", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ReferenceType_Static_ReadReadNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ReferenceType_Static_ReadReadNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ValueType_Static_ReadReadNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ValueType_Static_ReadReadNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ReferenceType_Instance_ReadReadNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ReferenceType_Instance_ReadReadNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ValueType_Instance_ReadReadNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ValueType_Instance_ReadReadNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadStatic_ReferenceType(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadStatic_ReferenceType", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadStatic_ValueType(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadStatic_ValueType", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadStatic_ReadWrite(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadStatic_ReadWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_VolatileField_Static_ReadWriteNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_VolatileField_Static_ReadWriteNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_VolatileField_Instance_ReadWriteNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_VolatileField_Instance_ReadWriteNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_VolatilePingPong_OrdersPlainFieldAccesses(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_VolatilePingPong_OrdersPlainFieldAccesses", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_VolatileExplicitAccess_Static_ReadWriteNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_VolatileExplicitAccess_Static_ReadWriteNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedFlag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedCounter_ConcurrentIncrement(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedCounter_ConcurrentIncrement", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedFlag_WriteAfterPublish(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_InterlockedFlag_WriteAfterPublish", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedReferenceFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedReferenceFlag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedFlag_Instance_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedFlag_Instance_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedCounter_Instance_ConcurrentIncrement(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedCounter_Instance_ConcurrentIncrement", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedFlag_Instance_WriteAfterPublish(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_InterlockedFlag_Instance_WriteAfterPublish", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedFlag_PublishInValueArgument(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedFlag_PublishInValueArgument", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedAcquire_ObservesPublishDuringArgumentEvaluation(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedAcquire_ObservesPublishDuringArgumentEvaluation", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_VolatileWrite_PublishInValueArgument(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_VolatileWrite_PublishInValueArgument", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedReference_PublishConstructedObject(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedReference_PublishConstructedObject", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedFailedCompareExchange_DoesNotPublish(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_InterlockedFailedCompareExchange_DoesNotPublish", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedCounter_MixedWithPlainIncrement(string sdk, string plugin)
        => AssertDetectsDataRaceOnAtomicCounter("Test_DataRace_InterlockedCounter_MixedWithPlainIncrement", sdk, plugin, "AtomicWrite");

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedCounter_AtomicIncrementBeforePlainIncrement(string sdk, string plugin)
        => AssertDetectsDataRaceOnAtomicCounter("Test_DataRace_InterlockedCounter_AtomicIncrementBeforePlainIncrement", sdk, plugin, "AtomicWrite");

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_VolatileFlag_PlainWriteBeforeVolatileRead(string sdk, string plugin)
        => AssertDetectsDataRaceOnAtomicCounter("Test_DataRace_VolatileFlag_PlainWriteBeforeVolatileRead", sdk, plugin, "AtomicRead");

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadVolatileFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadVolatileFlag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ThreadVolatileFlag_PlainWriteBeforeVolatileRead(string sdk, string plugin)
        => AssertDetectsDataRaceOnAtomicCounter("Test_DataRace_ThreadVolatileFlag_PlainWriteBeforeVolatileRead", sdk, plugin, "AtomicRead");

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedCounter_PlainReadAfterAtomicIncrement_ByDefault(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_InterlockedCounter_PlainReadAfterAtomicIncrement", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedCounter_PlainReadAfterAtomicIncrement_WhenConfigured(string sdk, string plugin)
        => AssertDetectsDataRaceOnAtomicCounter("Test_InterlockedCounter_PlainReadAfterAtomicIncrement", sdk, plugin, "AtomicWrite", reportPlainReadsRacingWithAtomicWrites: true);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedCounter_PlainAccessAfterJoin(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedCounter_PlainAccessAfterJoin", sdk, plugin);

    [Theory(Skip = IndirectReferenceGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedArrayElementFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedArrayElementFlag_PublishThenRead", sdk, plugin);

    [Theory(Skip = IndirectReferenceGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedFlagThroughRefParameter_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedFlagThroughRefParameter_PublishThenRead", sdk, plugin);

    [Theory(Skip = StructFieldReceiverGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedStructFieldFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedStructFieldFlag_PublishThenRead", sdk, plugin);

    [Theory(Skip = StructFieldReceiverGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedStaticStructFieldFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedStaticStructFieldFlag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedGenericStaticFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedGenericStaticFlag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_InterlockedGenericStaticFlag_OtherInstantiationDoesNotPublish(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_InterlockedGenericStaticFlag_OtherInstantiationDoesNotPublish", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedGenericFlagPublishedInsideGenericType_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedGenericFlagPublishedInsideGenericType_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net9AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedByteFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedByteFlag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net9AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_InterlockedEnumFlag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_InterlockedEnumFlag_PublishThenRead", sdk, plugin);

    [Theory(Skip = LazyInitializerGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LazyInitializer_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LazyInitializer_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_VolatileExplicitAccess_Instance_ReadWriteNoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_VolatileExplicitAccess_Instance_ReadWriteNoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WriteInsideTask_ReadAfterTaskJoin(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WriteInsideTask_ReadAfterTaskJoin", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_SequentialTasks_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_SequentialTasks_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WriteInsideFaultedTask_ReadAfterWait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WriteInsideFaultedTask_ReadAfterGetResult(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterGetResult", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Thread_WriteInsideThread_ReadAfterJoinWithTimeout(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Thread_WriteInsideThread_ReadAfterJoinWithTimeout", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Task_WriteInsideTask_ReadAfterTimedOutWait(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Task_WriteInsideTask_ReadAfterTimedOutWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Thread_WriteInsideThread_ReadAfterTimedOutJoin(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Thread_WriteInsideThread_ReadAfterTimedOutJoin", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_WriteAfterWait(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_WriteAfterWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_ReadsAfterRelease(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_ReadsAfterRelease", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net9AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Lock_TryEnterWithTimeSpan(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Lock_TryEnterWithTimeSpan", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockRelease(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockRelease", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.UpToNet10WithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait", sdk, plugin);

    [Theory(Skip = Net11ExceptionDispatchInLockOperationGap)]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait_Net11(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_TaskCompletionSource_WriteThenSetResult_ReadAfterAwait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_TaskCompletionSource_WriteThenSetResult_ReadAfterAwait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_TaskCompletionSource_PostCompletionWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_TaskCompletionSource_PostCompletionWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_TaskContinuation_WriteBeforeContinueWith_ReadInContinuation(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_TaskContinuation_WriteBeforeContinueWith_ReadInContinuation", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_TaskContinuation_WriteAfterContinueWith_ReadInContinuation(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_TaskContinuation_WriteAfterContinueWith_ReadInContinuation", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_AsyncContinuation_WriteBeforeAwait_ReadAfterResume(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_AsyncContinuation_WriteBeforeAwait_ReadAfterResume", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_AsyncContinuation_Instance_InitializeThenResume(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_AsyncContinuation_Instance_InitializeThenResume", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_AsyncContinuation_WriteAfterResume_ReadAfterJoin(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_AsyncContinuation_WriteAfterResume_ReadAfterJoin", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_AsyncContinuation_ConcurrentResumes_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_AsyncContinuation_ConcurrentResumes_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_RuntimeAsync_WriteBeforeAwait_ReadAfterResume(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_RuntimeAsync_WriteBeforeAwait_ReadAfterResume", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_RuntimeAsync_WriteAfterFirstResume_ReadAfterSecondResume(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_RuntimeAsync_WriteAfterFirstResume_ReadAfterSecondResume", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_RuntimeAsync_WriteAfterResume_ReadAfterJoin(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_RuntimeAsync_WriteAfterResume_ReadAfterJoin", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_RuntimeAsync_ConcurrentResumes_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_RuntimeAsync_ConcurrentResumes_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_HighContention_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_HighContention_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net11AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAndSynchronousWaiters_HighContention_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAndSynchronousWaiters_HighContention_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlim_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlim_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_HighContention_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_HighContention_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_WithCancellationToken_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_WithCancellationToken_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_WithTimeout_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_WithTimeout_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_CanceledWait_NoSharedAccess(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_CanceledWait_NoSharedAccess", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlimAsync_TimeoutExpires_NoSharedAccess(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlimAsync_TimeoutExpires_NoSharedAccess", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_SemaphoreSlim_MaximalInitialCount_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_SemaphoreSlim_MaximalInitialCount_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Monitor_HighContention_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Monitor_HighContention_WriteRead", sdk, plugin);
    
    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlim_HighContention_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Semaphore_HighContention_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlim_BatchRelease_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Semaphore_BatchRelease_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_GenericType_Static_DifferentInstantiations_WriteWrite_NoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_GenericType_Static_DifferentInstantiations_WriteWrite_NoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_GenericSelfReference_SharedCode_Static_DifferentInstantiations_WriteWrite(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_GenericSelfReference_SharedCode_Static_DifferentInstantiations_WriteWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_GenericType_StaticInitializer_DifferentInstantiations_WriteWrite_NoRace(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_GenericType_StaticInitializer_DifferentInstantiations_WriteWrite_NoRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Mutex_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Mutex_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Mutex_HighContention_WriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Mutex_HighContention_WriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_KernelSemaphore_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_KernelSemaphore_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_AutoResetEvent_WriteThenSet_WaitThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_AutoResetEvent_WriteThenSet_WaitThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ManualResetEvent_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ManualResetEvent_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ManualResetEvent_SetBeforeWrite_WriteReadRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ManualResetEvent_SetBeforeWrite_WriteReadRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SignalAndWait_PingPong(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SignalAndWait_PingPong", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_AbandonedMutex_WaiterStillOrdered(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_AbandonedMutex_WaiterStillOrdered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_WaitAll_TwoEvents_JoinsBothPublishers(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_WaitAll_TwoEvents_JoinsBothPublishers", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_WaitAny_WinnerOrdersAccess(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_WaitAny_WinnerOrdersAccess", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_WaitAny_LoserNotOrdered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_WaitAny_LoserNotOrdered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_WaitAny_AbandonedMutex_WaiterStillOrdered(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_WaitAny_AbandonedMutex_WaiterStillOrdered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_NestedLambda_CachedDelegate(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_NestedLambda_CachedDelegate", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CapturedDelegate_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CapturedDelegate_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net10WithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public async Task CanRenderReport(string sdk, string pluginFullTypeName)
    {
        // Arrange
        var timeProvider = new TestTimeProvider(DateTimeOffset.MinValue);
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject("Test_NoDataRace_ReferenceType_Static_CorrectLocks")
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = SkipSystemAssemblies })
            .WithRenderReport()
            .Build(sdk, testOutput, additionalData, timeProvider);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();
        var reportRenderer = services.GetRequiredService<IReportSummaryRenderer>();
        var reportWriter = services.GetRequiredService<IReportSummaryWriter>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var summary = plugin.CreateDiagnostics();
        var context = new SummaryRenderingContext(summary, plugin, plugin.ReportTemplates, ConfigurationJson: string.Empty, AnalysisWarnings: []);
        var exception = await Record.ExceptionAsync(() => reportWriter.Write(context, reportRenderer, CancellationToken.None));

        // Assert
        Assert.Null(exception);
    }

    [Theory]
    [MemberData(nameof(SdkVersions.Net10WithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public async Task CanRenderReport_WithAnalysisWarnings(string sdk, string pluginFullTypeName)
    {
        // Arrange
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject("Test_NoDataRace_ReferenceType_Static_CorrectLocks")
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = SkipSystemAssemblies })
            .Build(sdk, testOutput, additionalData);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();
        var reportRenderer = services.GetRequiredService<IReportSummaryRenderer>();
        const string warning = "Process 42 did not report the end of its events.";

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var context = new SummaryRenderingContext(
            plugin.CreateDiagnostics(),
            plugin,
            plugin.ReportTemplates,
            ConfigurationJson: string.Empty,
            AnalysisWarnings: [warning]);
        var html = reportRenderer.Render(context);

        // Assert
        Assert.Contains("Analysis Incomplete", html);
        Assert.Contains(warning, html);
        Assert.DoesNotContain("No Violations", html);
    }

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadPool_PreferLocal(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadPool_PreferLocal", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ThreadPool_WriteAfterStartingLocalWork(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ThreadPool_WriteAfterStartingLocalWork", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_WriteBeforeRegister(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_WriteBeforeRegister", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_CallbacksWithDistinctStates(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_CallbacksWithDistinctStates", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_CallbacksWithSharedState(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_CallbacksWithSharedState", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_CallbacksWithoutState(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_CallbacksWithoutState", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CancellationToken_OtherCallbackWithSameState(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CancellationToken_OtherCallbackWithSameState", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CancellationToken_RegisteringThreadsStayUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CancellationToken_RegisteringThreadsStayUnordered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CancellationToken_FirstRegisteringThreadsStayUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CancellationToken_FirstRegisteringThreadsStayUnordered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CancellationToken_FirstLinkingThreadsStayUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CancellationToken_FirstLinkingThreadsStayUnordered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_WriteBeforeFirstRegister(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_WriteBeforeFirstRegister", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_DisposeWaitsForCallback(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_DisposeWaitsForCallback", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_ReadAfterIsCompleted(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_ReadAfterIsCompleted", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_GeneratedRegex_SharedBetweenThreads(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_GeneratedRegex_SharedBetweenThreads", sdk, plugin, includeSystemFields: true);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task DataRace_Regex_MatchingThreadsStayUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Regex_MatchingThreadsStayUnordered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task DataRace_ArrayPool_RentingThreadsStayUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ArrayPool_RentingThreadsStayUnordered", sdk, plugin, targetEnvironmentVariables: SingleArrayPoolPartition);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task DataRace_ArrayPool_CompetingThreadsStayUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ArrayPool_CompetingThreadsStayUnordered", sdk, plugin, targetEnvironmentVariables: SingleArrayPoolPartition);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Lazy_ReadWhileOtherThreadCreatesValue(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Lazy_ReadWhileOtherThreadCreatesValue", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_BlockingCollection_ReadAfterCompleteAdding(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_BlockingCollection_ReadAfterCompleteAdding", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentDictionary_Enumeration(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentDictionary_Enumeration", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentStack_PushRangeThenPopRange(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentStack_PushRangeThenPopRange", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ObjectPool_ReturnThenGet(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ObjectPool_ReturnThenGet", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WhenAny_AlreadyCompleted(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WhenAny_AlreadyCompleted", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Plinq_ReadResults(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Plinq_ReadResults", sdk, plugin);

    [Theory(Skip = ParallelQueryMergeGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Plinq_EnumerateResults(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Plinq_EnumerateResults", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ReaderWriterLock_ProtectedWriteWrite(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ReaderWriterLock_ProtectedWriteWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SemaphoreSlim_ReadAfterCurrentCount(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SemaphoreSlim_ReadAfterCurrentCount", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Task_IdDoesNotOrderThreads(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Task_IdDoesNotOrderThreads", sdk, plugin);

    [Theory(Skip = RuntimeCounterGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public async Task CanDetectDataRace_InstrumentedSystemLibraries_Task_IdDoesNotOrderThreads(string sdk, string pluginFullTypeName)
    {
        // Arrange
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject("Test_DataRace_Task_IdDoesNotOrderThreads")
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = Array.Empty<string>() })
            .Build(sdk, testOutput, additionalData);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);

        // Assert
        Assert.NotEmpty(plugin.GetSubjectReports());
    }

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ParallelFor_IterationsWriteSameField(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ParallelFor_IterationsWriteSameField", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public async Task NoDataRace_InstrumentedSystemLibraries_Task_ReadAfterIsCompleted(string sdk, string pluginFullTypeName)
    {
        // Arrange
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject("Test_NoDataRace_Task_ReadAfterIsCompleted")
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(new { SkipInstrumentationForAssemblies = Array.Empty<string>() })
            .Build(sdk, testOutput, additionalData);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);

        // Assert
        Assert.Empty(plugin.GetSubjectReports());
    }

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Lazy_ValueConstructor_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Lazy_ValueConstructor_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConcurrentStack_ConstructorWritesAfterPushingItself(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConcurrentStack_ConstructorWritesAfterPushingItself", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConcurrentBag_ConstructorWritesAfterAddingItself(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConcurrentBag_ConstructorWritesAfterAddingItself", sdk, plugin);

    private static readonly string[] SkipSystemAssemblies = ["System.", "Microsoft."];


    private static object CreateConfiguration(bool enableStackTraceCollection)
    {
        return enableStackTraceCollection
            ? new
            {
                SkipInstrumentationForAssemblies = SkipSystemAssemblies,
                EnableStackTraceCollection = true,
                StackTraceCollectionMaxDepth = 8,
                StackTraceCollectionForFields = Array.Empty<string>()
            }
            : new
            {
                SkipInstrumentationForAssemblies = SkipSystemAssemblies,
                EnableStackTraceCollection = false
            };
    }

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ReaderWriterLockSlim_WriteThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ReaderWriterLockSlim_WriteThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ReaderWriterLockSlim_UpgradedWriteThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ReaderWriterLockSlim_UpgradedWriteThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ReaderWriterLockSlim_WritesUnderReadLock(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ReaderWriterLockSlim_WritesUnderReadLock", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ManualResetEventSlim_SetThenWait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ManualResetEventSlim_SetThenWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ManualResetEventSlim_WriteAfterSet(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ManualResetEventSlim_WriteAfterSet", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CountdownEvent_EverySignalBeforeWait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CountdownEvent_EverySignalBeforeWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CountdownEvent_WriteAfterSignal(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CountdownEvent_WriteAfterSignal", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Barrier_WriteBeforePhaseReadAfter(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Barrier_WriteBeforePhaseReadAfter", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Barrier_WriteAfterPhase(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Barrier_WriteAfterPhase", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentQueue_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentQueue_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConcurrentQueue_PostPublicationWrite(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConcurrentQueue_PostPublicationWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentStack_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentStack_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentBag_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentBag_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_SingleReader_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_SingleReader_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_Bounded_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_Bounded_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_WriteThenCompletePendingRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_WriteThenCompletePendingRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_SingleReader_WriteThenCompletePendingRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_SingleReader_WriteThenCompletePendingRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_Bounded_WriteThenCompletePendingRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_Bounded_WriteThenCompletePendingRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_WriteThenCompletePendingWrite(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_WriteThenCompletePendingWrite", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Channel_WriteThenCloseWithPendingRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Channel_WriteThenCloseWithPendingRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Channel_WriteAfterCompletingPendingRead(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Channel_WriteAfterCompletingPendingRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ThreadPoolQueueUserWorkItem_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ThreadPoolQueueUserWorkItem_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ThreadPoolQueueUserWorkItem_WriteAfterQueue(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ThreadPoolQueueUserWorkItem_WriteAfterQueue", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Semaphore_FullReleaseDoesNotShiftPermits(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Semaphore_FullReleaseDoesNotShiftPermits", sdk, plugin);

    [Theory(Skip = ArrayElementGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ArrayElement_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ArrayElement_WriteWriteRace", sdk, plugin);

    [Theory(Skip = EmbeddedStructFieldGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_EmbeddedStructField_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_EmbeddedStructField_WriteWriteRace", sdk, plugin);

    [Theory(Skip = IndirectAccessGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_RefParameter_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_RefParameter_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_LoopConditionalStore_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_LoopConditionalStore_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_AsCastReceiver_WriteWriteRace(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_AsCastReceiver_WriteWriteRace", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LockOnTypeObject_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LockOnTypeObject_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_LockOnTypeObject_AcrossGarbageCollection(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_LockOnTypeObject_AcrossGarbageCollection", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.Net10AndAboveWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SynchronizedMethod_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SynchronizedMethod_ProtectedWriteRead", sdk, plugin);

    [Theory(Skip = SynchronizedMethodGap)]
    [MemberData(nameof(SdkVersions.BelowNet10WithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SynchronizedMethod_ProtectedWriteRead_BeforeNet10(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SynchronizedMethod_ProtectedWriteRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConstructorEscape_WriteAfterFirstFieldAndThreadStart(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConstructorEscape_WriteAfterFirstFieldAndThreadStart", sdk, plugin);

    [Theory(Skip = ConstructorEscapeGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_ConstructorEscape_WriteAfterThreadStart(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_ConstructorEscape_WriteAfterThreadStart", sdk, plugin);

    [Theory(Skip = ThreadKeyedClocksGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Task_UnjoinedTasksOnOnePoolThread(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Task_UnjoinedTasksOnOnePoolThread", sdk, plugin, targetEnvironmentVariables: SinglePoolWorker);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WaitAll_ReadAfterWaitAll(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WaitAll_ReadAfterWaitAll", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WhenAll_ReadAfterAwait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WhenAll_ReadAfterAwait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WaitAll_TasksAlreadyCompleted(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WaitAll_TasksAlreadyCompleted", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WhenAll_TasksAlreadyCompleted(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WhenAll_TasksAlreadyCompleted", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WhenAll_ReadInContinuation(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WhenAll_ReadInContinuation", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_TaskFactory_ContinueWhenAll_ReadInContinuation(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_TaskFactory_ContinueWhenAll_ReadInContinuation", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_Task_WhenAllOfResults_ReadAfterWait(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_Task_WhenAllOfResults_ReadAfterWait", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_Task_WaitAll_UnawaitedTaskStaysUnordered(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_Task_WaitAll_UnawaitedTaskStaysUnordered", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ParallelInvoke_ReadAfterInvoke(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ParallelInvoke_ReadAfterInvoke", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ParallelFor_ReadAfterLoop(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ParallelFor_ReadAfterLoop", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ParallelFor_BodyThrows(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ParallelFor_BodyThrows", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ParallelForEach_ReadAfterLoop(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ParallelForEach_ReadAfterLoop", sdk, plugin);

    [Theory(Skip = SpinLockGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_SpinLock_ProtectedWriteRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_SpinLock_ProtectedWriteRead", sdk, plugin);

    [Theory(Skip = ValueTypePublicationGap)]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_ConcurrentQueueOfValueType_PublishThenRead(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_ConcurrentQueueOfValueType_PublishThenRead", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task NoDataRace_CancellationToken_CancelThenObserve(string sdk, string plugin)
        => AssertDoesNotDetectDataRace("Test_NoDataRace_CancellationToken_CancelThenObserve", sdk, plugin);

    [Theory]
    [MemberData(nameof(SdkVersions.AllWithFastTrackOnly), MemberType = typeof(SdkVersions))]
    public Task CanDetectDataRace_CancellationToken_WriteAfterCancel(string sdk, string plugin)
        => AssertDetectsDataRace("Test_DataRace_CancellationToken_WriteAfterCancel", sdk, plugin);

    private async Task AssertDetectsDataRace(
        string subjectArgs,
        string sdk,
        string pluginFullTypeName,
        bool enableStackTraceCollection = false,
        KeyValuePair<string, string>[]? targetEnvironmentVariables = null)
    {
        // Arrange
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        var builder = E2ETestBuilder
            .ForSubject(subjectArgs)
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(CreateConfiguration(enableStackTraceCollection));
        if (targetEnvironmentVariables is not null)
            builder.WithTargetEnvironmentVariables(targetEnvironmentVariables);
        using var services = builder.Build(sdk, testOutput, additionalData);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var subjectReports = plugin.GetSubjectReports().ToList();

        // Assert
        Assert.NotEmpty(subjectReports);
        var report = subjectReports.First();
        Assert.Equal(plugin.ReportCategory, report.Category);
    }

    private async Task AssertDetectsDataRaceOnAtomicCounter(
        string subjectArgs,
        string sdk,
        string pluginFullTypeName,
        string atomicAccessType,
        bool reportPlainReadsRacingWithAtomicWrites = false)
    {
        // Arrange
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject(subjectArgs)
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(new
            {
                SkipInstrumentationForAssemblies = SkipSystemAssemblies,
                ReportPlainReadsRacingWithAtomicWrites = reportPlainReadsRacingWithAtomicWrites
            })
            .Build(sdk, testOutput, additionalData);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        await analysisWorker.ExecuteAsync(CancellationToken.None);
        var subjectReports = plugin.GetSubjectReports().ToList();

        // Assert
        Assert.NotEmpty(subjectReports);
        Assert.All(subjectReports, report => Assert.EndsWith(".Test_Atomic_ValueType_Static", report.Target));
        Assert.Contains(subjectReports, report => report.Title.StartsWith($"{atomicAccessType} ") || report.Title.Contains($"↔ {atomicAccessType} "));
    }

    private async Task AssertDoesNotDetectDataRace(
        string subjectArgs,
        string sdk,
        string pluginFullTypeName,
        bool enableStackTraceCollection = false,
        bool includeSystemFields = false)
    {
        // Arrange
        var additionalData = TestPluginAdditionalData.CreateWithFieldsAccessInstrumentationEnabled();
        using var services = E2ETestBuilder
            .ForSubject(subjectArgs)
            .WithTestPlugin(pluginFullTypeName)
            .WithPluginConfiguration(CreateConfiguration(enableStackTraceCollection))
            .Build(sdk, testOutput, additionalData);
        var plugin = GetTestPlugin(services);
        var analysisWorker = services.GetRequiredService<IAnalysisWorker>();

        // Execute
        var outcome = await analysisWorker.ExecuteAsync(CancellationToken.None);
        var reports = includeSystemFields
            ? plugin.CreateDiagnostics().GetAllReports()
            : plugin.GetSubjectReports();

        // Assert
        Assert.Empty(outcome.Gaps);
        Assert.Empty(reports);
    }

    private ITestPlugin GetTestPlugin(IServiceProvider serviceProvider)
    {
        return serviceProvider.GetService<TestFastTrackPlugin>()
            ?? throw new InvalidOperationException($"Plugin must be a {nameof(TestFastTrackPlugin)}.");
    }
}

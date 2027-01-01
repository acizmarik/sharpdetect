// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

namespace SharpDetect.E2ETests.Subject
{
    public static partial class Program
    {
        public static void Main(string[] args)
        {
            Thread.CurrentThread.Name = "TEST_MainThread";
            Console.WriteLine("Args: " + args[0]);

            if (args[0] == nameof(Test_EchoArguments))
            {
                Test_EchoArguments(args);
                return;
            }

            if (args[0] == nameof(Test_LoadAssemblies))
            {
                Test_LoadAssemblies(args);
                return;
            }

            // Shadow runtime integrity tests
            switch (args[0])
            {
                case nameof(Test_ShadowCallstack_MonitorWait_ReentrancyWithPulse):
                    Test_ShadowCallstack_MonitorWait_ReentrancyWithPulse();
                    break;
                case nameof(Test_ShadowCallstack_MonitorTryEnter_LockNotTaken):
                    Test_ShadowCallstack_MonitorTryEnter_LockNotTaken();
                    break;
                case nameof(Test_ShadowCallstack_MonitorPulse):
                    Test_ShadowCallstack_MonitorPulse();
                    break;
                case nameof(Test_ShadowCallstack_MonitorPulseAll):
                    Test_ShadowCallstack_MonitorPulseAll();
                    break;
                case nameof(Test_ShadowCallstack_SyncMethodThrowsInsideTaskBody):
                    Test_ShadowCallstack_SyncMethodThrowsInsideTaskBody();
                    break;
                case nameof(Test_ShadowCallstack_FaultedTaskJoinThrows):
                    Test_ShadowCallstack_FaultedTaskJoinThrows();
                    break;
                case nameof(Test_ShadowCallstack_SemaphoreWaitCanceledWhileBlocked):
                    Test_ShadowCallstack_SemaphoreWaitCanceledWhileBlocked();
                    break;
                case nameof(Test_ShadowCallstack_ReflectionInvokedMethodThrowsInsideTaskBody):
                    Test_ShadowCallstack_ReflectionInvokedMethodThrowsInsideTaskBody();
                    break;
                case nameof(Test_ShadowCallstack_ValueTypeDictionaryMissingKey):
                    Test_ShadowCallstack_ValueTypeDictionaryMissingKey();
                    break;
#if NET10_0_OR_GREATER
                case nameof(Test_ShadowCallstack_MonitorExitIfLockTaken):
                    Test_ShadowCallstack_MonitorExitIfLockTaken();
                    break;
#endif
            }
            
            // Method interpretation events
            switch (args[0])
            {
                case nameof(Test_MonitorMethods_EnterExit1):
                    Test_MonitorMethods_EnterExit1();
                    break;
                case nameof(Test_MonitorMethods_EnterExit2):
                    Test_MonitorMethods_EnterExit2();
                    break;
                case nameof(Test_MonitorMethods_TryEnterExit1):
                    Test_MonitorMethods_TryEnterExit1();
                    break;
                case nameof(Test_MonitorMethods_TryEnterExit2):
                    Test_MonitorMethods_TryEnterExit2();
                    break;
                case nameof(Test_MonitorMethods_TryEnterExit3):
                    Test_MonitorMethods_TryEnterExit3();
                    break;
                case nameof(Test_MonitorMethods_EnterExitLoop):
                    Test_MonitorMethods_EnterExitLoop();
                    break;
                case nameof(Test_MonitorMethods_TryEnterExitLoop):
                    Test_MonitorMethods_TryEnterExitLoop();
                    break;
                case nameof(Test_MonitorMethods_Wait1):
                    Test_MonitorMethods_Wait1();
                    break;
                case nameof(Test_MonitorMethods_Wait2):
                    Test_MonitorMethods_Wait2();
                    break;
                case nameof(Test_MonitorMethods_Wait3_Reentrancy):
                    Test_MonitorMethods_Wait3_Reentrancy();
                    break;
#if NET10_0_OR_GREATER
                case nameof(Test_MonitorMethods_ExitIfLockTaken):
                    Test_MonitorMethods_ExitIfLockTaken();
                    break;
#endif
                case nameof(Test_MonitorMethods_ContendedEnterExit):
                    Test_MonitorMethods_ContendedEnterExit();
                    break;
                case nameof(Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockRelease):
                    Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockRelease();
                    break;
                case nameof(Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait):
                    Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait();
                    break;
#if NET9_0_OR_GREATER
                case nameof(Test_LockMethods_LockInSynchronizationContextWaitOfContendedLock):
                    Test_LockMethods_LockInSynchronizationContextWaitOfContendedLock();
                    break;
#endif
                case nameof(Test_MonitorMethods_SynchronizedMethod):
                    Test_MonitorMethods_SynchronizedMethod();
                    break;
                case nameof(Test_MonitorMethods_SynchronizedMethodLoop):
                    Test_MonitorMethods_SynchronizedMethodLoop();
                    break;
                case nameof(Test_ThreadMethods_Join1):
                    Test_ThreadMethods_Join1();
                    break;
                case nameof(Test_ThreadMethods_Join2):
                    Test_ThreadMethods_Join2();
                    break;
                case nameof(Test_ThreadMethods_Join3):
                    Test_ThreadMethods_Join3();
                    break;
                case nameof(Test_ThreadMethods_StartCallback1):
                    Test_ThreadMethods_StartCallback1();
                    break;
                case nameof(Test_ThreadMethods_get_CurrentThread):
                    Test_ThreadMethods_get_CurrentThread();
                    break;
                case nameof(Test_TaskMethods_ScheduleAndStart1):
                    Test_TaskMethods_ScheduleAndStart1();
                    break;
                case nameof(Test_TaskMethods_InnerInvoke1):
                    Test_TaskMethods_InnerInvoke1();
                    break;
                case nameof(Test_TaskMethods_Wait1):
                    Test_TaskMethods_Wait1();
                    break;
                case nameof(Test_TaskMethods_Wait2):
                    Test_TaskMethods_Wait2();
                    break;
                case nameof(Test_TaskMethods_Wait3):
                    Test_TaskMethods_Wait3();
                    break;
                case nameof(Test_TaskMethods_Wait4):
                    Test_TaskMethods_Wait4();
                    break;
                case nameof(Test_TaskMethods_Wait5):
                    Test_TaskMethods_Wait5();
                    break;
                case nameof(Test_TaskMethods_Result1):
                    Test_TaskMethods_Result1();
                    break;
                case nameof(Test_TaskMethods_Await1):
                    Test_TaskMethods_Await1();
                    break;
                case nameof(Test_TaskMethods_Await2):
                    Test_TaskMethods_Await2();
                    break;
                case nameof(Test_TaskMethods_ContinueWith1):
                    Test_TaskMethods_ContinueWith1();
                    break;
                case nameof(Test_TaskMethods_ContinueWith2):
                    Test_TaskMethods_ContinueWith2();
                    break;
#if NET9_0_OR_GREATER
                case nameof(Test_LockMethods_EnterExit1):
                    Test_LockMethods_EnterExit1();
                    break;
                case nameof(Test_LockMethods_EnterExit2):
                    Test_LockMethods_EnterExit2();
                    break;
                case nameof(Test_LockMethods_TryEnterExit1):
                    Test_LockMethods_TryEnterExit1();
                    break;
                case nameof(Test_LockMethods_TryEnterExit2):
                    Test_LockMethods_TryEnterExit2();
                    break;
                case nameof(Test_LockMethods_TryEnterExit3):
                    Test_LockMethods_TryEnterExit3();
                    break;
                case nameof(Test_NoDataRace_Lock_TryEnterWithTimeSpan):
                    Test_NoDataRace_Lock_TryEnterWithTimeSpan();
                    break;
#endif
                case nameof(Test_LockMethods_PolyfillOutsideCoreLib):
                    Test_LockMethods_PolyfillOutsideCoreLib();
                    break;
                case nameof(Test_MutexMethods_WaitOneRelease1):
                    Test_MutexMethods_WaitOneRelease1();
                    break;
                case nameof(Test_MutexMethods_WaitOneRelease2):
                    Test_MutexMethods_WaitOneRelease2();
                    break;
                case nameof(Test_SemaphoreMethods_WaitOneRelease1):
                    Test_SemaphoreMethods_WaitOneRelease1();
                    break;
                case nameof(Test_SemaphoreMethods_WaitOneRelease2):
                    Test_SemaphoreMethods_WaitOneRelease2();
                    break;
                case nameof(Test_EventWaitHandleMethods_AutoReset_SetWaitOne):
                    Test_EventWaitHandleMethods_AutoReset_SetWaitOne();
                    break;
                case nameof(Test_EventWaitHandleMethods_ManualReset_SetWaitOne):
                    Test_EventWaitHandleMethods_ManualReset_SetWaitOne();
                    break;
                case nameof(Test_SignalAndWaitMethods_Events):
                    Test_SignalAndWaitMethods_Events();
                    break;
                case nameof(Test_SignalAndWaitMethods_MutexSignal):
                    Test_SignalAndWaitMethods_MutexSignal();
                    break;
                case nameof(Test_AbandonedMutexExceptionMethods_Construct):
                    Test_AbandonedMutexExceptionMethods_Construct();
                    break;
                case nameof(Test_WaitMultipleMethods_WaitAll):
                    Test_WaitMultipleMethods_WaitAll();
                    break;
                case nameof(Test_WaitMultipleMethods_WaitAny):
                    Test_WaitMultipleMethods_WaitAny();
                    break;
                case nameof(Test_EventWaitHandleMethods_ManualReset_SetResetSet):
                    Test_EventWaitHandleMethods_ManualReset_SetResetSet();
                    break;
                case nameof(Test_LazyMethods_ValueConstructor):
                    Test_LazyMethods_ValueConstructor();
                    break;
                case nameof(Test_ConcurrentDictionaryMethods_Store):
                    Test_ConcurrentDictionaryMethods_Store();
                    break;
                case nameof(Test_ConcurrentDictionaryMethods_LoadByRef):
                    Test_ConcurrentDictionaryMethods_LoadByRef();
                    break;
                case nameof(Test_ConcurrentDictionaryMethods_GetOrAdd):
                    Test_ConcurrentDictionaryMethods_GetOrAdd();
                    break;
                case nameof(Test_ConcurrentDictionaryMethods_AddOrUpdate):
                    Test_ConcurrentDictionaryMethods_AddOrUpdate();
                    break;
                case nameof(Test_TaskCompletionSource_TrySetResult):
                    Test_TaskCompletionSource_TrySetResult();
                    break;
                case nameof(Test_TaskCompletionSource_TrySetResultNonGeneric):
                    Test_TaskCompletionSource_TrySetResultNonGeneric();
                    break;
                case nameof(Test_TaskCompletionSource_TrySetException):
                    Test_TaskCompletionSource_TrySetException();
                    break;
                case nameof(Test_TaskCompletionSource_TrySetCanceled):
                    Test_TaskCompletionSource_TrySetCanceled();
                    break;
            }

            // Field events
            switch (args[0])
            {
                // Regular fields
                case nameof(Test_Field_ValueType_Instance_Read):
                    Test_Field_ValueType_Instance_Read();
                    break;
                case nameof(Test_Field_ValueType_Instance_Write):
                    Test_Field_ValueType_Instance_Write();
                    break;
                case nameof(Test_Field_ReferenceType_Instance_Read):
                    Test_Field_ReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_ReferenceType_Instance_Write):
                    Test_Field_ReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_ValueType_OnValueType_Instance_Read):
                    Test_Field_ValueType_OnValueType_Instance_Read();
                    break;
                case nameof(Test_Field_ValueType_OnValueType_Instance_Write):
                    Test_Field_ValueType_OnValueType_Instance_Write();
                    break;
                case nameof(Test_Field_ReferenceType_OnValueType_Instance_Read):
                    Test_Field_ReferenceType_OnValueType_Instance_Read();
                    break;
                case nameof(Test_Field_ReferenceType_OnValueType_Instance_Write):
                    Test_Field_ReferenceType_OnValueType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_ValueType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromType_ValueType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_ValueType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromType_ValueType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_ReferenceType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromType_ReferenceType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_ReferenceType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromType_ReferenceType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromMethod_ValueType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromMethod_ValueType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromMethod_ValueType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromMethod_ValueType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromMethod_ReferenceType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromMethod_ReferenceType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromMethod_ReferenceType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromMethod_ReferenceType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromBoth_ValueType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromBoth_ValueType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromBoth_ValueType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromBoth_ValueType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromBoth_ReferenceType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromBoth_ReferenceType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromBoth_ReferenceType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromBoth_ReferenceType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_ValueType_OnValueType_Instance_Read):
                    Test_Field_Generic_FromType_ValueType_OnValueType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_ValueType_OnValueType_Instance_Write):
                    Test_Field_Generic_FromType_ValueType_OnValueType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_ReferenceType_OnValueType_Instance_Read):
                    Test_Field_Generic_FromType_ReferenceType_OnValueType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_ReferenceType_OnValueType_Instance_Write):
                    Test_Field_Generic_FromType_ReferenceType_OnValueType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_ArrayOfValueType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromType_ArrayOfValueType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_ArrayOfValueType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromType_ArrayOfValueType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_ArrayOfReferenceType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromType_ArrayOfReferenceType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_ArrayOfReferenceType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromType_ArrayOfReferenceType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_NestedGeneric_ValueType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromType_NestedGeneric_ValueType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_NestedGeneric_ValueType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromType_NestedGeneric_ValueType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_FromType_NestedGeneric_ReferenceType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_FromType_NestedGeneric_ReferenceType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_FromType_NestedGeneric_ReferenceType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_FromType_NestedGeneric_ReferenceType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_MultiParam_ValueType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_MultiParam_ValueType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_MultiParam_ValueType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_MultiParam_ValueType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_Generic_MultiParam_ReferenceType_OnReferenceType_Instance_Read):
                    Test_Field_Generic_MultiParam_ReferenceType_OnReferenceType_Instance_Read();
                    break;
                case nameof(Test_Field_Generic_MultiParam_ReferenceType_OnReferenceType_Instance_Write):
                    Test_Field_Generic_MultiParam_ReferenceType_OnReferenceType_Instance_Write();
                    break;
                case nameof(Test_Field_ValueType_Static_Read):
                    Test_Field_ValueType_Static_Read();
                    break;
                case nameof(Test_Field_ValueType_Static_Write):
                    Test_Field_ValueType_Static_Write();
                    break;
                case nameof(Test_Field_ReferenceType_Static_Read):
                    Test_Field_ReferenceType_Static_Read();
                    break;
                case nameof(Test_Field_ReferenceType_Static_Write):
                    Test_Field_ReferenceType_Static_Write();
                    break;
                // Properties
                case nameof(Test_Property_ValueType_Instance_Read):
                    Test_Property_ValueType_Instance_Read();
                    break;
                case nameof(Test_Property_ValueType_Instance_Write):
                    Test_Property_ValueType_Instance_Write();
                    break;
                case nameof(Test_Property_ReferenceType_Instance_Read):
                    Test_Property_ReferenceType_Instance_Read();
                    break;
                case nameof(Test_Property_ReferenceType_Instance_Write):
                    Test_Property_ReferenceType_Instance_Write();
                    break;
                case nameof(Test_Property_ValueType_Static_Read):
                    Test_Property_ValueType_Static_Read();
                    break;
                case nameof(Test_Property_ValueType_Static_Write):
                    Test_Property_ValueType_Static_Write();
                    break;
                case nameof(Test_Property_ReferenceType_Static_Read):
                    Test_Property_ReferenceType_Static_Read();
                    break;
                case nameof(Test_Property_ReferenceType_Static_Write):
                    Test_Property_ReferenceType_Static_Write();
                    break;
                // Volatile fields
                case nameof(Test_Field_Volatile_ValueType_Static_Read):
                    Test_Field_Volatile_ValueType_Static_Read();
                    break;
                case nameof(Test_Field_Volatile_ValueType_Static_Write):
                    Test_Field_Volatile_ValueType_Static_Write();
                    break;
                case nameof(Test_Field_Volatile_ValueType_GenericStatic_Write):
                    Test_Field_Volatile_ValueType_GenericStatic_Write();
                    break;
                case nameof(Test_Field_Volatile_ValueType_Instance_Read):
                    Test_Field_Volatile_ValueType_Instance_Read();
                    break;
                case nameof(Test_Field_Volatile_ValueType_Instance_Write):
                    Test_Field_Volatile_ValueType_Instance_Write();
                    break;
                case nameof(Test_Field_ValueType_Static_TernaryWrite):
                    Test_Field_ValueType_Static_TernaryWrite();
                    break;
                case nameof(Test_Field_Volatile_ValueType_Static_TernaryWrite):
                    Test_Field_Volatile_ValueType_Static_TernaryWrite();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Static_Increment):
                    Test_Field_Atomic_ValueType_Static_Increment();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Static_CompareExchange):
                    Test_Field_Atomic_ValueType_Static_CompareExchange();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Static_CompareExchangeComputedArguments):
                    Test_Field_Atomic_ValueType_Static_CompareExchangeComputedArguments();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Local_Increment):
                    Test_Field_Atomic_ValueType_Local_Increment();
                    break;
                case nameof(Test_Field_VolatileCall_ValueType_Static_Read):
                    Test_Field_VolatileCall_ValueType_Static_Read();
                    break;
                case nameof(Test_Field_VolatileCall_ValueType_Static_Write):
                    Test_Field_VolatileCall_ValueType_Static_Write();
                    break;
                case nameof(Test_Field_VolatileCall_ValueType_GenericStatic_Write):
                    Test_Field_VolatileCall_ValueType_GenericStatic_Write();
                    break;
                case nameof(Test_Field_GenericMethodInstantiations_Static_Write):
                    Test_Field_GenericMethodInstantiations_Static_Write();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Instance_Increment):
                    Test_Field_Atomic_ValueType_Instance_Increment();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Instance_CompareExchange):
                    Test_Field_Atomic_ValueType_Instance_CompareExchange();
                    break;
                case nameof(Test_Field_Atomic_ExchangeReleasesAfterValueArgument):
                    Test_Field_Atomic_ExchangeReleasesAfterValueArgument();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeInsideCoreLib):
                    Test_Field_Atomic_CompareExchangeInsideCoreLib();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeFails):
                    Test_Field_Atomic_CompareExchangeFails();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeComparandThroughBranch):
                    Test_Field_Atomic_CompareExchangeComparandThroughBranch();
                    break;
                case nameof(Test_Field_Atomic_ExchangeConditionalValue):
                    Test_Field_Atomic_ExchangeConditionalValue();
                    break;
                case nameof(Test_Field_Atomic_ExchangeConditionalValue_Instance):
                    Test_Field_Atomic_ExchangeConditionalValue_Instance();
                    break;
                case nameof(Test_Field_Atomic_IncrementConditionalLocation):
                    Test_Field_Atomic_IncrementConditionalLocation();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfGenericParameter):
                    Test_Field_Atomic_CompareExchangeOfGenericParameter();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfBaseClassConstrainedParameter):
                    Test_Field_Atomic_CompareExchangeOfBaseClassConstrainedParameter();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfGenericBaseClassConstrainedParameter):
                    Test_Field_Atomic_CompareExchangeOfGenericBaseClassConstrainedParameter();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfForeignBaseClassConstrainedParameter):
                    Test_Field_Atomic_CompareExchangeOfForeignBaseClassConstrainedParameter();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfDoubleNaN):
                    Test_Field_Atomic_CompareExchangeOfDoubleNaN();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfDoubleNegativeZero):
                    Test_Field_Atomic_CompareExchangeOfDoubleNegativeZero();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfSingleNaN):
                    Test_Field_Atomic_CompareExchangeOfSingleNaN();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfStruct):
                    Test_Field_Atomic_CompareExchangeOfStruct();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfUnconstrainedGenericParameter):
                    Test_Field_Atomic_CompareExchangeOfUnconstrainedGenericParameter();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfEnum):
                    Test_Field_Atomic_CompareExchangeOfEnum();
                    break;
                case nameof(Test_Field_Atomic_CompareExchangeOfByte):
                    Test_Field_Atomic_CompareExchangeOfByte();
                    break;
                case nameof(Test_Field_Atomic_GenericAndOfEnum):
                    Test_Field_Atomic_GenericAndOfEnum();
                    break;
                case nameof(Test_Field_Atomic_GenericOrOfEnum):
                    Test_Field_Atomic_GenericOrOfEnum();
                    break;
                case nameof(Test_Field_Atomic_ValueType_OnValueType_Instance_Increment):
                    Test_Field_Atomic_ValueType_OnValueType_Instance_Increment();
                    break;
                case nameof(Test_Field_VolatileCall_ValueType_Instance_Read):
                    Test_Field_VolatileCall_ValueType_Instance_Read();
                    break;
                case nameof(Test_Field_VolatileCall_ValueType_Instance_Write):
                    Test_Field_VolatileCall_ValueType_Instance_Write();
                    break;
                case nameof(Test_Field_Atomic_ValueType_Static_Read):
                    Test_Field_Atomic_ValueType_Static_Read();
                    break;
                case nameof(Test_Field_Atomic_ReferenceType_Static_CompareExchange):
                    Test_Field_Atomic_ReferenceType_Static_CompareExchange();
                    break;
                case nameof(Test_Field_Atomic_ReferenceType_Instance_CompareExchange):
                    Test_Field_Atomic_ReferenceType_Instance_CompareExchange();
                    break;
                case nameof(Test_Field_VolatileCall_ReferenceType_Static_Read):
                    Test_Field_VolatileCall_ReferenceType_Static_Read();
                    break;
                case nameof(Test_Field_VolatileCall_ReferenceType_Static_Write):
                    Test_Field_VolatileCall_ReferenceType_Static_Write();
                    break;
                case nameof(Test_Field_ThreadVolatileCall_ValueType_Static_Read):
                    Test_Field_ThreadVolatileCall_ValueType_Static_Read();
                    break;
                case nameof(Test_Field_ThreadVolatileCall_ValueType_Static_Write):
                    Test_Field_ThreadVolatileCall_ValueType_Static_Write();
                    break;
                case nameof(Test_Field_ThreadVolatileCall_ValueType_Instance_Read):
                    Test_Field_ThreadVolatileCall_ValueType_Instance_Read();
                    break;
                case nameof(Test_Field_ThreadVolatileCall_ValueType_Instance_Write):
                    Test_Field_ThreadVolatileCall_ValueType_Instance_Write();
                    break;
                case nameof(Test_Field_ThreadVolatileCall_ReferenceType_Static_Read):
                    Test_Field_ThreadVolatileCall_ReferenceType_Static_Read();
                    break;
                case nameof(Test_Field_ThreadVolatileCall_ReferenceType_Static_Write):
                    Test_Field_ThreadVolatileCall_ReferenceType_Static_Write();
                    break;
                case nameof(Test_Field_ReferenceType_Instance_TernaryValueWrite):
                    Test_Field_ReferenceType_Instance_TernaryValueWrite();
                    break;
                case nameof(Test_Field_ReferenceType_Instance_TernaryReceiverRead):
                    Test_Field_ReferenceType_Instance_TernaryReceiverRead();
                    break;
                case nameof(Test_Field_ReferenceType_OnValueType_InitOnlyObjectWrite):
                    Test_Field_ReferenceType_OnValueType_InitOnlyObjectWrite();
                    break;
                case nameof(Test_Field_ValueType_OnConstructedValueType_Instance_Read):
                    Test_Field_ValueType_OnConstructedValueType_Instance_Read();
                    break;
                case nameof(Test_Field_ValueType_OnConstructedGenericValueType_Instance_Read):
                    Test_Field_ValueType_OnConstructedGenericValueType_Instance_Read();
                    break;
                case nameof(Test_Field_Prefixed_VolatileUnaligned_Instance_Read):
                    Test_Field_Prefixed_VolatileUnaligned_Instance_Read();
                    break;
                case nameof(Test_Field_Prefixed_UnalignedVolatile_Instance_Read):
                    Test_Field_Prefixed_UnalignedVolatile_Instance_Read();
                    break;
                case nameof(Test_Field_Prefixed_Unaligned_Instance_Read):
                    Test_Field_Prefixed_Unaligned_Instance_Read();
                    break;
                case nameof(Test_Field_Prefixed_VolatileUnaligned_BranchTarget_Instance_Read):
                    Test_Field_Prefixed_VolatileUnaligned_BranchTarget_Instance_Read();
                    break;
                case nameof(Test_Field_Prefixed_VolatileUnaligned_Instance_Write):
                    Test_Field_Prefixed_VolatileUnaligned_Instance_Write();
                    break;
                case nameof(Test_Field_Prefixed_UnalignedVolatile_Instance_Write):
                    Test_Field_Prefixed_UnalignedVolatile_Instance_Write();
                    break;
                case nameof(Test_Field_Prefixed_Unaligned_Instance_Write):
                    Test_Field_Prefixed_Unaligned_Instance_Write();
                    break;
                case nameof(Test_Field_Prefixed_TailCall_Static_Increment):
                    Test_Field_Prefixed_TailCall_Static_Increment();
                    break;
                case nameof(Test_Field_ValueType_OnForeignNewObj_Instance_Write):
                    Test_Field_ValueType_OnForeignNewObj_Instance_Write();
                    break;
            }

            // Array events
            switch (args[0])
            {
                case nameof(Test_Array_I_Read):
                    Test_Array_I_Read();
                    break;
                case nameof(Test_Array_I_Write):
                    Test_Array_I_Write();
                    break;
                case nameof(Test_Array_I1_Read):
                    Test_Array_I1_Read();
                    break;
                case nameof(Test_Array_I1_Write):
                    Test_Array_I1_Write();
                    break;
                case nameof(Test_Array_I2_Read):
                    Test_Array_I2_Read();
                    break;
                case nameof(Test_Array_I2_Write):
                    Test_Array_I2_Write();
                    break;
                case nameof(Test_Array_I4_Read):
                    Test_Array_I4_Read();
                    break;
                case nameof(Test_Array_I4_Write):
                    Test_Array_I4_Write();
                    break;
                case nameof(Test_Array_I8_Read):
                    Test_Array_I8_Read();
                    break;
                case nameof(Test_Array_I8_Write):
                    Test_Array_I8_Write();
                    break;
                case nameof(Test_Array_U1_Read):
                    Test_Array_U1_Read();
                    break;
                case nameof(Test_Array_U1_Write):
                    Test_Array_U1_Write();
                    break;
                case nameof(Test_Array_U2_Read):
                    Test_Array_U2_Read();
                    break;
                case nameof(Test_Array_U2_Write):
                    Test_Array_U2_Write();
                    break;
                case nameof(Test_Array_U4_Read):
                    Test_Array_U4_Read();
                    break;
                case nameof(Test_Array_U4_Write):
                    Test_Array_U4_Write();
                    break;
                case nameof(Test_Array_U8_Read):
                    Test_Array_U8_Read();
                    break;
                case nameof(Test_Array_U8_Write):
                    Test_Array_U8_Write();
                    break;
                case nameof(Test_Array_R4_Read):
                    Test_Array_R4_Read();
                    break;
                case nameof(Test_Array_R4_Write):
                    Test_Array_R4_Write();
                    break;
                case nameof(Test_Array_R8_Read):
                    Test_Array_R8_Read();
                    break;
                case nameof(Test_Array_R8_Write):
                    Test_Array_R8_Write();
                    break;
                case nameof(Test_Array_Ref_Read):
                    Test_Array_Ref_Read();
                    break;
                case nameof(Test_Array_Ref_Write):
                    Test_Array_Ref_Write();
                    break;
                case nameof(Test_Array_Struct_Read):
                    Test_Array_Struct_Read();
                    break;
                case nameof(Test_Array_Struct_Write):
                    Test_Array_Struct_Write();
                    break;
            }

            // Concurrency issues detection
            switch (args[0])
            {
                case nameof(Test_NoDeadlock):
                    Test_NoDeadlock();
                    break;
                case nameof(Test_Deadlock_SimpleDeadlock_UsingMonitor):
                    Test_Deadlock_SimpleDeadlock_UsingMonitor();
                    break;
#if NET9_0_OR_GREATER
                case nameof(Test_Deadlock_SimpleDeadlock_UsingLock):
                    Test_Deadlock_SimpleDeadlock_UsingLock();
                    break;
#endif
                case nameof(Test_Deadlock_ThreadJoinDeadlock):
                    Test_Deadlock_ThreadJoinDeadlock();
                    break;
                case nameof(Test_Deadlock_SimpleDeadlock_UsingReaderWriterLockSlimWriteLocks):
                    Test_Deadlock_SimpleDeadlock_UsingReaderWriterLockSlimWriteLocks();
                    break;
                case nameof(Test_NoDeadlock_ReaderWriterLockSlimReadLocksInOppositeOrder):
                    Test_NoDeadlock_ReaderWriterLockSlimReadLocksInOppositeOrder();
                    break;
                case nameof(Test_Deadlock_MixedMonitorAndThreadJoinDeadlock):
                    Test_Deadlock_MixedMonitorAndThreadJoinDeadlock();
                    break;
                case nameof(Test_Deadlock_ThreeThreadLockCycle):
                    Test_Deadlock_ThreeThreadLockCycle();
                    break;
                case nameof(Test_Deadlock_AfterReentrantMonitorExit):
                    Test_Deadlock_AfterReentrantMonitorExit();
                    break;
                case nameof(Test_Deadlock_AfterMonitorWaitInReentrantLock):
                    Test_Deadlock_AfterMonitorWaitInReentrantLock();
                    break;
                case nameof(Test_Deadlock_AfterReaderWriterLockSlimDowngrade):
                    Test_Deadlock_AfterReaderWriterLockSlimDowngrade();
                    break;
                case nameof(Test_NoDeadlock_JoinExitedThreadThatWaitedForLock):
                    Test_NoDeadlock_JoinExitedThreadThatWaitedForLock();
                    break;
                case nameof(Test_DataRace_ReferenceType_Static_ReadWriteRace):
                    Test_DataRace_ReferenceType_Static_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_ValueType_Static_ReadWriteRace):
                    Test_DataRace_ValueType_Static_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_DeepStack_HelperWriteRace):
                    Test_DataRace_DeepStack_HelperWriteRace();
                    break;
                case nameof(Test_DataRace_ReferenceType_Instance_ReadWriteRace):
                    Test_DataRace_ReferenceType_Instance_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_ValueType_Instance_ReadWriteRace):
                    Test_DataRace_ValueType_Instance_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_CrossAssembly_Instance_ReadWriteRace):
                    Test_DataRace_CrossAssembly_Instance_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_CrossAssembly_Static_ReadWriteRace):
                    Test_DataRace_CrossAssembly_Static_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_CrossAssembly_ChildProcessWithOwnAssemblyCopies):
                    Test_DataRace_CrossAssembly_ChildProcessWithOwnAssemblyCopies();
                    break;
                case nameof(Test_DataRace_GenericSelfReference_Instance_ReadWriteRace):
                    Test_DataRace_GenericSelfReference_Instance_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_GenericSelfReference_Static_ReadWriteRace):
                    Test_DataRace_GenericSelfReference_Static_ReadWriteRace();
                    break;
                case nameof(Test_DataRace_GenericSelfReference_SharedCode_Static_ReadWriteRace):
                    Test_DataRace_GenericSelfReference_SharedCode_Static_ReadWriteRace();
                    break;
                case nameof(Test_NoDataRace_GenericSelfReference_SharedCode_Static_DifferentInstantiations_WriteWrite):
                    Test_NoDataRace_GenericSelfReference_SharedCode_Static_DifferentInstantiations_WriteWrite();
                    break;
                case nameof(Test_DataRace_ReferenceType_Static_WriteReadRace):
                    Test_DataRace_ReferenceType_Static_WriteReadRace();
                    break;
                case nameof(Test_DataRace_ValueType_Static_WriteReadRace):
                    Test_DataRace_ValueType_Static_WriteReadRace();
                    break;
                case nameof(Test_DataRace_ReferenceType_Instance_WriteReadRace):
                    Test_DataRace_ReferenceType_Instance_WriteReadRace();
                    break;
                case nameof(Test_DataRace_ValueType_Instance_WriteReadRace):
                    Test_DataRace_ValueType_Instance_WriteReadRace();
                    break;
                case nameof(Test_DataRace_ReferenceType_Instance_WriteWriteRace):
                    Test_DataRace_ReferenceType_Instance_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_ValueType_Instance_WriteWriteRace):
                    Test_DataRace_ValueType_Instance_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_StaticReadonlyReceiver_Instance_WriteWriteRace):
                    Test_DataRace_StaticReadonlyReceiver_Instance_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_VolatileStaticReceiver_Instance_WriteWriteRace):
                    Test_DataRace_VolatileStaticReceiver_Instance_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_VolatileReceiver_Instance_WriteWriteRace):
                    Test_DataRace_VolatileReceiver_Instance_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_InitOnlyValueType_Instance_WriteWriteRace):
                    Test_DataRace_InitOnlyValueType_Instance_WriteWriteRace();
                    break;
                case nameof(Test_NoDataRace_Finalizer_ClearsHandleWrittenInConstructor):
                    Test_NoDataRace_Finalizer_ClearsHandleWrittenInConstructor();
                    break;
                case nameof(Test_DataRace_FinalizableObject_ConcurrentWrites):
                    Test_DataRace_FinalizableObject_ConcurrentWrites();
                    break;
                case nameof(Test_DataRace_ReferenceType_Instance_SingleWriterWriteReadRace):
                    Test_DataRace_ReferenceType_Instance_SingleWriterWriteReadRace();
                    break;
                case nameof(Test_DataRace_ValueType_Instance_SingleWriterWriteReadRace):
                    Test_DataRace_ValueType_Instance_SingleWriterWriteReadRace();
                    break;
                case nameof(Test_DataRace_AutoProperty_Instance_PostPublicationWriteReadRace):
                    Test_DataRace_AutoProperty_Instance_PostPublicationWriteReadRace();
                    break;
                case nameof(Test_DataRace_Static_WrittenInInstanceCtor_WriteReadRace):
                    Test_DataRace_Static_WrittenInInstanceCtor_WriteReadRace();
                    break;
                case nameof(Test_DataRace_Static_AutoProperty_WriteReadRace):
                    Test_DataRace_Static_AutoProperty_WriteReadRace();
                    break;
                case nameof(Test_NoDataRace_ConstructorWrite_PublishThenRead):
                    Test_NoDataRace_ConstructorWrite_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_ConstructorAutoPropertyWrite_PublishThenRead):
                    Test_NoDataRace_ConstructorAutoPropertyWrite_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_ThreadLocalObjects_UnderCompactingGc):
                    Test_NoDataRace_ThreadLocalObjects_UnderCompactingGc();
                    break;
                case nameof(Test_NoDataRace_StaticCctorHelperWrite_ConcurrentFirstAccess):
                    Test_NoDataRace_StaticCctorHelperWrite_ConcurrentFirstAccess();
                    break;
                case nameof(Test_NoDataRace_StaticReadonlyHierarchy_ConcurrentFirstAccess):
                    Test_NoDataRace_StaticReadonlyHierarchy_ConcurrentFirstAccess();
                    break;
                case nameof(Test_NoDataRace_StaticMutableHierarchy_ConcurrentFirstAccess):
                    Test_NoDataRace_StaticMutableHierarchy_ConcurrentFirstAccess();
                    break;
                case nameof(Test_DataRace_StaticHierarchy_PostInitializationWriteReadRace):
                    Test_DataRace_StaticHierarchy_PostInitializationWriteReadRace();
                    break;
                case nameof(Test_DataRace_StaticFirstTouchWrite_WriteReadRace):
                    Test_DataRace_StaticFirstTouchWrite_WriteReadRace();
                    break;
                case nameof(Test_TypeInitializer_Completes):
                    Test_TypeInitializer_Completes();
                    break;
                case nameof(Test_TypeInitializer_Throws):
                    Test_TypeInitializer_Throws();
                    break;
                case nameof(Test_TypeInitializer_CatchesRethrownException):
                    Test_TypeInitializer_CatchesRethrownException();
                    break;
                case nameof(Test_TypeInitializer_CatchesExceptionEscapingFinally):
                    Test_TypeInitializer_CatchesExceptionEscapingFinally();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryPublishThenRead):
                    Test_NoDataRace_ConcurrentDictionaryPublishThenRead();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryGetOrAddFactoryThenRead):
                    Test_NoDataRace_ConcurrentDictionaryGetOrAddFactoryThenRead();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryContendedGetOrAdd):
                    Test_NoDataRace_ConcurrentDictionaryContendedGetOrAdd();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactory):
                    Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactory();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactoryWithArgument):
                    Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactoryWithArgument();
                    break;
                case nameof(Test_DataRace_ConcurrentDictionaryGetOrAddPostPublicationWrite):
                    Test_DataRace_ConcurrentDictionaryGetOrAddPostPublicationWrite();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryAddOrUpdateKeepsReplacedValue):
                    Test_NoDataRace_ConcurrentDictionaryAddOrUpdateKeepsReplacedValue();
                    break;
                case nameof(Test_DataRace_ConcurrentDictionaryAddOrUpdateReplacedValueWrite):
                    Test_DataRace_ConcurrentDictionaryAddOrUpdateReplacedValueWrite();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryMissingKeyThrows):
                    Test_NoDataRace_ConcurrentDictionaryMissingKeyThrows();
                    break;
                case nameof(Test_DataRace_ConcurrentDictionaryPostPublicationWrite):
                    Test_DataRace_ConcurrentDictionaryPostPublicationWrite();
                    break;
                case nameof(Test_NoDataRace_LazyPublishThenRead):
                    Test_NoDataRace_LazyPublishThenRead();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionaryLockFreeReaderObservesPublication):
                    Test_NoDataRace_ConcurrentDictionaryLockFreeReaderObservesPublication();
                    break;
                case nameof(Test_NoDataRace_LazyLockFreeReaderObservesPublication):
                    Test_NoDataRace_LazyLockFreeReaderObservesPublication();
                    break;
                case nameof(Test_DataRace_WriteValueFromGenericMethodCall):
                    Test_DataRace_WriteValueFromGenericMethodCall();
                    break;
                case nameof(Test_DataRace_ReadValueThroughGenericField):
                    Test_DataRace_ReadValueThroughGenericField();
                    break;
                case nameof(Test_DataRace_ReadValueThroughGenericReturn):
                    Test_DataRace_ReadValueThroughGenericReturn();
                    break;
                case nameof(Test_NoDataRace_LazyValueTypePublishThenRead):
                    Test_NoDataRace_LazyValueTypePublishThenRead();
                    break;
                case nameof(Test_NoDataRace_LazyFactoryThrows):
                    Test_NoDataRace_LazyFactoryThrows();
                    break;
                case nameof(Test_DataRace_LazyPostPublicationWrite):
                    Test_DataRace_LazyPostPublicationWrite();
                    break;
                case nameof(Test_DataRace_StaticHelperWrite_NotFromCctor_WriteReadRace):
                    Test_DataRace_StaticHelperWrite_NotFromCctor_WriteReadRace();
                    break;
                case nameof(Test_NoDataRace_CtorSetterWrite_PublishThenRead):
                    Test_NoDataRace_CtorSetterWrite_PublishThenRead();
                    break;
                case nameof(Test_DataRace_ObjectInitializerThenPostPublicationWrite):
                    Test_DataRace_ObjectInitializerThenPostPublicationWrite();
                    break;
                case nameof(Test_NoDataRace_ReferenceType_Static_CorrectLocks):
                    Test_NoDataRace_ReferenceType_Static_CorrectLocks();
                    break;
                case nameof(Test_NoDataRace_ReferenceType_Static_ReadReadNoRace):
                    Test_NoDataRace_ReferenceType_Static_ReadReadNoRace();
                    break;
                case nameof(Test_NoDataRace_ValueType_Static_ReadReadNoRace):
                    Test_NoDataRace_ValueType_Static_ReadReadNoRace();
                    break;
                case nameof(Test_NoDataRace_ReferenceType_Instance_ReadReadNoRace):
                    Test_NoDataRace_ReferenceType_Instance_ReadReadNoRace();
                    break;
                case nameof(Test_NoDataRace_ValueType_Instance_ReadReadNoRace):
                    Test_NoDataRace_ValueType_Instance_ReadReadNoRace();
                    break;
                case nameof(Test_NoDataRace_ThreadStatic_ReferenceType):
                    Test_NoDataRace_ThreadStatic_ReferenceType();
                    break;
                case nameof(Test_NoDataRace_ThreadStatic_ValueType):
                    Test_NoDataRace_ThreadStatic_ValueType();
                    break;
                case nameof(Test_NoDataRace_ThreadStatic_ReadWrite):
                    Test_NoDataRace_ThreadStatic_ReadWrite();
                    break;
                case nameof(Test_NoDataRace_VolatileExplicitAccess_Static_ReadWriteNoRace):
                    Test_NoDataRace_VolatileExplicitAccess_Static_ReadWriteNoRace();
                    break;
                case nameof(Test_NoDataRace_VolatileExplicitAccess_Instance_ReadWriteNoRace):
                    Test_NoDataRace_VolatileExplicitAccess_Instance_ReadWriteNoRace();
                    break;
                case nameof(Test_NoDataRace_VolatileField_Static_ReadWriteNoRace):
                    Test_NoDataRace_VolatileField_Static_ReadWriteNoRace();
                    break;
                case nameof(Test_NoDataRace_VolatileField_Instance_ReadWriteNoRace):
                    Test_NoDataRace_VolatileField_Instance_ReadWriteNoRace();
                    break;
                case nameof(Test_NoDataRace_VolatilePingPong_OrdersPlainFieldAccesses):
                    Test_NoDataRace_VolatilePingPong_OrdersPlainFieldAccesses();
                    break;
                case nameof(Test_NoDataRace_InterlockedFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedFlag_PublishThenRead();
                    break;
                case nameof(Test_DataRace_InterlockedFlag_WriteAfterPublish):
                    Test_DataRace_InterlockedFlag_WriteAfterPublish();
                    break;
                case nameof(Test_NoDataRace_InterlockedCounter_ConcurrentIncrement):
                    Test_NoDataRace_InterlockedCounter_ConcurrentIncrement();
                    break;
                case nameof(Test_NoDataRace_InterlockedFlag_Instance_PublishThenRead):
                    Test_NoDataRace_InterlockedFlag_Instance_PublishThenRead();
                    break;
                case nameof(Test_DataRace_InterlockedFlag_Instance_WriteAfterPublish):
                    Test_DataRace_InterlockedFlag_Instance_WriteAfterPublish();
                    break;
                case nameof(Test_NoDataRace_InterlockedCounter_Instance_ConcurrentIncrement):
                    Test_NoDataRace_InterlockedCounter_Instance_ConcurrentIncrement();
                    break;
                case nameof(Test_NoDataRace_InterlockedReferenceFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedReferenceFlag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedFlag_PublishInValueArgument):
                    Test_NoDataRace_InterlockedFlag_PublishInValueArgument();
                    break;
                case nameof(Test_NoDataRace_InterlockedAcquire_ObservesPublishDuringArgumentEvaluation):
                    Test_NoDataRace_InterlockedAcquire_ObservesPublishDuringArgumentEvaluation();
                    break;
                case nameof(Test_NoDataRace_VolatileWrite_PublishInValueArgument):
                    Test_NoDataRace_VolatileWrite_PublishInValueArgument();
                    break;
                case nameof(Test_NoDataRace_InterlockedReference_PublishConstructedObject):
                    Test_NoDataRace_InterlockedReference_PublishConstructedObject();
                    break;
                case nameof(Test_DataRace_InterlockedFailedCompareExchange_DoesNotPublish):
                    Test_DataRace_InterlockedFailedCompareExchange_DoesNotPublish();
                    break;
                case nameof(Test_DataRace_InterlockedCounter_MixedWithPlainIncrement):
                    Test_DataRace_InterlockedCounter_MixedWithPlainIncrement();
                    break;
                case nameof(Test_DataRace_InterlockedCounter_AtomicIncrementBeforePlainIncrement):
                    Test_DataRace_InterlockedCounter_AtomicIncrementBeforePlainIncrement();
                    break;
                case nameof(Test_DataRace_VolatileFlag_PlainWriteBeforeVolatileRead):
                    Test_DataRace_VolatileFlag_PlainWriteBeforeVolatileRead();
                    break;
                case nameof(Test_InterlockedCounter_PlainReadAfterAtomicIncrement):
                    Test_InterlockedCounter_PlainReadAfterAtomicIncrement();
                    break;
                case nameof(Test_NoDataRace_InterlockedCounter_PlainAccessAfterJoin):
                    Test_NoDataRace_InterlockedCounter_PlainAccessAfterJoin();
                    break;
                case nameof(Test_NoDataRace_InterlockedArrayElementFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedArrayElementFlag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedFlagThroughRefParameter_PublishThenRead):
                    Test_NoDataRace_InterlockedFlagThroughRefParameter_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedStructFieldFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedStructFieldFlag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedStaticStructFieldFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedStaticStructFieldFlag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedGenericStaticFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedGenericStaticFlag_PublishThenRead();
                    break;
                case nameof(Test_DataRace_InterlockedGenericStaticFlag_OtherInstantiationDoesNotPublish):
                    Test_DataRace_InterlockedGenericStaticFlag_OtherInstantiationDoesNotPublish();
                    break;
                case nameof(Test_NoDataRace_InterlockedGenericFlagPublishedInsideGenericType_PublishThenRead):
                    Test_NoDataRace_InterlockedGenericFlagPublishedInsideGenericType_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedByteFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedByteFlag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_InterlockedEnumFlag_PublishThenRead):
                    Test_NoDataRace_InterlockedEnumFlag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_ThreadVolatileFlag_PublishThenRead):
                    Test_NoDataRace_ThreadVolatileFlag_PublishThenRead();
                    break;
                case nameof(Test_DataRace_ThreadVolatileFlag_PlainWriteBeforeVolatileRead):
                    Test_DataRace_ThreadVolatileFlag_PlainWriteBeforeVolatileRead();
                    break;
                case nameof(Test_NoDataRace_LazyInitializer_PublishThenRead):
                    Test_NoDataRace_LazyInitializer_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_Task_WriteInsideTask_ReadAfterTaskJoin):
                    Test_NoDataRace_Task_WriteInsideTask_ReadAfterTaskJoin();
                    break;
                case nameof(Test_NoDataRace_Task_SequentialTasks_WriteRead):
                    Test_NoDataRace_Task_SequentialTasks_WriteRead();
                    break;
                case nameof(Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterWait):
                    Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterWait();
                    break;
                case nameof(Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterGetResult):
                    Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterGetResult();
                    break;
                case nameof(Test_NoDataRace_Thread_WriteInsideThread_ReadAfterJoinWithTimeout):
                    Test_NoDataRace_Thread_WriteInsideThread_ReadAfterJoinWithTimeout();
                    break;
                case nameof(Test_DataRace_Task_WriteInsideTask_ReadAfterTimedOutWait):
                    Test_DataRace_Task_WriteInsideTask_ReadAfterTimedOutWait();
                    break;
                case nameof(Test_DataRace_Thread_WriteInsideThread_ReadAfterTimedOutJoin):
                    Test_DataRace_Thread_WriteInsideThread_ReadAfterTimedOutJoin();
                    break;
                case nameof(Test_DataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_WriteAfterWait):
                    Test_DataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_WriteAfterWait();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_ReadsAfterRelease):
                    Test_NoDataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_ReadsAfterRelease();
                    break;
                case nameof(Test_NoDataRace_TaskCompletionSource_WriteThenSetResult_ReadAfterAwait):
                    Test_NoDataRace_TaskCompletionSource_WriteThenSetResult_ReadAfterAwait();
                    break;
                case nameof(Test_DataRace_TaskCompletionSource_PostCompletionWrite):
                    Test_DataRace_TaskCompletionSource_PostCompletionWrite();
                    break;
                case nameof(Test_AsyncMethodBuilder_SuspendResume1):
                    Test_AsyncMethodBuilder_SuspendResume1();
                    break;
                case nameof(Test_NoDataRace_TaskContinuation_WriteBeforeContinueWith_ReadInContinuation):
                    Test_NoDataRace_TaskContinuation_WriteBeforeContinueWith_ReadInContinuation();
                    break;
                case nameof(Test_DataRace_TaskContinuation_WriteAfterContinueWith_ReadInContinuation):
                    Test_DataRace_TaskContinuation_WriteAfterContinueWith_ReadInContinuation();
                    break;
                case nameof(Test_NoDataRace_AsyncContinuation_WriteBeforeAwait_ReadAfterResume):
                    Test_NoDataRace_AsyncContinuation_WriteBeforeAwait_ReadAfterResume();
                    break;
                case nameof(Test_NoDataRace_AsyncContinuation_Instance_InitializeThenResume):
                    Test_NoDataRace_AsyncContinuation_Instance_InitializeThenResume();
                    break;
                case nameof(Test_NoDataRace_AsyncContinuation_WriteAfterResume_ReadAfterJoin):
                    Test_NoDataRace_AsyncContinuation_WriteAfterResume_ReadAfterJoin();
                    break;
                case nameof(Test_DataRace_AsyncContinuation_ConcurrentResumes_WriteWriteRace):
                    Test_DataRace_AsyncContinuation_ConcurrentResumes_WriteWriteRace();
                    break;
#if NET11_0_OR_GREATER
                case nameof(Test_RuntimeAsync_SuspendResume):
                    Test_RuntimeAsync_SuspendResume();
                    break;
                case nameof(Test_RuntimeAsync_SuspendResume_WithAsyncDebugger):
                    Test_RuntimeAsync_SuspendResume_WithAsyncDebugger();
                    break;
                case nameof(Test_RuntimeAsync_CallerContinuesOnCapturedContext):
                    Test_RuntimeAsync_CallerContinuesOnCapturedContext();
                    break;
                case nameof(Test_RuntimeAsync_HookedTaskReturningMethods):
                    Test_RuntimeAsync_HookedTaskReturningMethods();
                    break;
                case nameof(Test_NoDataRace_RuntimeAsync_WriteBeforeAwait_ReadAfterResume):
                    Test_NoDataRace_RuntimeAsync_WriteBeforeAwait_ReadAfterResume();
                    break;
                case nameof(Test_NoDataRace_RuntimeAsync_WriteAfterFirstResume_ReadAfterSecondResume):
                    Test_NoDataRace_RuntimeAsync_WriteAfterFirstResume_ReadAfterSecondResume();
                    break;
                case nameof(Test_NoDataRace_RuntimeAsync_WriteAfterResume_ReadAfterJoin):
                    Test_NoDataRace_RuntimeAsync_WriteAfterResume_ReadAfterJoin();
                    break;
                case nameof(Test_DataRace_RuntimeAsync_ConcurrentResumes_WriteWriteRace):
                    Test_DataRace_RuntimeAsync_ConcurrentResumes_WriteWriteRace();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_ProtectedWriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_HighContention_WriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAwaiters_HighContention_WriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAndSynchronousWaiters_HighContention_WriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_RuntimeAsyncAndSynchronousWaiters_HighContention_WriteRead();
                    break;
                case nameof(Test_Field_RuntimeAsync_Static_WriteRead):
                    Test_Field_RuntimeAsync_Static_WriteRead();
                    break;
                case nameof(Test_Field_TaskReturningAwaitedByRuntimeAsync_Static_Write):
                    Test_Field_TaskReturningAwaitedByRuntimeAsync_Static_Write();
                    break;
#endif
                case nameof(Test_NoDataRace_GenericType_Static_DifferentInstantiations_WriteWrite_NoRace):
                    Test_NoDataRace_GenericType_Static_DifferentInstantiations_WriteWrite_NoRace();
                    break;
                case nameof(Test_NoDataRace_GenericType_StaticInitializer_DifferentInstantiations_WriteWrite_NoRace):
                    Test_NoDataRace_GenericType_StaticInitializer_DifferentInstantiations_WriteWrite_NoRace();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlim_ProtectedWriteRead):
                    Test_NoDataRace_SemaphoreSlim_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_ProtectedWriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_HighContention_WriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_HighContention_WriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_WithCancellationToken_ProtectedWriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_WithCancellationToken_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_WithTimeout_ProtectedWriteRead):
                    Test_NoDataRace_SemaphoreSlimAsync_WithTimeout_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_CanceledWait_NoSharedAccess):
                    Test_NoDataRace_SemaphoreSlimAsync_CanceledWait_NoSharedAccess();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlimAsync_TimeoutExpires_NoSharedAccess):
                    Test_NoDataRace_SemaphoreSlimAsync_TimeoutExpires_NoSharedAccess();
                    break;
                case nameof(Test_DataRace_SemaphoreSlim_MaximalInitialCount_WriteReadRace):
                    Test_DataRace_SemaphoreSlim_MaximalInitialCount_WriteReadRace();
                    break;
                case nameof(Test_NoDataRace_Monitor_HighContention_WriteRead):
                    Test_NoDataRace_Monitor_HighContention_WriteRead();
                    break;
                case nameof(Test_NoDataRace_Semaphore_HighContention_WriteRead):
                    Test_NoDataRace_Semaphore_HighContention_WriteRead();
                    break;
                case nameof(Test_NoDataRace_Semaphore_BatchRelease_WriteRead):
                    Test_NoDataRace_Semaphore_BatchRelease_WriteRead();
                    break;
                case nameof(Test_NoDataRace_Mutex_ProtectedWriteRead):
                    Test_NoDataRace_Mutex_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_Mutex_HighContention_WriteRead):
                    Test_NoDataRace_Mutex_HighContention_WriteRead();
                    break;
                case nameof(Test_NoDataRace_KernelSemaphore_ProtectedWriteRead):
                    Test_NoDataRace_KernelSemaphore_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_AutoResetEvent_WriteThenSet_WaitThenRead):
                    Test_NoDataRace_AutoResetEvent_WriteThenSet_WaitThenRead();
                    break;
                case nameof(Test_NoDataRace_ManualResetEvent_PublishThenRead):
                    Test_NoDataRace_ManualResetEvent_PublishThenRead();
                    break;
                case nameof(Test_DataRace_ManualResetEvent_SetBeforeWrite_WriteReadRace):
                    Test_DataRace_ManualResetEvent_SetBeforeWrite_WriteReadRace();
                    break;
                case nameof(Test_NoDataRace_SignalAndWait_PingPong):
                    Test_NoDataRace_SignalAndWait_PingPong();
                    break;
                case nameof(Test_NoDataRace_AbandonedMutex_WaiterStillOrdered):
                    Test_NoDataRace_AbandonedMutex_WaiterStillOrdered();
                    break;
                case nameof(Test_NoDataRace_WaitAll_TwoEvents_JoinsBothPublishers):
                    Test_NoDataRace_WaitAll_TwoEvents_JoinsBothPublishers();
                    break;
                case nameof(Test_NoDataRace_WaitAny_WinnerOrdersAccess):
                    Test_NoDataRace_WaitAny_WinnerOrdersAccess();
                    break;
                case nameof(Test_DataRace_WaitAny_LoserNotOrdered):
                    Test_DataRace_WaitAny_LoserNotOrdered();
                    break;
                case nameof(Test_NoDataRace_WaitAny_AbandonedMutex_WaiterStillOrdered):
                    Test_NoDataRace_WaitAny_AbandonedMutex_WaiterStillOrdered();
                    break;
                case nameof(Test_NoDataRace_NestedLambda_CachedDelegate):
                    Test_NoDataRace_NestedLambda_CachedDelegate();
                    break;
                case nameof(Test_DataRace_CapturedDelegate_WriteWriteRace):
                    Test_DataRace_CapturedDelegate_WriteWriteRace();
                    break;
            }

            // Disposables
            switch (args[0])
            {
                case nameof(Test_NonDisposedAnalysis_CustomDisposable_Disposed):
                    Test_NonDisposedAnalysis_CustomDisposable_Disposed();
                    break;
                case nameof(Test_NonDisposedAnalysis_CustomDisposable_NonDisposed):
                    Test_NonDisposedAnalysis_CustomDisposable_NonDisposed();
                    break;
            }

            // Multi-process scenarios
            switch (args[0])
            {
                case nameof(Test_MultiProcess_ChildExitsBeforeParent):
                    Test_MultiProcess_ChildExitsBeforeParent();
                    break;
                case nameof(Test_MultiProcess_Child_LockAndExit):
                    Test_MultiProcess_Child_LockAndExit();
                    break;
            }

            // Analysis lifecycle
            switch (args[0])
            {
                case nameof(Test_Lifecycle_RunsUntilKilled):
                    Test_Lifecycle_RunsUntilKilled();
                    break;
                case nameof(Test_Lifecycle_CreatesCompletionFile):
                    Test_Lifecycle_CreatesCompletionFile();
                    break;
                case nameof(Test_Lifecycle_KillsItself):
                    Test_Lifecycle_KillsItself();
                    break;
                case nameof(Test_Lifecycle_ThrowsUnhandledException):
                    Test_Lifecycle_ThrowsUnhandledException();
                    break;
                case nameof(Test_Lifecycle_StopsOnInterrupt):
                    Test_Lifecycle_StopsOnInterrupt();
                    break;
            }

            // Garbage collection events
            switch (args[0])
            {
                case nameof(Test_SingleGarbageCollection_ObjectTracking_Simple):
                    Test_SingleGarbageCollection_ObjectTracking_Simple();
                    break;
                case nameof(Test_MultipleGarbageCollection_ObjectTracking_Simple):
                    Test_MultipleGarbageCollection_ObjectTracking_Simple();
                    break;
                case nameof(Test_SingleGarbageCollection_ObjectTracking_MovedLockedObject):
                    Test_SingleGarbageCollection_ObjectTracking_MovedLockedObject();
                    break;
                case nameof(Test_GarbageCollection_ReleasesStateOfDeadObjects):
                    Test_GarbageCollection_ReleasesStateOfDeadObjects();
                    break;
            }

            // Synchronization primitives modeled through descriptors only
            switch (args[0])
            {
                case nameof(Test_NoDataRace_ReaderWriterLockSlim_WriteThenRead):
                    Test_NoDataRace_ReaderWriterLockSlim_WriteThenRead();
                    break;
                case nameof(Test_NoDataRace_ReaderWriterLockSlim_UpgradedWriteThenRead):
                    Test_NoDataRace_ReaderWriterLockSlim_UpgradedWriteThenRead();
                    break;
                case nameof(Test_DataRace_ReaderWriterLockSlim_WritesUnderReadLock):
                    Test_DataRace_ReaderWriterLockSlim_WritesUnderReadLock();
                    break;
                case nameof(Test_NoDataRace_ManualResetEventSlim_SetThenWait):
                    Test_NoDataRace_ManualResetEventSlim_SetThenWait();
                    break;
                case nameof(Test_DataRace_ManualResetEventSlim_WriteAfterSet):
                    Test_DataRace_ManualResetEventSlim_WriteAfterSet();
                    break;
                case nameof(Test_NoDataRace_CountdownEvent_EverySignalBeforeWait):
                    Test_NoDataRace_CountdownEvent_EverySignalBeforeWait();
                    break;
                case nameof(Test_DataRace_CountdownEvent_WriteAfterSignal):
                    Test_DataRace_CountdownEvent_WriteAfterSignal();
                    break;
                case nameof(Test_NoDataRace_Barrier_WriteBeforePhaseReadAfter):
                    Test_NoDataRace_Barrier_WriteBeforePhaseReadAfter();
                    break;
                case nameof(Test_DataRace_Barrier_WriteAfterPhase):
                    Test_DataRace_Barrier_WriteAfterPhase();
                    break;
                case nameof(Test_NoDataRace_ConcurrentQueue_PublishThenRead):
                    Test_NoDataRace_ConcurrentQueue_PublishThenRead();
                    break;
                case nameof(Test_DataRace_ConcurrentQueue_PostPublicationWrite):
                    Test_DataRace_ConcurrentQueue_PostPublicationWrite();
                    break;
                case nameof(Test_NoDataRace_ConcurrentStack_PublishThenRead):
                    Test_NoDataRace_ConcurrentStack_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_ConcurrentBag_PublishThenRead):
                    Test_NoDataRace_ConcurrentBag_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_Channel_PublishThenRead):
                    Test_NoDataRace_Channel_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_Channel_SingleReader_PublishThenRead):
                    Test_NoDataRace_Channel_SingleReader_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_Channel_Bounded_PublishThenRead):
                    Test_NoDataRace_Channel_Bounded_PublishThenRead();
                    break;
                case nameof(Test_NoDataRace_Channel_WriteThenCompletePendingRead):
                    Test_NoDataRace_Channel_WriteThenCompletePendingRead();
                    break;
                case nameof(Test_NoDataRace_Channel_SingleReader_WriteThenCompletePendingRead):
                    Test_NoDataRace_Channel_SingleReader_WriteThenCompletePendingRead();
                    break;
                case nameof(Test_NoDataRace_Channel_Bounded_WriteThenCompletePendingRead):
                    Test_NoDataRace_Channel_Bounded_WriteThenCompletePendingRead();
                    break;
                case nameof(Test_NoDataRace_Channel_WriteThenCompletePendingWrite):
                    Test_NoDataRace_Channel_WriteThenCompletePendingWrite();
                    break;
                case nameof(Test_NoDataRace_Channel_WriteThenCloseWithPendingRead):
                    Test_NoDataRace_Channel_WriteThenCloseWithPendingRead();
                    break;
                case nameof(Test_DataRace_Channel_WriteAfterCompletingPendingRead):
                    Test_DataRace_Channel_WriteAfterCompletingPendingRead();
                    break;
                case nameof(Test_NoDataRace_ThreadPoolQueueUserWorkItem_PublishThenRead):
                    Test_NoDataRace_ThreadPoolQueueUserWorkItem_PublishThenRead();
                    break;
                case nameof(Test_DataRace_ThreadPoolQueueUserWorkItem_WriteAfterQueue):
                    Test_DataRace_ThreadPoolQueueUserWorkItem_WriteAfterQueue();
                    break;
                case nameof(Test_NoDataRace_Semaphore_FullReleaseDoesNotShiftPermits):
                    Test_NoDataRace_Semaphore_FullReleaseDoesNotShiftPermits();
                    break;
            }

            // Thread identity across reused runtime ThreadIDs
            switch (args[0])
            {
                case nameof(Test_DataRace_ThreadIdentity_GarbageCollectionBetweenRacingWrites):
                    Test_DataRace_ThreadIdentity_GarbageCollectionBetweenRacingWrites();
                    break;
                case nameof(Test_DataRace_ThreadIdentity_GarbageCollectionBetweenRacingWrites_NoThreadExits):
                    Test_DataRace_ThreadIdentity_GarbageCollectionBetweenRacingWrites_NoThreadExits();
                    break;
                case nameof(Test_DataRace_ThreadIdentity_ExitedThreadNotJoined):
                    Test_DataRace_ThreadIdentity_ExitedThreadNotJoined();
                    break;
                case nameof(Test_ThreadIdentity_SequentialThreadsWithGarbageCollections):
                    Test_ThreadIdentity_SequentialThreadsWithGarbageCollections();
                    break;
            }

            // Known gaps
            switch (args[0])
            {
                case nameof(Test_DataRace_ArrayElement_WriteWriteRace):
                    Test_DataRace_ArrayElement_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_EmbeddedStructField_WriteWriteRace):
                    Test_DataRace_EmbeddedStructField_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_RefParameter_WriteWriteRace):
                    Test_DataRace_RefParameter_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_ConstructorEscape_WriteAfterFirstFieldAndThreadStart):
                    Test_DataRace_ConstructorEscape_WriteAfterFirstFieldAndThreadStart();
                    break;
                case nameof(Test_DataRace_ConstructorEscape_WriteAfterThreadStart):
                    Test_DataRace_ConstructorEscape_WriteAfterThreadStart();
                    break;
                case nameof(Test_DataRace_Task_UnjoinedTasksOnOnePoolThread):
                    Test_DataRace_Task_UnjoinedTasksOnOnePoolThread();
                    break;
                case nameof(Test_NoDataRace_Task_WaitAll_ReadAfterWaitAll):
                    Test_NoDataRace_Task_WaitAll_ReadAfterWaitAll();
                    break;
                case nameof(Test_NoDataRace_Task_WaitAll_TasksAlreadyCompleted):
                    Test_NoDataRace_Task_WaitAll_TasksAlreadyCompleted();
                    break;
                case nameof(Test_NoDataRace_Task_WhenAll_TasksAlreadyCompleted):
                    Test_NoDataRace_Task_WhenAll_TasksAlreadyCompleted();
                    break;
                case nameof(Test_NoDataRace_Task_WhenAll_ReadInContinuation):
                    Test_NoDataRace_Task_WhenAll_ReadInContinuation();
                    break;
                case nameof(Test_NoDataRace_TaskFactory_ContinueWhenAll_ReadInContinuation):
                    Test_NoDataRace_TaskFactory_ContinueWhenAll_ReadInContinuation();
                    break;
                case nameof(Test_NoDataRace_Task_WhenAllOfResults_ReadAfterWait):
                    Test_NoDataRace_Task_WhenAllOfResults_ReadAfterWait();
                    break;
                case nameof(Test_DataRace_Task_WaitAll_UnawaitedTaskStaysUnordered):
                    Test_DataRace_Task_WaitAll_UnawaitedTaskStaysUnordered();
                    break;
                case nameof(Test_NoDataRace_Task_ReadAfterIsCompleted):
                    Test_NoDataRace_Task_ReadAfterIsCompleted();
                    break;
                case nameof(Test_NoDataRace_ThreadPool_PreferLocal):
                    Test_NoDataRace_ThreadPool_PreferLocal();
                    break;
                case nameof(Test_DataRace_ThreadPool_WriteAfterStartingLocalWork):
                    Test_DataRace_ThreadPool_WriteAfterStartingLocalWork();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_WriteBeforeRegister):
                    Test_NoDataRace_CancellationToken_WriteBeforeRegister();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_CallbacksWithDistinctStates):
                    Test_NoDataRace_CancellationToken_CallbacksWithDistinctStates();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_CallbacksWithSharedState):
                    Test_NoDataRace_CancellationToken_CallbacksWithSharedState();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_CallbacksWithoutState):
                    Test_NoDataRace_CancellationToken_CallbacksWithoutState();
                    break;
                case nameof(Test_DataRace_CancellationToken_OtherCallbackWithSameState):
                    Test_DataRace_CancellationToken_OtherCallbackWithSameState();
                    break;
                case nameof(Test_DataRace_CancellationToken_RegisteringThreadsStayUnordered):
                    Test_DataRace_CancellationToken_RegisteringThreadsStayUnordered();
                    break;
                case nameof(Test_DataRace_CancellationToken_FirstRegisteringThreadsStayUnordered):
                    Test_DataRace_CancellationToken_FirstRegisteringThreadsStayUnordered();
                    break;
                case nameof(Test_DataRace_CancellationToken_FirstLinkingThreadsStayUnordered):
                    Test_DataRace_CancellationToken_FirstLinkingThreadsStayUnordered();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_WriteBeforeFirstRegister):
                    Test_NoDataRace_CancellationToken_WriteBeforeFirstRegister();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_DisposeWaitsForCallback):
                    Test_NoDataRace_CancellationToken_DisposeWaitsForCallback();
                    break;
                case nameof(Test_NoDataRace_Lazy_ValueConstructor_PublishThenRead):
                    Test_NoDataRace_Lazy_ValueConstructor_PublishThenRead();
                    break;
                case nameof(Test_DataRace_ConcurrentStack_ConstructorWritesAfterPushingItself):
                    Test_DataRace_ConcurrentStack_ConstructorWritesAfterPushingItself();
                    break;
                case nameof(Test_DataRace_ConcurrentBag_ConstructorWritesAfterAddingItself):
                    Test_DataRace_ConcurrentBag_ConstructorWritesAfterAddingItself();
                    break;
                case nameof(Test_NoDataRace_GeneratedRegex_SharedBetweenThreads):
                    Test_NoDataRace_GeneratedRegex_SharedBetweenThreads();
                    break;
                case nameof(Test_DataRace_Regex_MatchingThreadsStayUnordered):
                    Test_DataRace_Regex_MatchingThreadsStayUnordered();
                    break;
                case nameof(Test_DataRace_ArrayPool_RentingThreadsStayUnordered):
                    Test_DataRace_ArrayPool_RentingThreadsStayUnordered();
                    break;
                case nameof(Test_DataRace_ArrayPool_CompetingThreadsStayUnordered):
                    Test_DataRace_ArrayPool_CompetingThreadsStayUnordered();
                    break;
                case nameof(Test_NoDataRace_Lazy_ReadWhileOtherThreadCreatesValue):
                    Test_NoDataRace_Lazy_ReadWhileOtherThreadCreatesValue();
                    break;
                case nameof(Test_NoDataRace_BlockingCollection_ReadAfterCompleteAdding):
                    Test_NoDataRace_BlockingCollection_ReadAfterCompleteAdding();
                    break;
                case nameof(Test_NoDataRace_ConcurrentDictionary_Enumeration):
                    Test_NoDataRace_ConcurrentDictionary_Enumeration();
                    break;
                case nameof(Test_NoDataRace_ConcurrentStack_PushRangeThenPopRange):
                    Test_NoDataRace_ConcurrentStack_PushRangeThenPopRange();
                    break;
                case nameof(Test_NoDataRace_ObjectPool_ReturnThenGet):
                    Test_NoDataRace_ObjectPool_ReturnThenGet();
                    break;
                case nameof(Test_NoDataRace_Task_WhenAny_AlreadyCompleted):
                    Test_NoDataRace_Task_WhenAny_AlreadyCompleted();
                    break;
                case nameof(Test_NoDataRace_Plinq_ReadResults):
                    Test_NoDataRace_Plinq_ReadResults();
                    break;
                case nameof(Test_NoDataRace_Plinq_EnumerateResults):
                    Test_NoDataRace_Plinq_EnumerateResults();
                    break;
                case nameof(Test_NoDataRace_ReaderWriterLock_ProtectedWriteWrite):
                    Test_NoDataRace_ReaderWriterLock_ProtectedWriteWrite();
                    break;
                case nameof(Test_NoDataRace_SemaphoreSlim_ReadAfterCurrentCount):
                    Test_NoDataRace_SemaphoreSlim_ReadAfterCurrentCount();
                    break;
                case nameof(Test_DataRace_Task_IdDoesNotOrderThreads):
                    Test_DataRace_Task_IdDoesNotOrderThreads();
                    break;
                case nameof(Test_DataRace_ParallelFor_IterationsWriteSameField):
                    Test_DataRace_ParallelFor_IterationsWriteSameField();
                    break;
                case nameof(Test_NoDataRace_Task_WhenAll_ReadAfterAwait):
                    Test_NoDataRace_Task_WhenAll_ReadAfterAwait();
                    break;
                case nameof(Test_NoDataRace_ParallelFor_ReadAfterLoop):
                    Test_NoDataRace_ParallelFor_ReadAfterLoop();
                    break;
                case nameof(Test_NoDataRace_ParallelFor_BodyThrows):
                    Test_NoDataRace_ParallelFor_BodyThrows();
                    break;
                case nameof(Test_NoDataRace_ParallelForEach_ReadAfterLoop):
                    Test_NoDataRace_ParallelForEach_ReadAfterLoop();
                    break;
                case nameof(Test_NoDataRace_ParallelInvoke_ReadAfterInvoke):
                    Test_NoDataRace_ParallelInvoke_ReadAfterInvoke();
                    break;
                case nameof(Test_NoDataRace_SpinLock_ProtectedWriteRead):
                    Test_NoDataRace_SpinLock_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_ConcurrentQueueOfValueType_PublishThenRead):
                    Test_NoDataRace_ConcurrentQueueOfValueType_PublishThenRead();
                    break;
                case nameof(Test_DataRace_CancellationToken_WriteAfterCancel):
                    Test_DataRace_CancellationToken_WriteAfterCancel();
                    break;
                case nameof(Test_NoDataRace_CancellationToken_CancelThenObserve):
                    Test_NoDataRace_CancellationToken_CancelThenObserve();
                    break;
                case nameof(Test_DataRace_LoopConditionalStore_WriteWriteRace):
                    Test_DataRace_LoopConditionalStore_WriteWriteRace();
                    break;
                case nameof(Test_DataRace_AsCastReceiver_WriteWriteRace):
                    Test_DataRace_AsCastReceiver_WriteWriteRace();
                    break;
                case nameof(Test_NoDataRace_LockOnTypeObject_ProtectedWriteRead):
                    Test_NoDataRace_LockOnTypeObject_ProtectedWriteRead();
                    break;
                case nameof(Test_NoDataRace_LockOnTypeObject_AcrossGarbageCollection):
                    Test_NoDataRace_LockOnTypeObject_AcrossGarbageCollection();
                    break;
                case nameof(Test_NoDataRace_SynchronizedMethod_ProtectedWriteRead):
                    Test_NoDataRace_SynchronizedMethod_ProtectedWriteRead();
                    break;
            }

            // IL verification
            switch (args[0])
            {
                case nameof(Verify_ArrayElementAccess_Instrumentation):
                    Verify_ArrayElementAccess_Instrumentation();
                    break;
                case nameof(Verify_FieldElementAccess_Instrumentation):
                    Verify_FieldElementAccess_Instrumentation();
                    break;
            }
        }
    }
}

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using SharpDetect.E2ETests.Subject.Helpers;
using SharpDetect.E2ETests.Subject.Helpers.Arrays;
using SharpDetect.E2ETests.Subject.Helpers.DataRaces;
using SharpDetect.E2ETests.Subject.Helpers.Fields;
using SharpDetect.E2ETests.Subject.IL;

namespace SharpDetect.E2ETests.Subject
{
    public static partial class Program
    {
        private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);
        private const string DefaultSynchronizationMutexName = "SharpDetect_E2E_Tests";

        private static string GetSynchronizationMutexName()
            => Environment.GetEnvironmentVariable("SHARPDETECT_DEADLOCK_MUTEX") ?? DefaultSynchronizationMutexName;
        
        public static void Test_MonitorMethods_EnterExit1()
        {
            lock (new object()) { }
        }

        public static void Test_MonitorMethods_EnterExit2()
        {
            var obj = new object();
            Monitor.Enter(obj);
            Monitor.Exit(obj);
        }

        public static void Test_MonitorMethods_TryEnterExit1()
        {
            var obj = new object();
            Monitor.TryEnter(obj);
            Monitor.Exit(obj);
        }

        public static void Test_MonitorMethods_TryEnterExit2()
        {
            var obj = new object();
            Monitor.TryEnter(obj, TimeSpan.FromSeconds(1));
            Monitor.Exit(obj);
        }

        public static void Test_MonitorMethods_TryEnterExit3()
        {
            var obj = new object();
            var lockTaken = false;
            Monitor.TryEnter(obj, TimeSpan.FromSeconds(1), ref lockTaken);
            if (lockTaken)
                Monitor.Exit(obj);
        }

        public const int MonitorBalanceLoopIterations = 16;

        public static void Test_MonitorMethods_EnterExitLoop()
        {
            var obj = new object();
            for (var i = 0; i < MonitorBalanceLoopIterations; i++)
                lock (obj) { }
        }

        public static void Test_MonitorMethods_TryEnterExitLoop()
        {
            var obj = new object();
            for (var i = 0; i < MonitorBalanceLoopIterations; i++)
            {
                if (Monitor.TryEnter(obj))
                    Monitor.Exit(obj);
            }
        }

        public static void Test_MonitorMethods_Wait1()
        {
            var obj = new object();
            var terminate = new ManualResetEvent(initialState: false);
            
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                while (!terminate.WaitOne(TimeSpan.FromMilliseconds(1)))
                {
                    lock (obj)
                    {
                        Monitor.Pulse(obj);
                    }
                }
            });
            thread1.Start();
            
            lock (obj)
            {
                Monitor.Wait(obj, 1);
            }
            
            terminate.Set();
            thread1.Join();
        }

        public static void Test_MonitorMethods_Wait2()
        {
            var obj = new object();
            lock (obj)
            {
                Monitor.Wait(obj, 1);
            }
        }

        public static void Test_MonitorMethods_Wait3_Reentrancy()
        {
            var obj = new object();
            Monitor.Enter(obj);
            Monitor.Enter(obj);
            Monitor.Wait(obj, 1);
            Monitor.Exit(obj);
            Monitor.Exit(obj);
        }
        
#if NET10_0_OR_GREATER
        static class MonitorSdk10InternalApiAccessor
        {
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "ExitIfLockTaken")]
            public static extern void ExitIfLockTaken(
                [UnsafeAccessorType("System.Threading.Monitor")]
                object _,
                object obj,
                ref bool lockTaken);
        }
        
        public static void Test_MonitorMethods_ExitIfLockTaken()
        {
            var lockTaken = false;
            var lockObj = new object();
            Monitor.Enter(lockObj, ref lockTaken);
            MonitorSdk10InternalApiAccessor.ExitIfLockTaken(null!, lockObj, ref lockTaken);
        }
#endif

        public static void Test_MonitorMethods_ContendedEnterExit()
        {
            var obj = new object();
            var isHeld = 0;
            var mainThread = Thread.CurrentThread;
            var owner = new Thread(() =>
            {
                lock (obj)
                {
                    Volatile.Write(ref isHeld, 1);
                    SpinUntilBlocked(mainThread);
                }
            });
            owner.Start();
            var spinner = new SpinWait();
            while (Volatile.Read(ref isHeld) == 0)
                spinner.SpinOnce();
            lock (obj) { }
            owner.Join();
        }

#if NET9_0_OR_GREATER
        private sealed class LockingWaitSynchronizationContext : SynchronizationContext
        {
            private readonly object _gate = new();

            public LockingWaitSynchronizationContext()
            {
                SetWaitNotificationRequired();
            }

            public override int Wait(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
            {
                lock (_gate) { }
                return base.Wait(waitHandles, waitAll, millisecondsTimeout);
            }
        }

        public static void Test_LockMethods_LockInSynchronizationContextWaitOfContendedLock()
        {
            var contendedLock = new Lock();
            var isContending = 0;
            var contender = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new LockingWaitSynchronizationContext());
                Volatile.Write(ref isContending, 1);
                using (contendedLock.EnterScope()) { }
            });

            using (contendedLock.EnterScope())
            {
                contender.Start();
                var spinner = new SpinWait();
                while (Volatile.Read(ref isContending) == 0)
                    spinner.SpinOnce();
                SpinUntilBlocked(contender);
            }

            contender.Join();
        }
#endif

        private static readonly object FirstChanceExceptionGate = new();

        public static void Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockRelease()
        {
            LockInFirstChanceExceptionHandlerOf(() => Monitor.Exit(new object()));
        }

        public static void Test_NoDataRace_LockInFirstChanceExceptionHandlerOfFailingLockWait()
        {
            LockInFirstChanceExceptionHandlerOf(() => Monitor.Wait(new object(), 0));
        }

        private static void LockInFirstChanceExceptionHandlerOf(Action failingLockOperation)
        {
            EventHandler<FirstChanceExceptionEventArgs> handler = (_, args) =>
            {
                if (args.Exception is not SynchronizationLockException)
                    return;

                lock (FirstChanceExceptionGate)
                    DataRace.Test_DataRace_ValueType_Static++;
            };

            AppDomain.CurrentDomain.FirstChanceException += handler;
            try
            {
                RunConcurrently(
                    () =>
                    {
                        lock (FirstChanceExceptionGate)
                            DataRace.Test_DataRace_ValueType_Static++;
                    },
                    () =>
                    {
                        try
                        {
                            failingLockOperation();
                        }
                        catch (SynchronizationLockException)
                        {
                            // Expected: the lock is not held
                        }
                    });
            }
            finally
            {
                AppDomain.CurrentDomain.FirstChanceException -= handler;
            }
        }

        [MethodImpl(MethodImplOptions.Synchronized | MethodImplOptions.NoInlining)]
        private static void SynchronizedStaticMethod() { }

        public static void Test_MonitorMethods_SynchronizedMethod()
        {
            SynchronizedStaticMethod();
        }

        public static void Test_MonitorMethods_SynchronizedMethodLoop()
        {
            for (var i = 0; i < MonitorBalanceLoopIterations; i++)
                SynchronizedStaticMethod();
        }

        public static void Test_ShadowCallstack_MonitorPulse()
        {
            var obj1 = new object();
            lock (obj1)
                Monitor.Pulse(obj1);
        }

        public static void Test_ShadowCallstack_MonitorPulseAll()
        {
            var obj1 = new object();
            lock (obj1)
                Monitor.PulseAll(obj1);
        }


        public static void Test_ShadowCallstack_MonitorWait_ReentrancyWithPulse()
        {
            var obj = new object();
            var ready = new ManualResetEvent(false);

            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                ready.WaitOne();
                lock (obj)
                    Monitor.Pulse(obj);
            });

            thread1.Start();
            lock (obj)
            {
                lock (obj)
                {
                    lock (obj)
                    {
                        ready.Set();
                        Monitor.Wait(obj);
                    }
                }
            }
            thread1.Join();
        }

        public static void Test_ShadowCallstack_MonitorTryEnter_LockNotTaken()
        {
            var obj1 = new object();
            var ready = new ManualResetEvent(false);
            var finish = new ManualResetEvent(false);

            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                lock (obj1)
                {
                    ready.Set();
                    finish.WaitOne();
                }
            });

            thread1.Start();
            ready.WaitOne();
            
            var lockTaken = false;
            Monitor.TryEnter(obj1, ref lockTaken);
            finish.Set();
            thread1.Join();
        }

        public static void Test_ShadowCallstack_SyncMethodThrowsInsideTaskBody()
        {
            Task.Run(() =>
            {
                try
                {
                    Monitor.Exit(new object());
                }
                catch (SynchronizationLockException)
                {
                    // Swallow so that Task.InnerInvoke returns normally and triggers TaskComplete.
                }
            }).Wait();
        }

        public static void Test_ShadowCallstack_FaultedTaskJoinThrows()
        {
            var task = Task.Run(() => throw new InvalidOperationException("TEST"));
            try
            {
                task.Wait();
            }
            catch (AggregateException)
            {
                // Swallow so the entrypoint returns normally.
            }
        }

        public static void Test_ShadowCallstack_SemaphoreWaitCanceledWhileBlocked()
        {
            using var semaphore = new SemaphoreSlim(0);
            using var cancellationTokenSource = new CancellationTokenSource();
            var waiter = new Thread(() =>
            {
                try
                {
                    // The wait catches the cancellation inside its own frame and then throws it again
                    semaphore.Wait(cancellationTokenSource.Token);
                }
                catch (OperationCanceledException)
                {
                    // Swallow so the thread finishes normally.
                }
            });

            waiter.Start();
            while ((waiter.ThreadState & ThreadState.WaitSleepJoin) == 0)
                Thread.Sleep(10);

            cancellationTokenSource.Cancel();
            waiter.Join();
        }

        public static void Test_ShadowCallstack_ReflectionInvokedMethodThrowsInsideTaskBody()
        {
            using var semaphore = new Semaphore(1, 1);
            var release = typeof(Semaphore).GetMethod("ReleaseCore", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Task.Run(() =>
            {
                try
                {
                    // The full semaphore throws straight into the reflection invoke, which leaves managed code
                    release.Invoke(semaphore, [1]);
                }
                catch (TargetInvocationException)
                {
                    // Swallow so that Task.InnerInvoke returns normally and triggers TaskComplete.
                }
            }).Wait();
        }

        public static void Test_ShadowCallstack_ValueTypeDictionaryMissingKey()
        {
            var dictionary = new ConcurrentDictionary<string, int>();
            try
            {
                _ = dictionary["missing"];
            }
            catch (KeyNotFoundException)
            {
                // Swallow so the entrypoint returns normally.
            }
        }

#if NET10_0_OR_GREATER
        public static void Test_ShadowCallstack_MonitorExitIfLockTaken()
        {
            var lockObj = new object();
            var lockTaken = false;
            Monitor.Enter(lockObj, ref lockTaken);
            MonitorSdk10InternalApiAccessor.ExitIfLockTaken(null!, lockObj, ref lockTaken);
            MonitorSdk10InternalApiAccessor.ExitIfLockTaken(null!, lockObj, ref lockTaken);
        }
#endif

        public static void Test_ThreadMethods_Join1()
        {
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
            });
            thread1.Start();
            thread1.Join();
        }
        
        public static void Test_ThreadMethods_Join2()
        {
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
            });
            thread1.Start();
            thread1.Join(millisecondsTimeout: 1000);
        }
        
        public static void Test_ThreadMethods_Join3()
        {
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
            });
            thread1.Start();
            thread1.Join(timeout: TimeSpan.FromSeconds(1));
        }

        public static void Test_ThreadMethods_StartCallback1()
        {
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
            });
            thread1.Start();
            thread1.Join();
        }

        public static void Test_ThreadMethods_get_CurrentThread()
        {
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                var currentThread = Thread.CurrentThread;
            });
            thread1.Start();
            thread1.Join();
        }

        public static void Test_TaskMethods_ScheduleAndStart1()
        {
            Task.Run(() => { }).Wait();
        }

        public static void Test_TaskMethods_InnerInvoke1()
        {
            Task.Run(() => { }).Wait();
        }

        public static void Test_TaskMethods_Wait1()
        {
            Task.Run(() => { }).Wait();
        }

        public static void Test_TaskMethods_Wait2()
        {
            Task.CompletedTask.Wait();
        }

        public static void Test_TaskMethods_Wait3()
        {
            Task.Run(() => { }).Wait(millisecondsTimeout: 100);
        }
        
        public static void Test_TaskMethods_Wait4()
        {
            Task.Run(() => { }).Wait(timeout: TimeSpan.FromMilliseconds(100));
        }
        
        public static void Test_TaskMethods_Wait5()
        {
            Task.Run(() => { }).Wait(timeout: TimeSpan.FromMilliseconds(100), CancellationToken.None);
        }

        public static void Test_TaskMethods_Result1()
        {
            _ = Task.Run(() => 42).Result;
        }

        public static void Test_TaskMethods_Await1()
        {
            Task.Run(() => { }).GetAwaiter().GetResult();
        }
        
        public static void Test_TaskMethods_Await2()
        {
            Task.Run(async () => await Task.Run(() => { })).Wait();
        }

        public static void Test_TaskMethods_ContinueWith1()
        {
            Task.Run(() => { }).ContinueWith(_ => { }).Wait();
        }

        public static void Test_TaskMethods_ContinueWith2()
        {
            Task.Run(() => 42).ContinueWith(_ => 0).Wait();
        }

        public static void Test_LockMethods_PolyfillOutsideCoreLib()
        {
            LockPolyfill.EnterExit();
        }

#if NET9_0_OR_GREATER
        public static void Test_LockMethods_EnterExit1()
        {
            var lockObj = new Lock();
            lockObj.Enter();
            lockObj.Exit();
        }

        public static void Test_LockMethods_EnterExit2()
        {
            var lockObj = new Lock();
            using (lockObj.EnterScope())
            {
                
            }
        }

        public static void Test_LockMethods_TryEnterExit1()
        {
            var lockObj = new Lock();
            if (lockObj.TryEnter())
            {
                lockObj.Exit();
            }
        }

        public static void Test_LockMethods_TryEnterExit2()
        {
            var lockObj = new Lock();
            if (lockObj.TryEnter(millisecondsTimeout: 1000))
            {
                lockObj.Exit();
            }
        }

        public static void Test_LockMethods_TryEnterExit3()
        {
            var lockObj = new Lock();
            if (lockObj.TryEnter(timeout: TimeSpan.FromSeconds(1)))
            {
                lockObj.Exit();
            }
        }

        public static void Test_NoDataRace_Lock_TryEnterWithTimeSpan()
        {
            var lockObj = new Lock();
            var increment = () =>
            {
                for (var i = 0; i < 10; i++)
                {
                    if (!lockObj.TryEnter(timeout: WaitTimeout))
                        throw new TimeoutException("Could not acquire the lock.");

                    DataRace.Test_DataRace_ValueType_Static++;
                    lockObj.Exit();
                }
            };
            RunConcurrently(increment, increment);
        }
#endif

        public static void Test_Field_ValueType_Instance_Read()
        {
            var instance = new InstanceFieldValueType();
            _ = instance.Test_Field_ValueType_Instance;
        }

        public static void Test_Property_ValueType_Instance_Read()
        {
            var instance = new InstanceFieldValueType();
            _ = instance.Test_Property_ValueType_Instance;
        }

        public static void Test_Field_ValueType_Instance_Write()
        {
            var instance = new InstanceFieldValueType();
            instance.Test_Field_ValueType_Instance = 123;
        }

        public static void Test_Property_ValueType_Instance_Write()
        {
            var instance = new InstanceFieldValueType();
            instance.Test_Property_ValueType_Instance = 123;
        }

        public static void Test_Field_ReferenceType_Instance_Read()
        {
            var instance = new InstanceFieldReferenceType();
            _ = instance.Test_Field_ReferenceType_Instance;

        }

        public static void Test_Property_ReferenceType_Instance_Read()
        {
            var instance = new InstanceFieldReferenceType();
            _ = instance.Test_Property_ReferenceType_Instance;
        }

        public static void Test_Field_ReferenceType_Instance_Write()
        {
            var instance = new InstanceFieldReferenceType();
            instance.Test_Field_ReferenceType_Instance = new object();
        }

        public static void Test_Field_ValueType_OnValueType_Instance_Read()
        {
            var instance = new InstanceFieldOnValueType { ValueField = 42 };
            _ = instance.ValueField;
        }

        public static void Test_Field_ValueType_OnValueType_Instance_Write()
        {
            var instance = new InstanceFieldOnValueType();
            instance.ValueField = 42;
        }

        public static void Test_Field_ReferenceType_OnValueType_Instance_Read()
        {
            var instance = new InstanceFieldOnValueType { ReferenceField = new object() };
            _ = instance.ReferenceField;
        }

        public static void Test_Field_ReferenceType_OnValueType_Instance_Write()
        {
            var instance = new InstanceFieldOnValueType();
            instance.ReferenceField = new object();
        }

        public static void Test_Field_Generic_FromType_ValueType_OnReferenceType_Instance_Read()
        {
            var instance = new GenericInstanceFieldOnReferenceType<int> { ValueField = 42 };
            _ = instance.ValueField;
        }

        public static void Test_Field_Generic_FromType_ValueType_OnReferenceType_Instance_Write()
        {
            var instance = new GenericInstanceFieldOnReferenceType<int>();
            instance.ValueField = 42;
        }

        public static void Test_Field_Generic_FromType_ReferenceType_OnReferenceType_Instance_Read()
        {
            var instance = new GenericInstanceFieldOnReferenceType<object> { ReferenceField = new object() };
            _ = instance.ReferenceField;
        }

        public static void Test_Field_Generic_FromType_ReferenceType_OnReferenceType_Instance_Write()
        {
            var instance = new GenericInstanceFieldOnReferenceType<object>();
            instance.ReferenceField = new object();
        }

        public static void Test_Field_Generic_FromMethod_ValueType_OnReferenceType_Instance_Read()
        {
            var instance = new NonGenericWithGenericMethods { ValueField = 42 };
            instance.GenericMethodReadValue<int>();
        }

        public static void Test_Field_Generic_FromMethod_ValueType_OnReferenceType_Instance_Write()
        {
            var instance = new NonGenericWithGenericMethods();
            instance.GenericMethodWriteValue<int>(42);
        }

        public static void Test_Field_Generic_FromMethod_ReferenceType_OnReferenceType_Instance_Read()
        {
            var instance = new NonGenericWithGenericMethods { ReferenceField = new object() };
            instance.GenericMethodReadReference<object>();
        }

        public static void Test_Field_Generic_FromMethod_ReferenceType_OnReferenceType_Instance_Write()
        {
            var instance = new NonGenericWithGenericMethods();
            instance.GenericMethodWriteReference<object>(new object());
        }

        public static void Test_Field_Generic_FromBoth_ValueType_OnReferenceType_Instance_Read()
        {
            var instance = new GenericInstanceFieldOnReferenceType<int> { ValueField = 42 };
            _ = instance.GenericMethodRead<int>();
        }

        public static void Test_Field_Generic_FromBoth_ValueType_OnReferenceType_Instance_Write()
        {
            var instance = new GenericInstanceFieldOnReferenceType<int>();
            instance.GenericMethodWrite<int>(42);
        }

        public static void Test_Field_Generic_FromBoth_ReferenceType_OnReferenceType_Instance_Read()
        {
            var instance = new GenericInstanceFieldOnReferenceType<object> { ReferenceField = new object() };
            _ = instance.GenericMethodRead<object>();
        }

        public static void Test_Field_Generic_FromBoth_ReferenceType_OnReferenceType_Instance_Write()
        {
            var instance = new GenericInstanceFieldOnReferenceType<object>();
            instance.GenericMethodWrite<object>(new object());
        }

        public static void Test_Field_Generic_FromType_ValueType_OnValueType_Instance_Read()
        {
            var instance = new GenericInstanceFieldOnValueType<int> { ValueField = 42 };
            _ = instance.ValueField;
        }

        public static void Test_Field_Generic_FromType_ValueType_OnValueType_Instance_Write()
        {
            var instance = new GenericInstanceFieldOnValueType<int>();
            instance.ValueField = 42;
        }

        public static void Test_Field_Generic_FromType_ReferenceType_OnValueType_Instance_Read()
        {
            var instance = new GenericInstanceFieldOnValueType<object> { ReferenceField = new object() };
            _ = instance.ReferenceField;
        }

        public static void Test_Field_Generic_FromType_ReferenceType_OnValueType_Instance_Write()
        {
            var instance = new GenericInstanceFieldOnValueType<object>();
            instance.ReferenceField = new object();
        }

        public static void Test_Field_Generic_FromType_ArrayOfValueType_OnReferenceType_Instance_Read()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<int> { ArrayField = new int[1] };
            _ = instance.ArrayField;
        }

        public static void Test_Field_Generic_FromType_ArrayOfValueType_OnReferenceType_Instance_Write()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<int>();
            instance.ArrayField = new int[1];
        }

        public static void Test_Field_Generic_FromType_ArrayOfReferenceType_OnReferenceType_Instance_Read()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<object> { ArrayField = new object[1] };
            _ = instance.ArrayField;
        }

        public static void Test_Field_Generic_FromType_ArrayOfReferenceType_OnReferenceType_Instance_Write()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<object>();
            instance.ArrayField = new object[1];
        }

        public static void Test_Field_Generic_FromType_NestedGeneric_ValueType_OnReferenceType_Instance_Read()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<int> { ListField = new List<int> { 42 } };
            _ = instance.ListField;
        }

        public static void Test_Field_Generic_FromType_NestedGeneric_ValueType_OnReferenceType_Instance_Write()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<int>();
            instance.ListField = new List<int> { 42 };
        }

        public static void Test_Field_Generic_FromType_NestedGeneric_ReferenceType_OnReferenceType_Instance_Read()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<object> { ListField = new List<object> { new object() } };
            _ = instance.ListField;
        }

        public static void Test_Field_Generic_FromType_NestedGeneric_ReferenceType_OnReferenceType_Instance_Write()
        {
            var instance = new ComplexTypeInstanceFieldOnReferenceType<object>();
            instance.ListField = new List<object> { new object() };
        }

        public static void Test_Field_Generic_MultiParam_ValueType_OnReferenceType_Instance_Read()
        {
            var instance = new TwoTypeParamInstanceFieldOnReferenceType<object, int> { SecondField = 42 };
            _ = instance.SecondField;
        }

        public static void Test_Field_Generic_MultiParam_ValueType_OnReferenceType_Instance_Write()
        {
            var instance = new TwoTypeParamInstanceFieldOnReferenceType<object, int>();
            instance.SecondField = 42;
        }

        public static void Test_Field_Generic_MultiParam_ReferenceType_OnReferenceType_Instance_Read()
        {
            var instance = new TwoTypeParamInstanceFieldOnReferenceType<int, object> { SecondField = new object() };
            _ = instance.SecondField;
        }

        public static void Test_Field_Generic_MultiParam_ReferenceType_OnReferenceType_Instance_Write()
        {
            var instance = new TwoTypeParamInstanceFieldOnReferenceType<int, object>();
            instance.SecondField = new object();
        }

        public static void Test_Property_ReferenceType_Instance_Write()
        {
            var instance = new InstanceFieldReferenceType();
            instance.Test_Property_ReferenceType_Instance = new object();
        }

        public static void Test_Field_ValueType_Static_Read()
        {
            _ = StaticFieldValueType.Test_Field_ValueType_Static;

        }

        public static void Test_Property_ValueType_Static_Read()
        {
            _ = StaticFieldValueType.Test_Property_ValueType_Static;
        }

        public static void Test_Field_ValueType_Static_Write()
        {
            StaticFieldValueType.Test_Field_ValueType_Static = 123;

        }

        public static void Test_Property_ValueType_Static_Write()
        {
            StaticFieldValueType.Test_Property_ValueType_Static = 123;
        }

        public static void Test_Field_ReferenceType_Static_Read()
        {
            _ = StaticFieldReferenceType.Test_Field_ReferenceType_Static;
        }

        public static void Test_Property_ReferenceType_Static_Read()
        {
            _ = StaticFieldReferenceType.Test_Property_ReferenceType_Static;
        }

        public static void Test_Field_ReferenceType_Static_Write()
        {
            StaticFieldReferenceType.Test_Field_ReferenceType_Static = new object();
        }

        public static void Test_Property_ReferenceType_Static_Write()
        {
            StaticFieldReferenceType.Test_Property_ReferenceType_Static = new object();
        }

        public static void Test_Field_Volatile_ValueType_Static_Read()
        {
            _ = StaticFieldValueType.Test_Field_Volatile_ValueType_Static;
        }

        public static void Test_Field_Volatile_ValueType_Static_Write()
        {
            StaticFieldValueType.Test_Field_Volatile_ValueType_Static = 123;
        }

        public static void Test_Field_Volatile_ValueType_GenericStatic_Write()
        {
            GenericVolatileFlag<int>.Value = 123;
        }

        public static void Test_Field_Volatile_ValueType_Instance_Read()
        {
            var instance = new InstanceFieldValueType();
            _ = instance.Test_Field_Volatile_ValueType_Instance;
        }

        public static void Test_Field_Volatile_ValueType_Instance_Write()
        {
            var instance = new InstanceFieldValueType();
            instance.Test_Field_Volatile_ValueType_Instance = 123;
        }

        public static void Test_Field_ValueType_Static_TernaryWrite()
        {
            StaticFieldValueType.Test_Field_ValueType_Static = Environment.CurrentManagedThreadId < 0 ? 123 : 456;
        }

        public static void Test_Field_Volatile_ValueType_Static_TernaryWrite()
        {
            StaticFieldValueType.Test_Field_Volatile_ValueType_Static = Environment.CurrentManagedThreadId < 0 ? 123 : 456;
        }

        public static void Test_Field_ReferenceType_Instance_TernaryValueWrite()
        {
            var instance = new InstanceFieldReferenceType();
            instance.Test_Field_ReferenceType_Instance = Environment.CurrentManagedThreadId < 0 ? new object() : new object();
        }

        public static void Test_Field_ReferenceType_Instance_TernaryReceiverRead()
        {
            var first = new InstanceFieldReferenceType();
            var second = new InstanceFieldReferenceType();
            _ = (Environment.CurrentManagedThreadId < 0 ? first : second).Test_Field_ReferenceType_Instance;
        }

        public static void Test_Field_ReferenceType_OnValueType_InitOnlyObjectWrite()
        {
            var instance = new InstanceFieldOnValueType();
            instance.ReferenceField = new InitOnlyReferenceType { Value = 123 };
            GC.Collect();
            GC.KeepAlive(instance.ReferenceField);
        }

        public static void Test_Field_ValueType_OnConstructedValueType_Instance_Read()
        {
            StaticFieldValueType.Test_Field_ValueType_Static = new ConstructedValueType(42).ValueField;
            GC.Collect();
        }

        public static void Test_Field_ValueType_OnConstructedGenericValueType_Instance_Read()
        {
            StaticFieldValueType.Test_Field_ValueType_Static = new ConstructedValueType<int>(42).ValueField;
            GC.Collect();
        }

        public static void Test_Field_Prefixed_VolatileUnaligned_Instance_Read()
        {
            _ = PrefixedFieldAccess.ReadVolatileUnaligned(new PrefixedFieldAccess());
        }

        public static void Test_Field_Prefixed_UnalignedVolatile_Instance_Read()
        {
            _ = PrefixedFieldAccess.ReadUnalignedVolatile(new PrefixedFieldAccess());
        }

        public static void Test_Field_Prefixed_Unaligned_Instance_Read()
        {
            _ = PrefixedFieldAccess.ReadUnaligned(new PrefixedFieldAccess());
        }

        public static void Test_Field_Prefixed_VolatileUnaligned_BranchTarget_Instance_Read()
        {
            var first = new PrefixedFieldAccess();
            var second = new PrefixedFieldAccess();
            _ = PrefixedFieldAccess.ReadVolatileUnalignedFromEither(Environment.CurrentManagedThreadId > 0, first, second);
            _ = PrefixedFieldAccess.ReadVolatileUnalignedFromEither(Environment.CurrentManagedThreadId < 0, first, second);
        }

        public static void Test_Field_Prefixed_VolatileUnaligned_Instance_Write()
        {
            PrefixedFieldAccess.WriteVolatileUnaligned(new PrefixedFieldAccess(), 123);
        }

        public static void Test_Field_Prefixed_UnalignedVolatile_Instance_Write()
        {
            PrefixedFieldAccess.WriteUnalignedVolatile(new PrefixedFieldAccess(), 123);
        }

        public static void Test_Field_Prefixed_Unaligned_Instance_Write()
        {
            PrefixedFieldAccess.WriteUnaligned(new PrefixedFieldAccess(), 123);
        }

        public static void Test_Field_Prefixed_TailCall_Static_Increment()
        {
            _ = PrefixedFieldAccess.IncrementInTailPosition();
        }

        public static void Test_Field_ValueType_OnForeignNewObj_Instance_Write()
        {
            // The type is defined in another module, so only the stfld tells that newobj built an object
            _ = new PrefixedFieldAccess { Value = 123 };
        }

        public static void Test_Field_Atomic_ValueType_Static_Increment()
        {
            Interlocked.Increment(ref StaticFieldValueType.Test_Field_Atomic_ValueType_Static);
        }

        public static void Test_Field_Atomic_ValueType_Static_CompareExchange()
        {
            Interlocked.CompareExchange(ref StaticFieldValueType.Test_Field_Atomic_ValueType_Static, 1, 0);
        }

        public static void Test_Field_Atomic_ValueType_Static_CompareExchangeComputedArguments()
        {
            var value = Environment.CurrentManagedThreadId;
            Interlocked.CompareExchange(
                ref StaticFieldValueType.Test_Field_Atomic_ValueType_Static,
                value + 1,
                value - 1);
        }

        public static void Test_Field_Atomic_ValueType_Local_Increment()
        {
            var local = 0;
            Interlocked.Increment(ref local);
        }

        public static void Test_Field_Atomic_ValueType_Static_Read()
        {
            _ = Interlocked.Read(ref StaticFieldValueType.Test_Field_Atomic_ValueType_Static_Long);
        }

        public static void Test_Field_Atomic_ReferenceType_Static_CompareExchange()
        {
            Interlocked.CompareExchange(ref StaticFieldReferenceType.Test_Field_Atomic_ReferenceType_Static, "value", null);
        }

        public static void Test_Field_Atomic_ReferenceType_Instance_CompareExchange()
        {
            var instance = new InstanceFieldReferenceType();
            Interlocked.CompareExchange(ref instance.Test_Field_Atomic_ReferenceType_Instance, "value", null);
        }

        public static void Test_Field_VolatileCall_ReferenceType_Static_Read()
        {
            _ = Volatile.Read(ref StaticFieldReferenceType.Test_Field_ReferenceType_Static);
        }

        public static void Test_Field_VolatileCall_ReferenceType_Static_Write()
        {
            Volatile.Write(ref StaticFieldReferenceType.Test_Field_ReferenceType_Static, new object());
        }

        public static void Test_Field_Atomic_ValueType_Instance_Increment()
        {
            var instance = new InstanceFieldValueType();
            Interlocked.Increment(ref instance.Test_Field_Atomic_ValueType_Instance);
        }

        public static void Test_Field_Atomic_ValueType_Instance_CompareExchange()
        {
            var instance = new InstanceFieldValueType();
            Interlocked.CompareExchange(ref instance.Test_Field_Atomic_ValueType_Instance, 1, 0);
        }

        public static void Test_Field_Atomic_ValueType_OnValueType_Instance_Increment()
        {
            var instance = new InstanceFieldOnValueType();
            Interlocked.Increment(ref instance.ValueField);
        }

        public static void Test_Field_VolatileCall_ValueType_Instance_Read()
        {
            var instance = new InstanceFieldValueType();
            _ = Volatile.Read(ref instance.Test_Field_ValueType_Instance);
        }

        public static void Test_Field_VolatileCall_ValueType_Instance_Write()
        {
            var instance = new InstanceFieldValueType();
            Volatile.Write(ref instance.Test_Field_ValueType_Instance, 123);
        }

        public static void Test_Field_VolatileCall_ValueType_Static_Read()
        {
            _ = Volatile.Read(ref StaticFieldValueType.Test_Field_ValueType_Static);
        }

        public static void Test_Field_VolatileCall_ValueType_Static_Write()
        {
            Volatile.Write(ref StaticFieldValueType.Test_Field_ValueType_Static, 123);
        }

        public static void Test_Field_VolatileCall_ValueType_GenericStatic_Write()
        {
            Volatile.Write(ref GenericAtomicFlag<int>.Value, 123);
        }

        public static void Test_Field_GenericMethodInstantiations_Static_Write()
        {
            // The reference type instantiation shares code, each value type instantiation is compiled separately
            WriteStaticInGenericMethod(new object());
            WriteStaticInGenericMethod(1);
            WriteStaticInGenericMethod(2L);
        }

        private static void WriteStaticInGenericMethod<T>(T value)
        {
            StaticFieldValueType.Test_Field_ValueType_Static = value!.GetHashCode();
        }

        public static void Test_Array_I_Read()
        {
            ArrayElement.Test_Array_I = new nuint[1];
            var cpy = ArrayElement.Test_Array_I[0];
        }

        public static void Test_Array_I_Write()
        {
            ArrayElement.Test_Array_I = new nuint[1];
            ArrayElement.Test_Array_I[0] = 123;
        }

        public static void Test_Array_I1_Read()
        {
            ArrayElement.Test_Array_I1 = new sbyte[1];
            var cpy = ArrayElement.Test_Array_I1[0];
        }

        public static void Test_Array_I1_Write()
        {
            ArrayElement.Test_Array_I1 = new sbyte[1];
            ArrayElement.Test_Array_I1[0] = 123;
        }

        public static void Test_Array_I2_Read()
        {
            ArrayElement.Test_Array_I2 = new short[1];
            var cpy = ArrayElement.Test_Array_I2[0];
        }

        public static void Test_Array_I2_Write()
        {
            ArrayElement.Test_Array_I2 = new short[1];
            ArrayElement.Test_Array_I2[0] = 123;
        }

        public static void Test_Array_I4_Read()
        {
            ArrayElement.Test_Array_I4 = new int[1];
            var cpy = ArrayElement.Test_Array_I4[0];
        }

        public static void Test_Array_I4_Write()
        {
            ArrayElement.Test_Array_I4 = new int[1];
            ArrayElement.Test_Array_I4[0] = 123;
        }

        public static void Test_Array_I8_Read()
        {
            ArrayElement.Test_Array_I8 = new long[1];
            var cpy = ArrayElement.Test_Array_I8[0];
        }

        public static void Test_Array_I8_Write()
        {
            ArrayElement.Test_Array_I8 = new long[1];
            ArrayElement.Test_Array_I8[0] = 123;
        }

        public static void Test_Array_U1_Read()
        {
            ArrayElement.Test_Array_U1 = new byte[1];
            var cpy = ArrayElement.Test_Array_U1[0];
        }

        public static void Test_Array_U1_Write()
        {
            ArrayElement.Test_Array_U1 = new byte[1];
            ArrayElement.Test_Array_U1[0] = 123;
        }

        public static void Test_Array_U2_Read()
        {
            ArrayElement.Test_Array_U2 = new ushort[1];
            var cpy = ArrayElement.Test_Array_U2[0];
        }

        public static void Test_Array_U2_Write()
        {
            ArrayElement.Test_Array_U2 = new ushort[1];
            ArrayElement.Test_Array_U2[0] = 123;
        }

        public static void Test_Array_U4_Read()
        {
            ArrayElement.Test_Array_U4 = new uint[1];
            var cpy = ArrayElement.Test_Array_U4[0];
        }

        public static void Test_Array_U4_Write()
        {
            ArrayElement.Test_Array_U4 = new uint[1];
            ArrayElement.Test_Array_U4[0] = 123;
        }

        public static void Test_Array_U8_Read()
        {
            ArrayElement.Test_Array_U8 = new ulong[1];
            var cpy = ArrayElement.Test_Array_U8[0];
        }

        public static void Test_Array_U8_Write()
        {
            ArrayElement.Test_Array_U8 = new ulong[1];
            ArrayElement.Test_Array_U8[0] = 123;
        }

        public static void Test_Array_R4_Read()
        {
            ArrayElement.Test_Array_R4 = new float[1];
            var cpy = ArrayElement.Test_Array_R4[0];
        }

        public static void Test_Array_R4_Write()
        {
            ArrayElement.Test_Array_R4 = new float[1];
            ArrayElement.Test_Array_R4[0] = 123;
        }

        public static void Test_Array_R8_Read()
        {
            ArrayElement.Test_Array_R8 = new double[1];
            var cpy = ArrayElement.Test_Array_R8[0];
        }

        public static void Test_Array_R8_Write()
        {
            ArrayElement.Test_Array_R8 = new double[1];
            ArrayElement.Test_Array_R8[0] = 123;
        }

        public static void Test_Array_Ref_Read()
        {
            ArrayElement.Test_Array_Ref = new object[1];
            var cpy = ArrayElement.Test_Array_Ref[0];
        }

        public static void Test_Array_Ref_Write()
        {
            ArrayElement.Test_Array_Ref = new object[1];
            ArrayElement.Test_Array_Ref[0] = 123;
        }

        public static void Test_Array_Struct_Read()
        {
            ArrayElement.Test_Array_Struct = new DateTime[1];
            var cpy = ArrayElement.Test_Array_Struct[0];
        }

        public static void Test_Array_Struct_Write()
        {
            ArrayElement.Test_Array_Struct = new DateTime[1];
            ArrayElement.Test_Array_Struct[0] = DateTime.UtcNow;
        }

        public static void Test_NoDeadlock()
        {
            var lockObj1 = new object();
            var lockObj2 = new object();

            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                for (;;)
                {
                    lock (lockObj1)
                    {
                        lock (lockObj2)
                        {
                        }
                    }
                }
            });

            var thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                for (;;)
                {
                    lock (lockObj1)
                    {
                        lock (lockObj2)
                        {
                        }
                    }
                }
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread1.Start();
            thread2.Start();

            Thread.Sleep(2000);
        }

        public static void Test_Deadlock_SimpleDeadlock_UsingMonitor()
        {
            using var mutex = Mutex.OpenExisting(GetSynchronizationMutexName());
            var lockObj1 = new object();
            var lockObj2 = new object();
            var thread1HoldsLock1 = new SemaphoreSlim(0, 1);
            var thread2HoldsLock2 = new SemaphoreSlim(0, 1);

            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                lock (lockObj1)
                {
                    thread1HoldsLock1.Release();
                    thread2HoldsLock2.Wait();
                    lock (lockObj2) { }
                }
            });

            var thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                lock (lockObj2)
                {
                    thread2HoldsLock2.Release();
                    thread1HoldsLock1.Wait();
                    lock (lockObj1) { }
                }
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread1.Start();
            thread2.Start();
            mutex.WaitOne(WaitTimeout);
        }
        
#if NET9_0_OR_GREATER
        public static void Test_Deadlock_SimpleDeadlock_UsingLock()
        {
            using var mutex = Mutex.OpenExisting(GetSynchronizationMutexName());
            var lockObj1 = new Lock();
            var lockObj2 = new Lock();
            var thread1HoldsLock1 = new SemaphoreSlim(0, 1);
            var thread2HoldsLock2 = new SemaphoreSlim(0, 1);

            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                lock (lockObj1)
                {
                    thread1HoldsLock1.Release();
                    thread2HoldsLock2.Wait();
                    lock (lockObj2) { }
                }
            });

            var thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                lock (lockObj2)
                {
                    thread2HoldsLock2.Release();
                    thread1HoldsLock1.Wait();
                    lock (lockObj1) { }
                }
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread1.Start();
            thread2.Start();
            mutex.WaitOne(WaitTimeout);
        }
#endif

        public static void Test_Deadlock_ThreadJoinDeadlock()
        {
            using var mutex = Mutex.OpenExisting(GetSynchronizationMutexName());
            Thread? thread1 = null;
            Thread? thread2 = null;
            var thread1Ready = new AutoResetEvent(false);
            var thread2Ready = new AutoResetEvent(false);

            thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                thread1Ready.Set();
                thread2Ready.WaitOne();
                thread2!.Join();
            });

            thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                thread2Ready.Set();
                thread1Ready.WaitOne();
                thread1!.Join();
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread1.Start();
            thread2.Start();
            mutex.WaitOne(WaitTimeout);
        }

        public static void Test_Deadlock_MixedMonitorAndThreadJoinDeadlock()
        {
            using var mutex = Mutex.OpenExisting(GetSynchronizationMutexName());
            Thread? thread1 = null;
            Thread? thread2 = null;
            Thread? thread3 = null;
            var lockObj = new object();
            var sync1 = new AutoResetEvent(false);
            var sync2 = new AutoResetEvent(false);
            var sync3 = new AutoResetEvent(false);
            var sync4 = new AutoResetEvent(false);

            // Thread 1: Acquires lock, then waits for Thread 2 to join
            thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                lock (lockObj)
                {
                    sync1.Set();
                    sync2.WaitOne();
                    thread2!.Join();
                }
            });

            // Thread 2: Waits for Thread 3 to join
            thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                sync1.WaitOne();
                sync2.Set();
                // Signal that we're ready to wait for thread3
                sync4.Set();
                sync3.WaitOne();
                thread3!.Join();
            });

            // Thread 3: Tries to acquire the lock held by Thread 1
            thread3 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread3";
                // Wait for Thread2 to be ready before we signal sync3
                sync4.WaitOne();
                sync3.Set();
                lock (lockObj)
                {
                    // Never reached
                }
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread3.IsBackground = true;
            thread1.Start();
            thread2.Start();
            thread3.Start();
            mutex.WaitOne(WaitTimeout);
        }

        public static void Test_Deadlock_ThreeThreadLockCycle()
        {
            using var mutex = Mutex.OpenExisting(GetSynchronizationMutexName());
            var lockObj1 = new object();
            var lockObj2 = new object();
            var lockObj3 = new object();
            var thread1HoldsLock1 = new SemaphoreSlim(0, 1);
            var thread2HoldsLock2 = new SemaphoreSlim(0, 1);
            var thread3HoldsLock3 = new SemaphoreSlim(0, 1);

            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                lock (lockObj1)
                {
                    thread1HoldsLock1.Release();
                    thread2HoldsLock2.Wait();
                    lock (lockObj2) { }
                }
            });

            var thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                lock (lockObj2)
                {
                    thread2HoldsLock2.Release();
                    thread3HoldsLock3.Wait();
                    lock (lockObj3) { }
                }
            });

            var thread3 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread3";
                lock (lockObj3)
                {
                    thread3HoldsLock3.Release();
                    thread1HoldsLock1.Wait();
                    lock (lockObj1) { }
                }
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread3.IsBackground = true;
            thread1.Start();
            thread2.Start();
            thread3.Start();
            mutex.WaitOne(WaitTimeout);
        }

        public static void Test_Deadlock_AfterReentrantMonitorExit()
        {
            RunInOppositeLockOrder(new object(), new object(), (outer, inner, bothHoldOuter) =>
            {
                lock (outer)
                {
                    lock (outer) { }
                    bothHoldOuter.SignalAndWait();
                    lock (inner) { }
                }
            });
        }

        public static void Test_Deadlock_AfterMonitorWaitInReentrantLock()
        {
            RunInOppositeLockOrder(new object(), new object(), (outer, inner, bothHoldOuter) =>
            {
                lock (outer)
                {
                    lock (outer)
                    {
                        Monitor.Wait(outer, millisecondsTimeout: 1);
                    }
                    bothHoldOuter.SignalAndWait();
                    lock (inner) { }
                }
            });
        }

        public static void Test_Deadlock_AfterReaderWriterLockSlimDowngrade()
        {
            RunInOppositeLockOrder(new ReaderWriterLockSlim(), new ReaderWriterLockSlim(), (outer, inner, bothHoldOuter) =>
            {
                outer.EnterUpgradeableReadLock();
                outer.EnterWriteLock();
                outer.ExitWriteLock();
                bothHoldOuter.SignalAndWait();
                inner.EnterWriteLock();
            });
        }

        private static void RunInOppositeLockOrder<TLock>(TLock first, TLock second, Action<TLock, TLock, Barrier> body)
        {
            using var mutex = Mutex.OpenExisting(GetSynchronizationMutexName());
            var bothHoldOuter = new Barrier(participantCount: 2);
            var thread1 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread1";
                body(first, second, bothHoldOuter);
            });
            var thread2 = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_Thread2";
                body(second, first, bothHoldOuter);
            });

            thread1.IsBackground = true;
            thread2.IsBackground = true;
            thread1.Start();
            thread2.Start();
            mutex.WaitOne(WaitTimeout);
        }

        public static void Test_NoDeadlock_JoinExitedThreadThatWaitedForLock()
        {
            using var threadDestroyed = Mutex.OpenExisting(GetSynchronizationMutexName());
            var lockObj = new object();
            var isRunning = false;
            var thread = new Thread(() =>
            {
                Thread.CurrentThread.Name = "TEST_ExitedThread";
                Volatile.Write(ref isRunning, true);
                lock (lockObj) { }
            });
            thread.IsBackground = true;

            lock (lockObj)
            {
                thread.Start();
                SpinUntil(() => Volatile.Read(ref isRunning) && thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin));
            }

            if (!threadDestroyed.WaitOne(WaitTimeout))
                throw new TimeoutException("The analysis did not observe the destruction of the thread.");
            thread.Join();
        }

        public static void Test_DataRace_ReferenceType_Static_ReadWriteRace()
        {
            DataRace.Test_DataRace_ReferenceType_Static = new object();
            RunConcurrently(
                () => _ = DataRace.Test_DataRace_ReferenceType_Static,
                () => DataRace.Test_DataRace_ReferenceType_Static = new object());
        }

        public static void Test_DataRace_ValueType_Static_ReadWriteRace()
        {
            DataRace.Test_DataRace_ValueType_Static = 0;
            RunConcurrently(
                () => _ = DataRace.Test_DataRace_ValueType_Static,
                () => DataRace.Test_DataRace_ValueType_Static = 123);
        }

        public static void Test_DataRace_DeepStack_HelperWriteRace()
        {
            DataRace.Test_DataRace_ReferenceType_Static = new object();
            RunConcurrently(
                () => _ = DataRace.Test_DataRace_ReferenceType_Static,
                () => DeepStackCaller());
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DeepStackCaller()
        {
            DeepStackWriteHelper();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DeepStackWriteHelper()
        {
            DataRace.Test_DataRace_ReferenceType_Static = new object();
        }

        public static void Test_DataRace_ReferenceType_Instance_ReadWriteRace()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            RunConcurrently(
                () => _ = instance.Test_DataRace_ReferenceType_InstanceField,
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object());
        }

        public static void Test_DataRace_ValueType_Instance_ReadWriteRace()
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceField = 0 };
            RunConcurrently(
                () => _ = instance.Test_DataRace_ValueType_InstanceField,
                () => instance.Test_DataRace_ValueType_InstanceField = 123);
        }

        public static void Test_DataRace_CrossAssembly_Instance_ReadWriteRace()
        {
            var instance = new PrefixedFieldAccess();
            RunConcurrently(
                () => _ = PrefixedFieldAccess.ReadValue(instance),
                () => instance.Value = 123);
        }

        public static void Test_DataRace_CrossAssembly_Static_ReadWriteRace()
        {
            PrefixedFieldAccess.Counter = 0;
            RunConcurrently(
                () => _ = PrefixedFieldAccess.ReadCounter(),
                () => PrefixedFieldAccess.Counter = 123);
        }

        public static void Test_DataRace_CrossAssembly_ChildProcessWithOwnAssemblyCopies()
        {
            // The parent has to load its copy of the referenced assembly first
            PrefixedFieldAccess.Counter = 0;

            var assemblyPath = Environment.GetCommandLineArgs()[0];
            var copiesDirectory = Directory.CreateTempSubdirectory("sharpdetect-subject-");
            try
            {
                foreach (var file in Directory.GetFiles(Path.GetDirectoryName(assemblyPath)!))
                    File.Copy(file, Path.Combine(copiesDirectory.FullName, Path.GetFileName(file)));

                RunChildProcess(
                    Path.Combine(copiesDirectory.FullName, Path.GetFileName(assemblyPath)),
                    nameof(Test_DataRace_CrossAssembly_Static_ReadWriteRace));
            }
            finally
            {
                copiesDirectory.Delete(recursive: true);
            }
        }

        public static void Test_DataRace_GenericSelfReference_Instance_ReadWriteRace()
        {
            var instance = new GenericSelfReferencedField<int>();
            RunConcurrently(
                () => _ = instance.Read(),
                () => instance.Value = 123);
        }

        public static void Test_DataRace_GenericSelfReference_Static_ReadWriteRace()
        {
            GenericSelfReferencedField<int>.StaticValue = 0;
            RunConcurrently(
                () => _ = GenericSelfReferencedField<int>.ReadStatic(),
                () => GenericSelfReferencedField<int>.StaticValue = 123);
        }

        public static void Test_DataRace_GenericSelfReference_SharedCode_Static_ReadWriteRace()
        {
            GenericSelfReferencedField<string>.StaticValue = null;
            RunConcurrently(
                () => _ = GenericSelfReferencedField<string>.ReadStatic(),
                () => GenericSelfReferencedField<string>.StaticValue = "hello");
        }

        public static void Test_NoDataRace_GenericSelfReference_SharedCode_Static_DifferentInstantiations_WriteWrite()
        {
            RunConcurrently(
                () => GenericSelfReferencedField<string>.WriteStatic("hello"),
                () => GenericSelfReferencedField<object>.WriteStatic(new object()));
        }

        public static void Test_DataRace_ReferenceType_Static_WriteReadRace()
        {
            DataRace.Test_DataRace_ReferenceType_Static = new object();
            RunConcurrently(
                () => DataRace.Test_DataRace_ReferenceType_Static = new object(),
                () => _ = DataRace.Test_DataRace_ReferenceType_Static);
        }

        public static void Test_DataRace_ValueType_Static_WriteReadRace()
        {
            DataRace.Test_DataRace_ValueType_Static = 0;
            RunConcurrently(
                () => DataRace.Test_DataRace_ValueType_Static = 123,
                () => _ = DataRace.Test_DataRace_ValueType_Static);
        }

        public static void Test_DataRace_Static_WrittenInInstanceCtor_WriteReadRace()
        {
            RunConcurrently(
                () => _ = new DataRace(123, new object(), setProperties: false),
                () => _ = DataRace.Test_DataRace_ValueType_StaticWrittenInCtor);
        }

        public static void Test_DataRace_Static_AutoProperty_WriteReadRace()
        {
            RunConcurrently(
                () => DataRace.Test_DataRace_ValueType_StaticProperty = 99,
                () => _ = DataRace.Test_DataRace_ValueType_StaticProperty);
        }

        public static void Test_DataRace_ReferenceType_Instance_WriteReadRace()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            RunConcurrently(
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object(),
                () => _ = instance.Test_DataRace_ReferenceType_InstanceField);
        }

        public static void Test_DataRace_ValueType_Instance_WriteReadRace()
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceField = 0 };
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceField = 123,
                () => _ = instance.Test_DataRace_ValueType_InstanceField);
        }

        public static void Test_NoDataRace_ReferenceType_Static_CorrectLocks()
        {
            var lockObj = new object();

            void WriteUnderLock()
            {
                lock (lockObj)
                    DataRace.Test_DataRace_ReferenceType_Static = new object();
            }

            RunConcurrently(WriteUnderLock, WriteUnderLock);
        }

        public static void Test_NoDataRace_ReferenceType_Static_ReadReadNoRace()
        {
            DataRace.Test_DataRace_ReferenceType_Static = new object();
            RunConcurrently(
                () => _ = DataRace.Test_DataRace_ReferenceType_Static,
                () => _ = DataRace.Test_DataRace_ReferenceType_Static);
        }

        public static void Test_NoDataRace_ValueType_Static_ReadReadNoRace()
        {
            DataRace.Test_DataRace_ValueType_Static = 123;
            RunConcurrently(
                () => _ = DataRace.Test_DataRace_ValueType_Static,
                () => _ = DataRace.Test_DataRace_ValueType_Static);
        }

        public static void Test_DataRace_ReferenceType_Instance_WriteWriteRace()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            RunConcurrently(
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object(),
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object());
        }

        public static void Test_DataRace_ValueType_Instance_WriteWriteRace()
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceField = 0 };
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceField = 123,
                () => instance.Test_DataRace_ValueType_InstanceField = 456);
        }

        public static void Test_DataRace_StaticReadonlyReceiver_Instance_WriteWriteRace()
        {
            RunConcurrently(
                () => DataRaceReceivers.StaticReadonly.Test_DataRace_ValueType_InstanceField = 123,
                () => DataRaceReceivers.StaticReadonly.Test_DataRace_ValueType_InstanceField = 456);
        }

        public static void Test_DataRace_VolatileStaticReceiver_Instance_WriteWriteRace()
        {
            RunConcurrently(
                () => DataRaceReceivers.VolatileStatic.Test_DataRace_ValueType_InstanceField = 123,
                () => DataRaceReceivers.VolatileStatic.Test_DataRace_ValueType_InstanceField = 456);
        }

        public static void Test_DataRace_VolatileReceiver_Instance_WriteWriteRace()
        {
            var receivers = new DataRaceReceivers();
            RunConcurrently(
                () => receivers.Volatile.Test_DataRace_ValueType_InstanceField = 123,
                () => receivers.Volatile.Test_DataRace_ValueType_InstanceField = 456);
        }

        public static void Test_DataRace_InitOnlyValueType_Instance_WriteWriteRace()
        {
            var receivers = new DataRaceReceivers();
            RunConcurrently(
                () => receivers.InitOnlyValue = new InitOnlyValueType { Value = 123 },
                () => receivers.InitOnlyValue = new InitOnlyValueType { Value = 456 });
        }

        public static void Test_NoDataRace_Finalizer_ClearsHandleWrittenInConstructor()
        {
            AllocateAndDropHandleOwners();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AllocateAndDropHandleOwners()
        {
            Task.Run(() =>
            {
                for (var i = 1; i <= 16; i++)
                    _ = new NativeHandleOwner(i);
            }).Wait();
        }

        public static void Test_DataRace_FinalizableObject_ConcurrentWrites()
        {
            var instance = new NativeHandleOwner(1);
            RunConcurrently(
                () => instance.Handle = 123,
                () => instance.Handle = 456);
            GC.KeepAlive(instance);
        }

        public static void Test_DataRace_ReferenceType_Instance_SingleWriterWriteReadRace()
        {
            var instance = new DataRace();
            RunConcurrently(
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object(),
                () => _ = instance.Test_DataRace_ReferenceType_InstanceField);
        }

        public static void Test_DataRace_ValueType_Instance_SingleWriterWriteReadRace()
        {
            var instance = new DataRace();
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceField = 123,
                () => _ = instance.Test_DataRace_ValueType_InstanceField);
        }

        public static void Test_DataRace_AutoProperty_Instance_PostPublicationWriteReadRace()
        {
            var instance = new DataRace(42, new object(), setProperties: true);
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceProperty = 99,
                () => _ = instance.Test_DataRace_ValueType_InstanceProperty);
        }

        public static void Test_NoDataRace_ConstructorWrite_PublishThenRead()
        {
            var instance = new DataRace(42, new object(), setProperties: false);
            RunConcurrently(
                () => _ = instance.Test_DataRace_ValueType_InstanceField,
                () => _ = instance.Test_DataRace_ValueType_InstanceField);
        }

        public static void Test_NoDataRace_ConstructorAutoPropertyWrite_PublishThenRead()
        {
            var instance = new DataRace(42, new object(), setProperties: true);
            RunConcurrently(
                () => _ = instance.Test_DataRace_ValueType_InstanceProperty,
                () => _ = instance.Test_DataRace_ValueType_InstanceProperty);
        }

        public static void Test_NoDataRace_ThreadLocalObjects_UnderCompactingGc()
        {
            RunConcurrently(
                AccessThreadLocalObjects,
                AccessThreadLocalObjects,
                () =>
                {
                    for (var i = 0; i < 200; i++)
                    {
                        _ = new byte[1024];
                        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
                    }
                });
        }

        private static void AccessThreadLocalObjects()
        {
            GcStressHolder? previous = null;
            for (var i = 0; i < 20_000; i++)
            {
                var holder = new GcStressHolder { Value = i, Next = previous };
                holder.Value += holder.Next?.Value ?? 0;
                previous = i % 16 == 0 ? null : holder;
            }
        }

        private sealed class GcStressHolder
        {
            public int Value;
            public GcStressHolder? Next;
        }

        public static void Test_NoDataRace_StaticCctorHelperWrite_ConcurrentFirstAccess()
        {
            RunConcurrently(
                () => _ = StaticCctorHelperInit.Value,
                () => _ = StaticCctorHelperInit.Value);
        }

        public static void Test_NoDataRace_StaticReadonlyHierarchy_ConcurrentFirstAccess()
        {
            RunConcurrently(
                () => _ = StaticReadonlyHierarchyInit.Root.Child!.Value,
                () => _ = StaticReadonlyHierarchyInit.Root.Child!.Value,
                () => _ = StaticReadonlyHierarchyInit.Root.Child!.Value);
        }

        public static void Test_NoDataRace_StaticMutableHierarchy_ConcurrentFirstAccess()
        {
            RunConcurrently(
                () => _ = StaticMutableHierarchyInit.Root.Child!.Value,
                () => _ = StaticMutableHierarchyInit.Root.Child!.Value,
                () => _ = StaticMutableHierarchyInit.Root.Child!.Value);
        }

        public static void Test_DataRace_StaticHierarchy_PostInitializationWriteReadRace()
        {
            RunConcurrently(
                () => StaticHierarchyPostInitWrite.Root.Child!.Value = 99,
                () => _ = StaticHierarchyPostInitWrite.Root.Child!.Value);
        }

        public static void Test_DataRace_StaticFirstTouchWrite_WriteReadRace()
        {
            RunConcurrently(
                () => FirstTouchStoreInit.Value = 99,
                () =>
                {
                    _ = FirstTouchStoreInit.Value;
                });
        }

        public static void Test_TypeInitializer_Completes()
        {
            _ = StaticReadonlyHierarchyInit.Root;
        }

        public static void Test_TypeInitializer_Throws()
        {
            try
            {
                _ = ThrowingTypeInitializer.Value;
            }
            catch (TypeInitializationException)
            {
            }
        }

        public static void Test_TypeInitializer_CatchesRethrownException()
        {
            _ = TypeInitializerCatchingRethrownException.Value;
        }

        public static void Test_TypeInitializer_CatchesExceptionEscapingFinally()
        {
            _ = TypeInitializerCatchingExceptionEscapingFinally.Value;
        }

        public static void Test_NoDataRace_ConcurrentDictionaryPublishThenRead()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            RunConcurrently(
                () =>
                {
                    var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 };
                    var published = dictionary.GetOrAdd(1, instance);
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                },
                () =>
                {
                    var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 };
                    var published = dictionary.GetOrAdd(1, instance);
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_NoDataRace_ConcurrentDictionaryGetOrAddFactoryThenRead()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            Func<int, DataRace> factory = _ => new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 };
            RunConcurrently(
                () =>
                {
                    var published = dictionary.GetOrAdd(1, factory);
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                },
                () =>
                {
                    var published = dictionary.GetOrAdd(1, factory);
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        private const int ContendedKeysCount = 1000;

        public static void Test_NoDataRace_ConcurrentDictionaryContendedGetOrAdd()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            ReadContendedValues(key => dictionary.GetOrAdd(key, new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 }));
        }

        public static void Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactory()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            ReadContendedValues(key => dictionary.GetOrAdd(key, _ => new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 }));
        }

        public static void Test_NoDataRace_ConcurrentDictionaryContendedGetOrAddFactoryWithArgument()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            ReadContendedValues(key => dictionary.GetOrAdd(
                key,
                (_, value) => new DataRace { Test_DataRace_ValueType_InstanceProperty = value },
                42));
        }

        private static void ReadContendedValues(Func<int, DataRace> getOrAdd)
        {
            void ReadAll()
            {
                for (var key = 0; key < ContendedKeysCount; key++)
                    _ = getOrAdd(key).Test_DataRace_ValueType_InstanceProperty;
            }

            RunConcurrently(ReadAll, ReadAll, ReadAll, ReadAll);
        }

        public static void Test_DataRace_ConcurrentDictionaryGetOrAddPostPublicationWrite()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            var instance = dictionary.GetOrAdd(1, _ => new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 });
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceProperty = 99,
                () =>
                {
                    var published = dictionary.GetOrAdd(1, _ => new DataRace());
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_NoDataRace_ConcurrentDictionaryAddOrUpdateKeepsReplacedValue()
        {
            var dictionary = new ConcurrentDictionary<int, object>();
            void AddOrUpdate() => dictionary.AddOrUpdate(
                1,
                _ => new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 },
                (_, replaced) => new[] { replaced });

            // Enumeration takes no locks and is not modelled, so waiting does not order the threads
            void WaitForValue(Func<object, bool> predicate)
            {
                if (!SpinWait.SpinUntil(() => dictionary.Any(pair => predicate(pair.Value)), WaitTimeout))
                    throw new TimeoutException("The expected value was never stored.");
            }

            RunConcurrently(
                AddOrUpdate,
                () =>
                {
                    WaitForValue(value => value is DataRace);
                    AddOrUpdate();
                },
                () =>
                {
                    WaitForValue(value => value is object[]);
                    var replaced = (DataRace)((object[])dictionary[1])[0];
                    _ = replaced.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_DataRace_ConcurrentDictionaryAddOrUpdateReplacedValueWrite()
        {
            var dictionary = new ConcurrentDictionary<int, object>();
            var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 };
            dictionary[1] = instance;
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceProperty = 99,
                () =>
                {
                    var updated = (object[])dictionary.AddOrUpdate(1, _ => new object(), (_, replaced) => new[] { replaced });
                    _ = ((DataRace)updated[0]).Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_NoDataRace_ConcurrentDictionaryMissingKeyThrows()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            RunConcurrently(
                () => { try { _ = dictionary[42]; } catch (KeyNotFoundException) { } },
                () => { try { _ = dictionary[42]; } catch (KeyNotFoundException) { } });
        }

        public static void Test_DataRace_ConcurrentDictionaryPostPublicationWrite()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 };
            dictionary[1] = instance;
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceProperty = 99,
                () =>
                {
                    var published = dictionary[1];
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_NoDataRace_LazyPublishThenRead()
        {
            var lazy = new Lazy<DataRace>(() => new DataRace { Test_DataRace_ValueType_InstanceProperty = 42 });
            RunConcurrently(
                () =>
                {
                    var published = lazy.Value;
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                },
                () =>
                {
                    var published = lazy.Value;
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_NoDataRace_LazyValueTypePublishThenRead()
        {
            var lazy = new Lazy<int>(() => 42);
            RunConcurrently(
                () => _ = lazy.Value,
                () => _ = lazy.Value);
        }

        public static void Test_NoDataRace_LazyFactoryThrows()
        {
            var lazy = new Lazy<DataRace>(() => throw new InvalidOperationException("Factory failed."));
            RunConcurrently(
                () => { try { _ = lazy.Value; } catch (InvalidOperationException) { } },
                () => { try { _ = lazy.Value; } catch (InvalidOperationException) { } });
        }

        public static void Test_DataRace_LazyPostPublicationWrite()
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 };
            var lazy = new Lazy<DataRace>(() => instance);
            _ = lazy.Value;
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceProperty = 99,
                () =>
                {
                    var published = lazy.Value;
                    _ = published.Test_DataRace_ValueType_InstanceProperty;
                });
        }

        public static void Test_DataRace_StaticHelperWrite_NotFromCctor_WriteReadRace()
        {
            StaticHelperWrite.WriteValue(1);
            RunConcurrently(
                () => StaticHelperWrite.WriteValue(99),
                () => _ = StaticHelperWrite.Value);
        }

        public static void Test_NoDataRace_CtorSetterWrite_PublishThenRead()
        {
            var instance = new CtorSetterInit(42);
            RunConcurrently(
                () => _ = instance.Value,
                () => _ = instance.Value);
        }

        public static void Test_DataRace_ObjectInitializerThenPostPublicationWrite()
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 };
            RunConcurrently(
                () => instance.Test_DataRace_ValueType_InstanceProperty = 99,
                () => _ = instance.Test_DataRace_ValueType_InstanceProperty);
        }

        public static void Test_NoDataRace_ReferenceType_Instance_ReadReadNoRace()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            RunConcurrently(
                () => _ = instance.Test_DataRace_ReferenceType_InstanceField,
                () => _ = instance.Test_DataRace_ReferenceType_InstanceField);
        }

        public static void Test_NoDataRace_ValueType_Instance_ReadReadNoRace()
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceField = 123 };
            RunConcurrently(
                () => _ = instance.Test_DataRace_ValueType_InstanceField,
                () => _ = instance.Test_DataRace_ValueType_InstanceField);
        }

        public static void Test_NoDataRace_ThreadStatic_ReferenceType()
        {
            DataRace.Test_ThreadStatic_ReferenceType = new object();
            RunConcurrently(
                () => DataRace.Test_ThreadStatic_ReferenceType = new object(),
                () => DataRace.Test_ThreadStatic_ReferenceType = new object());
        }

        public static void Test_NoDataRace_ThreadStatic_ValueType()
        {
            DataRace.Test_ThreadStatic_ValueType = 0;
            RunConcurrently(
                () => DataRace.Test_ThreadStatic_ValueType = 123,
                () => DataRace.Test_ThreadStatic_ValueType = 321);
        }

        public static void Test_NoDataRace_ThreadStatic_ReadWrite()
        {
            DataRace.Test_ThreadStatic_ValueType = 0;
            RunConcurrently(
                () => _ = DataRace.Test_ThreadStatic_ValueType,
                () => DataRace.Test_ThreadStatic_ValueType = 123);
        }

        public static void Test_NoDataRace_VolatileField_Static_ReadWriteNoRace()
        {
            DataRace.Test_Volatile_ValueType_Static = 0;
            RunConcurrently(
                () => _ = DataRace.Test_Volatile_ValueType_Static,
                () => DataRace.Test_Volatile_ValueType_Static = 123);
        }
        
        public static void Test_NoDataRace_VolatileField_Instance_ReadWriteNoRace()
        {
            var dataRace = new DataRace();
            RunConcurrently(
                () => _ = dataRace.Test_Volatile_ValueType_Instance,
                () => dataRace.Test_Volatile_ValueType_Instance = 123);
        }
        
        public static void Test_NoDataRace_VolatileExplicitAccess_Static_ReadWriteNoRace()
        {
            DataRace.Test_Volatile_ValueType_Static = 0;
            RunConcurrently(
                () => Volatile.Read(ref DataRace.Test_DataRace_ValueType_Static),
                () => Volatile.Write(ref DataRace.Test_DataRace_ValueType_Static, 123));
        }
        
        public static void Test_NoDataRace_VolatileExplicitAccess_Instance_ReadWriteNoRace()
        {
            var dataRace = new DataRace();
            RunConcurrently(
                () => Volatile.Read(ref dataRace.Test_DataRace_ValueType_InstanceField), 
                () => Volatile.Write(ref dataRace.Test_DataRace_ValueType_InstanceField, 123));
        }

        public static void Test_NoDataRace_InterlockedFlag_PublishThenRead()
        {
            DataRace.Test_DataRace_ValueType_Static = 0;
            DataRace.Test_Atomic_ValueType_Static = 0;
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    Interlocked.Exchange(ref DataRace.Test_Atomic_ValueType_Static, 1);
                },
                () =>
                {
                    AcquireInterlockedFlag();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_DataRace_InterlockedFlag_WriteAfterPublish()
        {
            DataRace.Test_DataRace_ValueType_Static = 0;
            DataRace.Test_Atomic_ValueType_Static = 0;
            RunConcurrently(
                () =>
                {
                    Interlocked.Exchange(ref DataRace.Test_Atomic_ValueType_Static, 1);
                    DataRace.Test_DataRace_ValueType_Static = 42;
                },
                () =>
                {
                    AcquireInterlockedFlag();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_NoDataRace_InterlockedCounter_ConcurrentIncrement()
        {
            DataRace.Test_Atomic_ValueType_Static = 0;
            RunConcurrently(
                () => Interlocked.Increment(ref DataRace.Test_Atomic_ValueType_Static),
                () => Interlocked.Increment(ref DataRace.Test_Atomic_ValueType_Static));
        }

        public static void Test_NoDataRace_InterlockedReferenceFlag_PublishThenRead()
        {
            DataRace.Test_DataRace_ValueType_Static = 0;
            DataRace.Test_Atomic_ReferenceType_Static = null;
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    Interlocked.Exchange(ref DataRace.Test_Atomic_ReferenceType_Static, "published");
                },
                () =>
                {
                    var spinner = new SpinWait();
                    while (Interlocked.CompareExchange(ref DataRace.Test_Atomic_ReferenceType_Static, null, null) is null)
                        spinner.SpinOnce();

                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_NoDataRace_InterlockedFlag_Instance_PublishThenRead()
        {
            var instance = new DataRace();
            RunConcurrently(
                () => PublishThroughInterlockedFlag(instance),
                () => ConsumeAfterInterlockedFlag(instance));
        }

        public static void Test_DataRace_InterlockedFlag_Instance_WriteAfterPublish()
        {
            var instance = new DataRace();
            RunConcurrently(
                () => PublishThenWriteThroughInterlockedFlag(instance),
                () => ConsumeAfterInterlockedFlag(instance));
        }

        public static void Test_NoDataRace_InterlockedCounter_Instance_ConcurrentIncrement()
        {
            var instance = new DataRace();
            RunConcurrently(
                () => Interlocked.Increment(ref instance.Test_Atomic_ValueType_Instance),
                () => Interlocked.Increment(ref instance.Test_Atomic_ValueType_Instance));
        }

        private static void PublishThroughInterlockedFlag(DataRace instance)
        {
            instance.Test_DataRace_ValueType_InstanceField = 42;
            Interlocked.Exchange(ref instance.Test_Atomic_ValueType_Instance, 1);
        }

        private static void PublishThenWriteThroughInterlockedFlag(DataRace instance)
        {
            Interlocked.Exchange(ref instance.Test_Atomic_ValueType_Instance, 1);
            instance.Test_DataRace_ValueType_InstanceField = 42;
        }

        private static void ConsumeAfterInterlockedFlag(DataRace instance)
        {
            var spinner = new SpinWait();
            while (Interlocked.CompareExchange(ref instance.Test_Atomic_ValueType_Instance, 0, 0) == 0)
                spinner.SpinOnce();

            _ = instance.Test_DataRace_ValueType_InstanceField;
        }

        private static void AcquireInterlockedFlag()
        {
            var spinner = new SpinWait();
            while (Interlocked.CompareExchange(ref DataRace.Test_Atomic_ValueType_Static, 0, 0) == 0)
                spinner.SpinOnce();
        }

        public static void Test_NoDataRace_VolatilePingPong_OrdersPlainFieldAccesses()
        {
            const int volatilePingPongRounds = 1000;
            DataRace.Test_DataRace_ValueType_Static = 0;
            DataRace.Test_Volatile_ValueType_Static = 0;
            DataRace.Test_Volatile_ValueType_Static_Back = 0;
            RunConcurrently(
                () =>
                {
                    for (var round = 1; round <= volatilePingPongRounds; round++)
                    {
                        DataRace.Test_DataRace_ValueType_Static = round;
                        DataRace.Test_Volatile_ValueType_Static = round;

                        var spinner = new SpinWait();
                        while (DataRace.Test_Volatile_ValueType_Static_Back < round)
                            spinner.SpinOnce();
                    }
                },
                () =>
                {
                    for (var round = 1; round <= volatilePingPongRounds; round++)
                    {
                        var spinner = new SpinWait();
                        while (DataRace.Test_Volatile_ValueType_Static < round)
                            spinner.SpinOnce();

                        _ = DataRace.Test_DataRace_ValueType_Static;
                        DataRace.Test_Volatile_ValueType_Static_Back = round;
                    }
                });
        }

        public static void Test_NoDataRace_Task_WriteInsideTask_ReadAfterTaskJoin()
        {
            Task.Run(() => { DataRace.Test_DataRace_ValueType_Static = 42; }).Wait();
            _ = DataRace.Test_DataRace_ValueType_Static;
        }

        public static void Test_NoDataRace_Task_SequentialTasks_WriteRead()
        {
            DataRace.Test_DataRace_ValueType_Static = 0;
            Task.Run(() => { DataRace.Test_DataRace_ValueType_Static = 42; }).Wait();
            Task.Run(() => { _ = DataRace.Test_DataRace_ValueType_Static; }).Wait();
        }

        public static void Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterWait()
        {
            var task = Task.Run(() =>
            {
                DataRace.Test_DataRace_ValueType_Static = 42;
                throw new InvalidOperationException();
            });

            // Join an already completed task, so the wait does not block on a modeled primitive
            while (!task.IsCompleted)
                Thread.Sleep(1);

            try { task.Wait(); }
            catch (AggregateException) { }
            _ = DataRace.Test_DataRace_ValueType_Static;
        }

        public static void Test_NoDataRace_Task_WriteInsideFaultedTask_ReadAfterGetResult()
        {
            var task = Task.Run(() =>
            {
                DataRace.Test_DataRace_ValueType_Static = 42;
                throw new InvalidOperationException();
            });

            // Join an already completed task, so the wait does not block on a modeled primitive
            while (!task.IsCompleted)
                Thread.Sleep(1);

            try { task.GetAwaiter().GetResult(); }
            catch (InvalidOperationException) { }
            _ = DataRace.Test_DataRace_ValueType_Static;
        }

        public static void Test_NoDataRace_Thread_WriteInsideThread_ReadAfterJoinWithTimeout()
        {
            var thread = new Thread(() => { DataRace.Test_DataRace_ValueType_Static = 42; });
            thread.Start();
            if (!thread.Join(WaitTimeout))
                throw new TimeoutException("The thread did not finish.");
            _ = DataRace.Test_DataRace_ValueType_Static;
        }

        public static void Test_DataRace_Task_WriteInsideTask_ReadAfterTimedOutWait()
        {
            using var release = new ManualResetEventSlim();
            var task = Task.Run(() =>
            {
                DataRace.Test_DataRace_ValueType_Static = 42;
                release.Wait();
            });

            // The task is still blocked, so the wait times out and must not order its write before the read
            task.Wait(millisecondsTimeout: 500);
            _ = DataRace.Test_DataRace_ValueType_Static;
            release.Set();
            task.Wait();
        }

        public static void Test_DataRace_Thread_WriteInsideThread_ReadAfterTimedOutJoin()
        {
            using var release = new ManualResetEventSlim();
            var thread = new Thread(() =>
            {
                DataRace.Test_DataRace_ValueType_Static = 42;
                release.Wait();
            });
            thread.Start();

            // The thread is still blocked, so the join times out and must not order its write before the read
            thread.Join(millisecondsTimeout: 500);
            _ = DataRace.Test_DataRace_ValueType_Static;
            release.Set();
            thread.Join();
        }
        public static void Test_AsyncMethodBuilder_SuspendResume1()
        {
            var gate = new TaskCompletionSource<bool>();
            var task = SuspendOnceAsync(gate.Task);

            var resumingThread = new Thread(() => gate.SetResult(true));
            resumingThread.Start();
            resumingThread.Join();
            task.Wait();
        }

        private static async Task SuspendOnceAsync(Task gate)
        {
            await gate.ConfigureAwait(false);
        }

        public static void Test_NoDataRace_AsyncContinuation_WriteBeforeAwait_ReadAfterResume()
        {
            WarmUpThreadPool();

            Task.Run(() =>
            {
                DataRace.Test_AsyncContinuation_ValueType_Static = 42;
                ReadAfterResumeAsync().Wait();
            }).Wait();
        }

        private static void WarmUpThreadPool()
        {
            const int workers = 8;
            using var barrier = new Barrier(workers + 1);
            var tasks = new Task[workers];
            for (var i = 0; i < workers; i++)
                tasks[i] = Task.Run(() => barrier.SignalAndWait());

            barrier.SignalAndWait();
            Task.WaitAll(tasks);
        }

        private static async Task ReadAfterResumeAsync()
        {
            await Task.Delay(50).ConfigureAwait(false);
            _ = DataRace.Test_AsyncContinuation_ValueType_Static;
        }
        
        public static void Test_NoDataRace_TaskContinuation_WriteBeforeContinueWith_ReadInContinuation()
        {
            WarmUpThreadPool();

            var antecedent = Task.Run(() => Thread.Sleep(200));
            DataRace.Test_TaskContinuation_ValueType_Static = 42;
            var continuation = antecedent.ContinueWith(t => { _ = DataRace.Test_TaskContinuation_ValueType_Static; });
            continuation.Wait();
        }

        public static void Test_DataRace_TaskContinuation_WriteAfterContinueWith_ReadInContinuation()
        {
            WarmUpThreadPool();

            var antecedent = Task.Run(() => Thread.Sleep(50));
            var continuation = antecedent.ContinueWith(t => { _ = DataRace.Test_TaskContinuation_ValueType_Static; });
            DataRace.Test_TaskContinuation_ValueType_Static = 7;
            continuation.Wait();
        }

        public static void Test_NoDataRace_AsyncContinuation_Instance_InitializeThenResume()
        {
            WarmUpThreadPool();

            var execution = new AsyncExecution();
            Task.Run(() =>
            {
                execution.Initialize(attemptNumber: 42, activeContext: new object());
                execution.ExecutionTask!.Wait();
            }).Wait();
        }

        public static void Test_NoDataRace_AsyncContinuation_WriteAfterResume_ReadAfterJoin()
        {
            WarmUpThreadPool();

            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var task = WriteAfterResumeAsync(gate.Task);
            gate.SetResult(true);
            task.Wait();
            _ = DataRace.Test_AsyncContinuation_ValueType_Static;
        }

        private static async Task WriteAfterResumeAsync(Task gate)
        {
            await gate.ConfigureAwait(false);
            DataRace.Test_AsyncContinuation_ValueType_Static = 42;
        }

        public static void Test_DataRace_AsyncContinuation_ConcurrentResumes_WriteWriteRace()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var bothResumed = new Barrier(participantCount: 2);
            var first = WriteAfterResumeAsync(gate.Task, bothResumed, 1);
            var second = WriteAfterResumeAsync(gate.Task, bothResumed, 2);
            gate.SetResult(true);
            Task.WaitAll(first, second);
        }

        private static async Task WriteAfterResumeAsync(Task gate, Barrier bothResumed, int value)
        {
            await gate.ConfigureAwait(false);
            bothResumed.SignalAndWait(WaitTimeout);
            DataRace.Test_DataRace_ValueType_Static = value;
        }

        public static void Test_TaskCompletionSource_TrySetResult()
        {
            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            source.SetResult(true);
            source.Task.Wait();
        }

        public static void Test_TaskCompletionSource_TrySetResultNonGeneric()
        {
            var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            source.SetResult();
            source.Task.Wait();
        }

        public static void Test_TaskCompletionSource_TrySetException()
        {
            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            source.SetException(new InvalidOperationException());
            AwaitFaultedTask(source.Task);
        }

        public static void Test_TaskCompletionSource_TrySetCanceled()
        {
            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            source.SetCanceled();
            AwaitFaultedTask(source.Task);
        }

        private static void AwaitFaultedTask(Task task)
        {
            try
            {
                task.Wait();
            }
            catch (AggregateException)
            {
            
            }
        }

        public static void Test_NoDataRace_TaskCompletionSource_WriteThenSetResult_ReadAfterAwait()
        {
            WarmUpThreadPool();

            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var reader = ReadAfterCompletionAsync(source.Task);

            Task.Run(() =>
            {
                DataRace.Test_TaskCompletionSource_ValueType_Static = 42;
                source.SetResult(true);
            }).Wait();

            reader.Wait();
        }

        private static async Task ReadAfterCompletionAsync(Task gate)
        {
            await gate.ConfigureAwait(false);
            _ = DataRace.Test_TaskCompletionSource_ValueType_Static;
        }

        public static void Test_DataRace_TaskCompletionSource_PostCompletionWrite()
        {
            WarmUpThreadPool();

            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var bothReady = new Barrier(participantCount: 2);
            var continuation = WriteAfterCompletionAsync(source.Task, bothReady, 1);

            source.SetResult(true);
            bothReady.SignalAndWait(WaitTimeout);
            DataRace.Test_TaskCompletionSource_ValueType_Static = 2;

            continuation.Wait();
        }

        private static async Task WriteAfterCompletionAsync(Task gate, Barrier bothReady, int value)
        {
            await gate.ConfigureAwait(false);
            bothReady.SignalAndWait(WaitTimeout);
            DataRace.Test_TaskCompletionSource_ValueType_Static = value;
        }

        public static void Test_DataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_WriteAfterWait()
        {
            using var semaphore = new SemaphoreSlim(0);
            var pending = semaphore.WaitAsync();
            var waiter = new Thread(() =>
            {
                // An async waiter is queued, so this wait goes through WaitAsync and GetResult internally
                semaphore.Wait();
                DataRace.Test_DataRace_ValueType_Static = 42;
            });
            waiter.Start();

            // Gives the waiter time to block before the permits are released
            Thread.Sleep(500);
            semaphore.Release(2);
            pending.Wait();
            _ = DataRace.Test_DataRace_ValueType_Static;
            waiter.Join();
        }

        public static void Test_NoDataRace_SemaphoreSlim_SyncWaitBehindAsyncWaiter_ReadsAfterRelease()
        {
            using var semaphore = new SemaphoreSlim(0);
            var pending = semaphore.WaitAsync();
            var waiter = new Thread(() =>
            {
                semaphore.Wait();
                _ = DataRace.Test_DataRace_ValueType_Static;
            });
            var releaser = new Thread(() =>
            {
                DataRace.Test_DataRace_ValueType_Static = 42;
                semaphore.Release(2);
            });
            waiter.Start();

            // The waiter blocks behind the async waiter, then takes its permit before the async waiter is joined
            Thread.Sleep(500);
            releaser.Start();
            Thread.Sleep(500);
            pending.Wait();
            _ = DataRace.Test_DataRace_ValueType_Static;
            waiter.Join();
            releaser.Join();
        }

        public static void Test_MutexMethods_WaitOneRelease1()
        {
            using var mutex = new Mutex();
            mutex.WaitOne();
            mutex.ReleaseMutex();
        }

        public static void Test_MutexMethods_WaitOneRelease2()
        {
            using var mutex = new Mutex(initiallyOwned: false);
            if (mutex.WaitOne(millisecondsTimeout: Timeout.Infinite))
                mutex.ReleaseMutex();
        }

        public static void Test_SemaphoreMethods_WaitOneRelease1()
        {
            using var semaphore = new Semaphore(1, 1);
            semaphore.WaitOne();
            semaphore.Release();
        }

        public static void Test_SemaphoreMethods_WaitOneRelease2()
        {
            using var semaphore = new Semaphore(1, 1);
            if (semaphore.WaitOne(timeout: TimeSpan.FromMilliseconds(Timeout.Infinite)))
                semaphore.Release(releaseCount: 1);
        }

        public static void Test_EventWaitHandleMethods_AutoReset_SetWaitOne()
        {
            using var autoResetEvent = new AutoResetEvent(initialState: false);
            autoResetEvent.Set();
            autoResetEvent.WaitOne();
        }

        public static void Test_EventWaitHandleMethods_ManualReset_SetWaitOne()
        {
            using var manualResetEvent = new ManualResetEvent(initialState: false);
            manualResetEvent.Set();
            manualResetEvent.WaitOne();
        }

        public static void Test_SignalAndWaitMethods_Events()
        {
            using var toSignal = new ManualResetEvent(initialState: false);
            using var toWaitOn = new ManualResetEvent(initialState: true);
            WaitHandle.SignalAndWait(toSignal, toWaitOn);
        }

        public static void Test_SignalAndWaitMethods_MutexSignal()
        {
            using var mutex = new Mutex();
            using var toWaitOn = new ManualResetEvent(initialState: true);
            mutex.WaitOne();
            WaitHandle.SignalAndWait(mutex, toWaitOn);
        }

        public static void Test_AbandonedMutexExceptionMethods_Construct()
        {
            using var mutex = new Mutex();
            _ = new AbandonedMutexException();
            _ = new AbandonedMutexException(location: 0, handle: mutex);
            mutex.WaitOne();
            mutex.ReleaseMutex();
        }

        public static void Test_WaitMultipleMethods_WaitAll()
        {
            using var first = new ManualResetEvent(initialState: true);
            using var second = new ManualResetEvent(initialState: true);
            WaitHandle.WaitAll([first, second]);
        }

        public static void Test_WaitMultipleMethods_WaitAny()
        {
            using var neverSignaled = new ManualResetEvent(initialState: false);
            using var signaled = new ManualResetEvent(initialState: true);
            WaitHandle.WaitAny([neverSignaled, signaled]);
        }

        public static void Test_EventWaitHandleMethods_ManualReset_SetResetSet()
        {
            using var manualResetEvent = new ManualResetEvent(initialState: false);
            manualResetEvent.Set();
            manualResetEvent.Reset();
            manualResetEvent.Set();
            manualResetEvent.WaitOne();
        }

        public static void Test_LazyMethods_ValueConstructor()
        {
            var lazy = new Lazy<object>(new object());
            _ = lazy.Value;
        }

        private const int PublicationSpinLimit = 2000;

        public static void Test_NoDataRace_ConcurrentDictionaryLockFreeReaderObservesPublication()
        {
            var dictionary = new ConcurrentDictionary<int, DataRace>();
            var published = new DataRace();
            RunConcurrently(
                () =>
                {
                    published.Test_DataRace_ValueType_InstanceField = 42;
                    dictionary.TryAdd(1, published);
                },
                () =>
                {
                    DataRace? observed = null;
                    for (var i = 0; i < PublicationSpinLimit && observed is null; i++)
                    {
                        if (!dictionary.TryGetValue(1, out observed))
                            Thread.Sleep(1);
                    }

                    if (observed is null)
                        throw new TimeoutException("Publisher never made the value visible to the lock-free reader.");

                    _ = observed.Test_DataRace_ValueType_InstanceField;
                });
        }

        public static void Test_NoDataRace_LazyLockFreeReaderObservesPublication()
        {
            var published = new DataRace();
            var lazy = new Lazy<DataRace>(() => published);
            RunConcurrently(
                () =>
                {
                    published.Test_DataRace_ValueType_InstanceField = 42;
                    _ = lazy.Value;
                },
                () =>
                {
                    for (var i = 0; i < PublicationSpinLimit && !lazy.IsValueCreated; i++)
                        Thread.Sleep(1);

                    if (!lazy.IsValueCreated)
                        throw new TimeoutException("Publisher never materialized the lazy value.");

                    var observed = lazy.Value;
                    _ = observed.Test_DataRace_ValueType_InstanceField;
                });
        }

        private static T Identity<T>(T value) => value;
        
        public static void Test_DataRace_WriteValueFromGenericMethodCall()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            RunConcurrently(
                () => instance.Test_DataRace_ReferenceType_InstanceField = Identity(new object()),
                () => _ = instance.Test_DataRace_ReferenceType_InstanceField);
        }

        private sealed class GenericBox<T>
        {
            public T Value = default!;

            public T Get() => Value;
        }
        
        public static void Test_DataRace_ReadValueThroughGenericField()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            var box = new GenericBox<DataRace> { Value = instance };
            RunConcurrently(
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object(),
                () => _ = box.Value.Test_DataRace_ReferenceType_InstanceField);
        }
        
        public static void Test_DataRace_ReadValueThroughGenericReturn()
        {
            var instance = new DataRace { Test_DataRace_ReferenceType_InstanceField = new object() };
            var box = new GenericBox<DataRace> { Value = instance };
            RunConcurrently(
                () => instance.Test_DataRace_ReferenceType_InstanceField = new object(),
                () => _ = box.Get().Test_DataRace_ReferenceType_InstanceField);
        }

        public static void Test_ConcurrentDictionaryMethods_Store()
        {
            var dictionary = new ConcurrentDictionary<int, object>();
            // Each of these publishes a value through a distinct store-shaped hook
            dictionary.TryAdd(1, new object());
            dictionary[2] = new object();
            dictionary.TryUpdate(2, new object(), dictionary[2]);
        }

        public static void Test_ConcurrentDictionaryMethods_LoadByRef()
        {
            var dictionary = new ConcurrentDictionary<int, object>();
            dictionary[1] = new object();
            // Both observe the value through an out parameter rather than a return value
            dictionary.TryGetValue(1, out _);
            dictionary.TryRemove(1, out _);
        }

        public static void Test_ConcurrentDictionaryMethods_AddOrUpdate()
        {
            var dictionary = new ConcurrentDictionary<int, object>();
            // The first round adds the values, the second one replaces them
            for (var round = 0; round < 2; round++)
            {
                _ = dictionary.AddOrUpdate(1, new object(), (_, _) => new object());
                _ = dictionary.AddOrUpdate(2, _ => new object(), (_, _) => new object());
                _ = dictionary.AddOrUpdate(3, (_, argument) => argument, (_, _, argument) => argument, new object());
            }
        }

        public static void Test_ConcurrentDictionaryMethods_GetOrAdd()
        {
            var dictionary = new ConcurrentDictionary<int, object>();
            _ = dictionary.GetOrAdd(1, new object());
            _ = dictionary.GetOrAdd(2, _ => new object());
            _ = dictionary.GetOrAdd(3, (_, argument) => argument, new object());
        }

        public static void Test_NoDataRace_GenericType_Static_DifferentInstantiations_WriteWrite_NoRace()
        {
            var task1 = Task.Run(() => { GenericStaticField<int>.Value = 42; });
            var task2 = Task.Run(() => { GenericStaticField<string>.Value = "hello"; });
            Task.WaitAll(task1, task2);
        }

        public static void Test_NoDataRace_GenericType_StaticInitializer_DifferentInstantiations_WriteWrite_NoRace()
        {
            var task1 = Task.Run(() => { _ = GenericTypeWithStaticInitializer<int>.Values.Count; });
            var task2 = Task.Run(() => { _ = GenericTypeWithStaticInitializer<string>.Values.Count; });
            Task.WaitAll(task1, task2);
        }

        public static void Test_NoDataRace_SemaphoreSlim_ProtectedWriteRead()
        {
            var sem = new SemaphoreSlim(1, 1);
            var task1 = Task.Run(() =>
            {
                sem.Wait();
                DataRace.Test_DataRace_ValueType_Static = 42;
                sem.Release();
            });
            var task2 = Task.Run(() =>
            {
                sem.Wait();
                _ = DataRace.Test_DataRace_ValueType_Static;
                sem.Release();
            });
            Task.WaitAll(task1, task2);
        }

        public static void Test_NoDataRace_SemaphoreSlimAsync_ProtectedWriteRead()
        {
            var sem = new SemaphoreSlim(1, 1);
            var task1 = Task.Run(async () =>
            {
                await sem.WaitAsync();
                DataRace.Test_DataRace_ValueType_Static = 42;
                sem.Release();
            });
            var task2 = Task.Run(async () =>
            {
                await sem.WaitAsync();
                _ = DataRace.Test_DataRace_ValueType_Static;
                sem.Release();
            });
            Task.WaitAll(task1, task2);
        }

        public static void Test_NoDataRace_SemaphoreSlimAsync_HighContention_WriteRead()
        {
            const int iterations = 5000;
            var semaphore = new SemaphoreSlim(1, 1);
            RunConcurrently(
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        semaphore.WaitAsync().GetAwaiter().GetResult();
                        DataRace.Test_DataRace_ValueType_Static = i;
                        semaphore.Release();
                    }
                },
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        semaphore.WaitAsync().GetAwaiter().GetResult();
                        _ = DataRace.Test_DataRace_ValueType_Static;
                        semaphore.Release();
                    }
                });
        }

        public static void Test_NoDataRace_SemaphoreSlimAsync_WithCancellationToken_ProtectedWriteRead()
        {
            var sem = new SemaphoreSlim(1, 1);
            using var cts = new CancellationTokenSource();
            var task1 = Task.Run(async () =>
            {
                await sem.WaitAsync(cts.Token);
                DataRace.Test_DataRace_ValueType_Static = 42;
                sem.Release();
            });
            var task2 = Task.Run(async () =>
            {
                await sem.WaitAsync(cts.Token);
                _ = DataRace.Test_DataRace_ValueType_Static;
                sem.Release();
            });
            Task.WaitAll(task1, task2);
        }

        public static void Test_NoDataRace_SemaphoreSlimAsync_WithTimeout_ProtectedWriteRead()
        {
            var sem = new SemaphoreSlim(1, 1);
            var task1 = Task.Run(async () =>
            {
                if (await sem.WaitAsync(Timeout.Infinite))
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    sem.Release();
                }
            });
            var task2 = Task.Run(async () =>
            {
                if (await sem.WaitAsync(Timeout.Infinite))
                {
                    _ = DataRace.Test_DataRace_ValueType_Static;
                    sem.Release();
                }
            });
            Task.WaitAll(task1, task2);
        }

        public static void Test_NoDataRace_SemaphoreSlimAsync_CanceledWait_NoSharedAccess()
        {
            var sem = new SemaphoreSlim(0, 1);
            using var cts = new CancellationTokenSource();
            var task = Task.Run(async () =>
            {
                try
                {
                    await sem.WaitAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    // expected
                }
            });
            cts.Cancel();
            task.Wait();
        }

        public static void Test_NoDataRace_SemaphoreSlimAsync_TimeoutExpires_NoSharedAccess()
        {
            var sem = new SemaphoreSlim(0, 1);
            var acquired = sem.WaitAsync(millisecondsTimeout: 50).GetAwaiter().GetResult();
            if (acquired)
                sem.Release();
        }

        public static void Test_DataRace_SemaphoreSlim_MaximalInitialCount_WriteReadRace()
        {
            // Initial permits carry no happens-before, so the semaphore does not order the accesses
            var sem = new SemaphoreSlim(int.MaxValue, int.MaxValue);
            using var bothAcquired = new Barrier(participantCount: 2);
            RunConcurrently(
                () =>
                {
                    sem.Wait();
                    bothAcquired.SignalAndWait(WaitTimeout);
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    sem.Release();
                },
                () =>
                {
                    sem.Wait();
                    bothAcquired.SignalAndWait(WaitTimeout);
                    _ = DataRace.Test_DataRace_ValueType_Static;
                    sem.Release();
                });
        }

        public static void Test_NoDataRace_Monitor_HighContention_WriteRead()
        {
            const int iterations = 5000;
            var lockObj = new object();
            RunConcurrently(
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        lock (lockObj)
                            DataRace.Test_DataRace_ValueType_Static = i;
                    }
                },
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        lock (lockObj)
                            _ = DataRace.Test_DataRace_ValueType_Static;
                    }
                });
        }

        public static void Test_NoDataRace_Semaphore_HighContention_WriteRead()
        {
            const int iterations = 5000;
            var semaphore = new SemaphoreSlim(1, 1);
            RunConcurrently(
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        semaphore.Wait();
                        DataRace.Test_DataRace_ValueType_Static = i;
                        semaphore.Release();
                    }
                },
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        semaphore.Wait();
                        _ = DataRace.Test_DataRace_ValueType_Static;
                        semaphore.Release();
                    }
                });
        }

        public static void Test_NoDataRace_Semaphore_BatchRelease_WriteRead()
        {
            const int permits = 4;
            var semaphore = new SemaphoreSlim(0, permits);
            semaphore.Release(permits);
            for (var i = 0; i < permits; i++)
                semaphore.Wait();
        }

        public static void Test_NoDataRace_Mutex_ProtectedWriteRead()
        {
            using var mutex = new Mutex();
            RunConcurrently(
                () =>
                {
                    mutex.WaitOne();
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    mutex.ReleaseMutex();
                },
                () =>
                {
                    mutex.WaitOne();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                    mutex.ReleaseMutex();
                });
        }

        public static void Test_NoDataRace_Mutex_HighContention_WriteRead()
        {
            const int iterations = 1000;
            using var mutex = new Mutex();
            RunConcurrently(
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        mutex.WaitOne();
                        DataRace.Test_DataRace_ValueType_Static = i;
                        mutex.ReleaseMutex();
                    }
                },
                () =>
                {
                    for (var i = 0; i < iterations; i++)
                    {
                        mutex.WaitOne();
                        _ = DataRace.Test_DataRace_ValueType_Static;
                        mutex.ReleaseMutex();
                    }
                });
        }

        public static void Test_NoDataRace_KernelSemaphore_ProtectedWriteRead()
        {
            using var semaphore = new Semaphore(initialCount: 1, maximumCount: 1);
            RunConcurrently(
                () =>
                {
                    semaphore.WaitOne();
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    semaphore.Release();
                },
                () =>
                {
                    semaphore.WaitOne();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                    semaphore.Release();
                });
        }

        public static void Test_NoDataRace_AutoResetEvent_WriteThenSet_WaitThenRead()
        {
            using var autoResetEvent = new AutoResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    autoResetEvent.Set();
                },
                () =>
                {
                    autoResetEvent.WaitOne();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_NoDataRace_ManualResetEvent_PublishThenRead()
        {
            using var manualResetEvent = new ManualResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    manualResetEvent.Set();
                },
                () =>
                {
                    manualResetEvent.WaitOne();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_DataRace_ManualResetEvent_SetBeforeWrite_WriteReadRace()
        {
            // The signal is published before the write, so the wait provides no ordering for it
            using var manualResetEvent = new ManualResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    manualResetEvent.Set();
                    DataRace.Test_DataRace_ValueType_Static = 42;
                },
                () =>
                {
                    manualResetEvent.WaitOne();
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_NoDataRace_SignalAndWait_PingPong()
        {
            using var requestReady = new AutoResetEvent(initialState: false);
            using var responseReady = new AutoResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    WaitHandle.SignalAndWait(requestReady, responseReady);
                    _ = DataRace.Test_DataRace_ValueType_Static;
                },
                () =>
                {
                    requestReady.WaitOne();
                    DataRace.Test_DataRace_ValueType_Static = 43;
                    responseReady.Set();
                });
        }

        public static void Test_NoDataRace_WaitAll_TwoEvents_JoinsBothPublishers()
        {
            using var firstPublished = new ManualResetEvent(initialState: false);
            using var secondPublished = new ManualResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    firstPublished.Set();
                },
                () =>
                {
                    DataRace.Test_DataRace_ReferenceType_Static = new object();
                    secondPublished.Set();
                },
                () =>
                {
                    WaitHandle.WaitAll([firstPublished, secondPublished]);
                    _ = DataRace.Test_DataRace_ValueType_Static;
                    _ = DataRace.Test_DataRace_ReferenceType_Static;
                });
        }

        public static void Test_NoDataRace_WaitAny_WinnerOrdersAccess()
        {
            using var neverSignaled = new ManualResetEvent(initialState: false);
            using var published = new AutoResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    published.Set();
                },
                () =>
                {
                    WaitHandle.WaitAny([neverSignaled, published]);
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_DataRace_WaitAny_LoserNotOrdered()
        {
            using var alreadySignaled = new ManualResetEvent(initialState: true);
            using var loser = new ManualResetEvent(initialState: false);
            RunConcurrently(
                () =>
                {
                    DataRace.Test_DataRace_ValueType_Static = 42;
                    loser.Set();
                },
                () =>
                {
                    WaitHandle.WaitAny([alreadySignaled, loser]);
                    _ = DataRace.Test_DataRace_ValueType_Static;
                });
        }

        public static void Test_NoDataRace_WaitAny_AbandonedMutex_WaiterStillOrdered()
        {
            using var mutex = new Mutex();
            using var ownerAcquired = new ManualResetEvent(initialState: false);
            using var neverSignaled = new ManualResetEvent(initialState: false);
            var owner = new Thread(() =>
            {
                mutex.WaitOne();
                ownerAcquired.Set();
                DataRace.Test_DataRace_ValueType_Static = 42;
            });
            var waiter = new Thread(() =>
            {
                ownerAcquired.WaitOne();
                try
                {
                    WaitHandle.WaitAny([neverSignaled, mutex]);
                }
                catch (AbandonedMutexException)
                {
                    // The abandoned mutex is acquired despite the exception
                }

                _ = DataRace.Test_DataRace_ValueType_Static;
                mutex.ReleaseMutex();
            });

            owner.Start();
            waiter.Start();
            owner.Join();
            waiter.Join();
        }

        public static void Test_NoDataRace_AbandonedMutex_WaiterStillOrdered()
        {
            using var mutex = new Mutex();
            using var ownerAcquired = new ManualResetEvent(initialState: false);
            var owner = new Thread(() =>
            {
                mutex.WaitOne();
                ownerAcquired.Set();
                DataRace.Test_DataRace_ValueType_Static = 42;
            });
            var waiter = new Thread(() =>
            {
                ownerAcquired.WaitOne();
                try
                {
                    mutex.WaitOne();
                }
                catch (AbandonedMutexException)
                {
                    // The mutex is acquired despite the exception
                }

                _ = DataRace.Test_DataRace_ValueType_Static;
                mutex.ReleaseMutex();
            });

            owner.Start();
            waiter.Start();
            owner.Join();
            waiter.Join();
        }

        public static void Test_NoDataRace_NestedLambda_CachedDelegate()
        {
            var offset = 1;
            Action sumWithOffset = () => _ = new[] { 1, 2, 3 }.Sum(x => x + offset);
            RunConcurrently(sumWithOffset, sumWithOffset);
        }

        public static void Test_DataRace_CapturedDelegate_WriteWriteRace()
        {
            Action? callback = null;
            RunConcurrently(
                () => callback = static () => { },
                () => callback = static () => { });
            callback?.Invoke();
        }

        public static void Test_SingleGarbageCollection_ObjectTracking_Simple()
        {
            // Generate garbage
            for (var i = 0; i < 1000; i++)
                new object();

            // Create tracked object
            var lockObj = new object();
            lock (lockObj)
            {
                // Create some more garbage
                new object();
                new object();
            }

            // Perform compacting GC (lockObj should be moved)
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();

            // Access the same object again
            lock (lockObj)
            {
                // Create some more garbage
                new object();
                new object();
            }
        }

        public static void Test_MultipleGarbageCollection_ObjectTracking_Simple()
        {
            // Generate garbage
            var garbage = new object();
            for (var i = 0; i < 1000; i++)
                new object();

            // Create tracked object
            var lockObj = new object();
            lock (lockObj)
            {
                // Create some more garbage
                new object();
                new object();
            }

            // Perform compacting GC (lockObj should be moved)
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();

            // Access the same object again
            lock (lockObj)
            {
                // Create some more garbage
                new object();
                new object();
            }

            // Generate garbage and release all
            for (var i = 0; i < 1000; i++)
                new object();
            garbage = null;

            // Perform another compacting GC (lockObj should be moved again)
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();

            // Access the same object again
            lock (lockObj)
            {
                // Create some more garbage
                new object();
                new object();
            }
        }

        public static void Test_SingleGarbageCollection_ObjectTracking_MovedLockedObject()
        {
            // Generate garbage
            for (var i = 0; i < 1000; i++)
                new object();

            // Create tracked object
            var lockObj = new object();
            lock (lockObj)
            {
                // Create some more garbage
                new object();
                new object();
            }

            bool lockTaken = false;
            Monitor.Enter(lockObj, ref lockTaken);

            // Perform compacting GC (lockObj should be moved)
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();

            if (lockTaken)
                Monitor.Exit(lockObj);

            // Create some more garbage
            new object();
            new object();
        }

        // Keep in sync with ObjectTrackingTests in SharpDetect.E2ETests
        private const int ShortLivedBoxRounds = 10;
        private const int ShortLivedBoxesPerRound = 500;

        private sealed class ShortLivedBox
        {
            public int Value;
        }

        public static void Test_GarbageCollection_ReleasesStateOfDeadObjects()
        {
            for (var round = 0; round < ShortLivedBoxRounds; round++)
            {
                for (var i = 0; i < ShortLivedBoxesPerRound; i++)
                    WriteShortLivedBox(i);

                GC.Collect(2, GCCollectionMode.Forced, true, true);
                GC.WaitForPendingFinalizers();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteShortLivedBox(int value) => new ShortLivedBox().Value = value;

        public static void Test_NonDisposedAnalysis_CustomDisposable_NonDisposed()
        {
            var disposable = new Disposables.CustomDisposable();
        }

        public static void Test_NonDisposedAnalysis_CustomDisposable_Disposed()
        {
            var disposable = new Disposables.CustomDisposable();
            disposable.Dispose();
        }
        
        public static void Test_MultiProcess_ChildExitsBeforeParent()
        {
            using var child = StartChildProcess(Environment.GetCommandLineArgs()[0], nameof(Test_MultiProcess_Child_LockAndExit));
            lock (new object()) { }
            WaitForChildProcess(child);
        }

        private static void RunChildProcess(string assemblyPath, string testName)
        {
            using var child = StartChildProcess(assemblyPath, testName);
            WaitForChildProcess(child);
        }

        private static System.Diagnostics.Process StartChildProcess(string assemblyPath, string testName)
        {
            return System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Environment.ProcessPath!,
                ArgumentList = { assemblyPath, testName },
                UseShellExecute = false
            })!;
        }

        private static void WaitForChildProcess(System.Diagnostics.Process child)
        {
            if (!child.WaitForExit(timeout: WaitTimeout))
                throw new TimeoutException("Timed out while waiting for child process to exit.");
        }
        
        public static void Test_MultiProcess_Child_LockAndExit()
        {
            lock (new object()) { }
        }

        public static void Test_Lifecycle_RunsUntilKilled()
        {
            Thread.Sleep(TimeSpan.FromMinutes(1));
        }

        public static void Test_Lifecycle_CreatesCompletionFile()
        {
            File.Create(Environment.GetEnvironmentVariable("SHARPDETECT_COMPLETION_FILE")!).Dispose();
        }

        public static void Test_Lifecycle_KillsItself()
        {
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        // Keep in sync with AnalysisLifecycleTests in SharpDetect.E2ETests
        private const string WaitingForInterruptThreadName = "WaitingForInterrupt";

        public static void Test_Lifecycle_StopsOnInterrupt()
        {
            using var interrupted = new ManualResetEventSlim();
            Console.CancelKeyPress += (_, args) =>
            {
                args.Cancel = true;
                interrupted.Set();
            };

            Thread.CurrentThread.Name = WaitingForInterruptThreadName;
            if (!interrupted.Wait(TimeSpan.FromMinutes(1)))
                System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        public static void Test_Lifecycle_ThrowsUnhandledException()
        {
            throw new InvalidProgramException("Simulate failed instrumentation");
        }
        
        private static void RunConcurrently(params Action[] actions)
        {
            using var start = new ManualResetEventSlim(initialState: false);
            using var ready = new CountdownEvent(initialCount: actions.Length);
            var exceptions = new Exception?[actions.Length];

            var threads = actions
                .Select((action, i) => new Thread(() =>
                {
                    var workerId = i + 1;
                    Thread.CurrentThread.Name = $"TEST_Thread{workerId}";
                    ready.Signal();
                    if (!start.Wait(WaitTimeout))
                    {
                        exceptions[i] = new TimeoutException($"Timed out while waiting to release worker thread {workerId}.");
                        return;
                    }

                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        exceptions[i] = ex;
                    }
                }))
                .ToArray();

            foreach (var t in threads)
                t.Start();

            if (!ready.Wait(WaitTimeout))
                throw new TimeoutException("Timed out while waiting for worker threads to become ready.");

            start.Set();

            foreach (var t in threads)
            {
                if (!t.Join(WaitTimeout))
                    throw new TimeoutException($"Timed out while waiting for thread '{t.Name}' to complete.");
            }
            
            var failures = exceptions.Where(e => e is not null)
                .Select(e => e!)
                .ToArray();
            
            if (failures.Length > 0)
                throw new AggregateException("One or more worker threads threw an exception.", failures);
        }
    }
}


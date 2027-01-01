// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Buffers;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.ObjectPool;
using SharpDetect.E2ETests.Subject.Helpers.DataRaces;

namespace SharpDetect.E2ETests.Subject;

public static partial class Program
{
    [GeneratedRegex("[0-9]+")]
    private static partial Regex Digits();

    public static void Test_NoDataRace_ThreadPool_PreferLocal()
    {
        var finished = new int[1];
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var instance = new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 };
            ThreadPool.QueueUserWorkItem(
                static state =>
                {
                    Consume(state.Instance.Test_DataRace_ValueType_InstanceProperty);
                    Volatile.Write(ref state.Finished[0], 1);
                },
                (Instance: instance, Finished: finished),
                preferLocal: true);

            // Keep this thread busy, so another one steals the item
            SpinUntilGateOpens(() => Volatile.Read(ref finished[0]) == 1);
        });
        SpinUntilGateOpens(() => Volatile.Read(ref finished[0]) == 1);
    }

    public static void Test_DataRace_ThreadPool_WriteAfterStartingLocalWork()
    {
        // A pool thread keeps the tasks it starts in a queue of its own, from which other threads steal
        var instance = new DataRace();
        var finished = Task.Run(() =>
        {
            const int tasksCount = 4;
            var started = new int[1];
            var tasks = new Task[tasksCount];
            for (var i = 0; i < tasksCount; i++)
            {
                instance.Test_DataRace_ValueType_InstanceProperty = i;
                tasks[i] = Task.Run(() =>
                {
                    Consume(instance.Test_DataRace_ValueType_InstanceProperty);
                    Volatile.Write(ref started[0], 1);
                });
            }

            // Keep this thread busy, so another one steals the first task
            SpinUntilGateOpens(() => Volatile.Read(ref started[0]) == 1);
            Task.WaitAll(tasks);
        });
        if (!finished.Wait(WaitTimeout))
            throw new TimeoutException("The tasks did not finish.");
    }

    public static void Test_NoDataRace_CancellationToken_WriteBeforeRegister()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Token.Register(() => { });
        var first = new DataRace();
        var second = new DataRace();
        RunSequentially(
            () => WriteThenReadWhenCanceled(first, cancellation.Token),
            () => WriteThenReadWhenCanceled(second, cancellation.Token),
            cancellation.Cancel);
    }

    public static void Test_NoDataRace_CancellationToken_CallbacksWithDistinctStates()
        => RegisterOnTwoThreadsThenCancel(new object(), new object());

    public static void Test_NoDataRace_CancellationToken_CallbacksWithSharedState()
    {
        var state = new object();
        RegisterOnTwoThreadsThenCancel(state, state);
    }

    public static void Test_NoDataRace_CancellationToken_CallbacksWithoutState()
        => RegisterOnTwoThreadsThenCancel(firstState: null, secondState: null);

    public static void Test_DataRace_CancellationToken_OtherCallbackWithSameState()
    {
        using var cancellation = new CancellationTokenSource();
        var state = new object();
        var instance = new DataRace();
        cancellation.Token.Register(() => { });
        RunSequentially(
            // Callbacks run from the newest, so the one of the writer must not come first
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                cancellation.Token.Register(_ => { }, state);
            },
            () => cancellation.Token.Register(_ => Consume(instance.Test_DataRace_ValueType_InstanceProperty), state),
            cancellation.Cancel);
    }

    private static void RegisterOnTwoThreadsThenCancel(object? firstState, object? secondState)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Token.Register(() => { });
        var first = new DataRace();
        var second = new DataRace();
        RunSequentially(
            () =>
            {
                first.Test_DataRace_ValueType_InstanceProperty = 1;
                cancellation.Token.Register(_ => Consume(first.Test_DataRace_ValueType_InstanceProperty), firstState);
            },
            () =>
            {
                second.Test_DataRace_ValueType_InstanceProperty = 1;
                cancellation.Token.Register(_ => Consume(second.Test_DataRace_ValueType_InstanceProperty), secondState);
            },
            cancellation.Cancel);
    }

    public static void Test_DataRace_CancellationToken_RegisteringThreadsStayUnordered()
    {
        using var cancellation = new CancellationTokenSource();
        var callback = () => { };
        cancellation.Token.Register(callback);
        var instance = new DataRace();
        RunSequentially(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                cancellation.Token.Register(callback);
            },
            () =>
            {
                cancellation.Token.Register(callback);
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_DataRace_CancellationToken_FirstRegisteringThreadsStayUnordered()
    {
        using var cancellation = new CancellationTokenSource();
        // Created here, because the first use of a lambda can initialize a type, which orders threads
        var callback = () => { };
        WriteAndReadAroundUseOfToken(() => cancellation.Token.Register(callback));
    }

    public static void Test_DataRace_CancellationToken_FirstLinkingThreadsStayUnordered()
    {
        using var cancellation = new CancellationTokenSource();
        WriteAndReadAroundUseOfToken(() => CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token).Dispose());
    }

    private static void WriteAndReadAroundUseOfToken(Action useToken)
    {
        var instance = new DataRace();
        RunSequentially(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                useToken();
            },
            () =>
            {
                useToken();
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_NoDataRace_CancellationToken_WriteBeforeFirstRegister()
    {
        using var cancellation = new CancellationTokenSource();
        var instance = new DataRace();
        RunSequentially(
            () => WriteThenReadWhenCanceled(instance, cancellation.Token),
            cancellation.Cancel);
    }

    public static void Test_NoDataRace_CancellationToken_DisposeWaitsForCallback()
    {
        using var cancellation = new CancellationTokenSource();
        var instance = new DataRace();
        var callbackStarted = new int[1];
        var disposeStarted = new int[1];
        var registration = cancellation.Token.Register(() =>
        {
            Volatile.Write(ref callbackStarted[0], 1);
            SpinUntilGateOpens(() => Volatile.Read(ref disposeStarted[0]) == 1);
            instance.Test_DataRace_ValueType_InstanceProperty = 1;
        });
        RunConcurrently(
            cancellation.Cancel,
            () =>
            {
                SpinUntilGateOpens(() => Volatile.Read(ref callbackStarted[0]) == 1);
                Volatile.Write(ref disposeStarted[0], 1);
                registration.Dispose();
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_NoDataRace_GeneratedRegex_SharedBetweenThreads()
    {
        var regex = Digits();
        RunSequentially(
            () => regex.IsMatch("abc 123"),
            () => regex.IsMatch("abc 456"));
    }

    public static void Test_DataRace_Regex_MatchingThreadsStayUnordered()
    {
        var regex = Digits();
        regex.IsMatch("abc 123");
        var instance = new DataRace();
        RunSequentially(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                regex.IsMatch("abc 456");
            },
            () =>
            {
                regex.IsMatch("abc 789");
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_DataRace_ArrayPool_RentingThreadsStayUnordered()
    {
        RentAndReturnTwoArrays();
        var instance = new DataRace();
        RunSequentially(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                RentAndReturnTwoArrays();
            },
            () =>
            {
                RentAndReturnTwoArrays();
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_DataRace_ArrayPool_CompetingThreadsStayUnordered()
    {
        const int iterations = 500;

        void RentAndReturnRepeatedly()
        {
            for (var i = 0; i < iterations; i++)
                RentAndReturnTwoArrays();
        }

        var instance = new DataRace();
        RunConcurrently(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                RentAndReturnRepeatedly();
            },
            () =>
            {
                RentAndReturnRepeatedly();
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            },
            RentAndReturnRepeatedly,
            RentAndReturnRepeatedly);
    }

    // A thread caches one array of each size, so the other one goes through the storage shared by all threads
    private static void RentAndReturnTwoArrays()
    {
        var first = ArrayPool<byte>.Shared.Rent(100);
        var second = ArrayPool<byte>.Shared.Rent(100);
        ArrayPool<byte>.Shared.Return(first);
        ArrayPool<byte>.Shared.Return(second);
    }

    public static void Test_NoDataRace_Lazy_ReadWhileOtherThreadCreatesValue()
    {
        var values = Enumerable.Range(0, 5000)
            .Select(_ => new Lazy<DataRace>(() => new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 }))
            .ToArray();

        void ReadAll()
        {
            foreach (var value in values)
                Consume(value.Value.Test_DataRace_ValueType_InstanceProperty);
        }

        RunConcurrently(ReadAll, ReadAll, ReadAll, ReadAll);
    }

    public static void Test_NoDataRace_BlockingCollection_ReadAfterCompleteAdding()
    {
        using var collection = new BlockingCollection<DataRace>();
        var instance = new DataRace();
        RunConcurrently(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                collection.CompleteAdding();
            },
            () =>
            {
                SpinUntilGateOpens(() => collection.IsAddingCompleted);
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_NoDataRace_ConcurrentDictionary_Enumeration()
    {
        var dictionary = new ConcurrentDictionary<int, DataRace>();
        RunSequentially(
            () => dictionary[1] = new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 },
            () =>
            {
                foreach (var pair in dictionary)
                    Consume(pair.Value.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_NoDataRace_ConcurrentStack_PushRangeThenPopRange()
    {
        var stack = new ConcurrentStack<DataRace>();
        RunSequentially(
            () => stack.PushRange([new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 }]),
            () =>
            {
                var popped = new DataRace[1];
                if (stack.TryPopRange(popped) != 1)
                    throw new InvalidOperationException("Nothing was pushed.");
                Consume(popped[0].Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_NoDataRace_ObjectPool_ReturnThenGet()
    {
        var pool = new DefaultObjectPool<DataRace>(new DefaultPooledObjectPolicy<DataRace>());
        RunSequentially(
            () => pool.Return(new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 }),
            () => Consume(pool.Get().Test_DataRace_ValueType_InstanceProperty));
    }

    public static void Test_NoDataRace_Task_WhenAny_AlreadyCompleted()
    {
        if (!ReadAfterWhenAnyAsync().Wait(WaitTimeout))
            throw new TimeoutException("The task did not finish.");
    }

    public static void Test_NoDataRace_Plinq_ReadResults()
    {
        var results = Enumerable.Range(0, 1000)
            .AsParallel()
            .WithDegreeOfParallelism(2)
            .Select(value => new DataRace { Test_DataRace_ValueType_InstanceProperty = value })
            .ToArray();

        foreach (var result in results)
            Consume(result.Test_DataRace_ValueType_InstanceProperty);
    }

    public static void Test_NoDataRace_Plinq_EnumerateResults()
    {
        var results = Enumerable.Range(0, 20_000)
            .AsParallel()
            .WithDegreeOfParallelism(4)
            .Select(value => new DataRace { Test_DataRace_ValueType_InstanceProperty = value });

        foreach (var result in results)
            Consume(result.Test_DataRace_ValueType_InstanceProperty);
    }

    public static void Test_NoDataRace_ReaderWriterLock_ProtectedWriteWrite()
    {
        var instance = new DataRace();
        var readerWriterLock = new ReaderWriterLock();

        void Increment()
        {
            readerWriterLock.AcquireWriterLock(WaitTimeout);
            instance.Test_DataRace_ValueType_InstanceProperty++;
            readerWriterLock.ReleaseWriterLock();
        }

        RunSequentially(Increment, Increment);
    }

    public static void Test_NoDataRace_SemaphoreSlim_ReadAfterCurrentCount()
    {
        using var semaphore = new SemaphoreSlim(initialCount: 0);
        var instance = new DataRace();
        RunConcurrently(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                semaphore.Release();
            },
            () =>
            {
                SpinUntilGateOpens(() => semaphore.CurrentCount == 1);
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_DataRace_Task_IdDoesNotOrderThreads()
    {
        var instance = new DataRace();
        var first = new Task(() => { });
        var second = new Task(() => { });
        RunSequentially(
            () =>
            {
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
                _ = first.Id;
            },
            () =>
            {
                _ = second.Id;
                Consume(instance.Test_DataRace_ValueType_InstanceProperty);
            });
    }

    public static void Test_DataRace_ParallelFor_IterationsWriteSameField()
    {
        const int iterations = 256;
        var caller = Thread.CurrentThread;
        var instance = new DataRace();
        var callerHalf = new[] { -1 };
        var workTaken = new int[1];
        var callerWrote = new int[1];
        var workerWrote = false;
        var callerIterations = 0;

        Parallel.For(0, iterations, new ParallelLoopInterleaving().Options, i =>
        {
            var half = i / (iterations / 2);
            if (Thread.CurrentThread == caller)
            {
                callerIterations++;
                if (callerIterations == 1)
                {
                    Volatile.Write(ref callerHalf[0], half);
                    SpinUntilGateOpens(() => Volatile.Read(ref workTaken[0]) == 1);
                }
                else if (callerIterations == 2)
                {
                    instance.Test_DataRace_ValueType_InstanceProperty = 2;
                    Volatile.Write(ref callerWrote[0], 1);
                }

                return;
            }

            if (!workerWrote)
            {
                workerWrote = true;
                SpinUntilGateOpens(() => Volatile.Read(ref callerHalf[0]) != -1);
                instance.Test_DataRace_ValueType_InstanceProperty = 1;
            }
            else if (half == Volatile.Read(ref callerHalf[0]) && Volatile.Read(ref workTaken[0]) == 0)
            {
                Volatile.Write(ref workTaken[0], 1);
                SpinUntilGateOpens(() => Volatile.Read(ref callerWrote[0]) == 1);
            }
        });
    }

    public static void Test_NoDataRace_Lazy_ValueConstructor_PublishThenRead()
    {
        var published = new Lazy<DataRace>[1];
        RunSequentially(
            () => published[0] = new Lazy<DataRace>(new DataRace { Test_DataRace_ValueType_InstanceProperty = 1 }),
            () => Consume(published[0].Value.Test_DataRace_ValueType_InstanceProperty));
    }

    public static void Test_DataRace_ConcurrentStack_ConstructorWritesAfterPushingItself()
    {
        var stack = new ConcurrentStack<SelfPublishing>();
        ReadAfterConstructorPublishedItself(stack.Push, stack.TryPop);
    }

    public static void Test_DataRace_ConcurrentBag_ConstructorWritesAfterAddingItself()
    {
        var bag = new ConcurrentBag<SelfPublishing>();
        ReadAfterConstructorPublishedItself(bag.Add, bag.TryTake);
    }

    private sealed class SelfPublishing
    {
        public int Value;

        public SelfPublishing(Action<SelfPublishing> publish, Action waitUntilTaken)
        {
            Value = 1;
            publish(this);
            waitUntilTaken();
            Value = 2;
        }
    }

    private static void ReadAfterConstructorPublishedItself(
        Action<SelfPublishing> publish,
        TryTake<SelfPublishing> tryTake)
    {
        var taken = new int[1];
        var constructed = new int[1];
        RunConcurrently(
            () =>
            {
                _ = new SelfPublishing(publish, () => SpinUntilGateOpens(() => Volatile.Read(ref taken[0]) == 1));
                Volatile.Write(ref constructed[0], 1);
            },
            () =>
            {
                var instance = SpinUntilTaken(tryTake);
                Volatile.Write(ref taken[0], 1);
                SpinUntilGateOpens(() => Volatile.Read(ref constructed[0]) == 1);
                Consume(instance.Value);
            });
    }

    private static async Task ReadAfterWhenAnyAsync()
    {
        var instance = new DataRace();
        var task = RunOnDedicatedThread(() => instance.Test_DataRace_ValueType_InstanceProperty = 1);
        SpinUntilCompleted(task);

        await Task.WhenAny(task, Task.Delay(Timeout.Infinite));

        Consume(instance.Test_DataRace_ValueType_InstanceProperty);
    }

    private static void WriteThenReadWhenCanceled(DataRace instance, CancellationToken cancellationToken)
    {
        instance.Test_DataRace_ValueType_InstanceProperty = 1;
        cancellationToken.Register(() => Consume(instance.Test_DataRace_ValueType_InstanceProperty));
    }

    private static void RunSequentially(params Action[] actions)
    {
        var finished = new int[1];
        RunConcurrently( 
        [
            .. actions
                .Select((action, index) => (Action)(() =>
                {
                    SpinUntilGateOpens(() => Volatile.Read(ref finished[0]) == index);
                    action();
                    Volatile.Write(ref finished[0], index + 1);
                }))
        ]);
    }
}

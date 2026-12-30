// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.E2ETests.Subject.Helpers.DataRaces;

namespace SharpDetect.E2ETests.Subject;

public static partial class Program
{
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

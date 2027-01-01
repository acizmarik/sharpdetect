// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;

namespace SharpDetect.Plugins.DataRace.Common;

// Library types that synchronize with atomics of their own, including the types nested in them.
// Each of them also orders threads that merely use the same instance. This can hide races.
// Prefer a method descriptor for a type that serves unrelated work (for example, the local queues of the thread pool)
public static class WellKnownSynchronizationTypes
{
    public static readonly ImmutableArray<string> All =
    [
        "Microsoft.Extensions.ObjectPool.DefaultObjectPool`1",
        "System.Collections.Concurrent.BlockingCollection`1",
        "System.Collections.Concurrent.ConcurrentBag`1",
        "System.Collections.Concurrent.ConcurrentDictionary`2+Enumerator",
        "System.Collections.Concurrent.ConcurrentDictionary`2+Node",
        "System.Collections.Concurrent.ConcurrentStack`1",
        "System.Lazy`1",
        "System.Threading.Barrier",
        "System.Threading.CancellationTokenSource",
        "System.Threading.CountdownEvent",
        "System.Threading.ManualResetEventSlim",
        "System.Threading.ReaderWriterLock",
        "System.Threading.SemaphoreSlim",
        "System.Threading.Tasks.Task",
        "System.Threading.Tasks.Task`1",
        // TaskFactory.ContinueWhenAll
        "System.Threading.Tasks.TaskFactory+CompleteOnCountdownPromise",
        "System.Threading.Tasks.TaskFactory+CompleteOnCountdownPromise`1",
        // Parallel.For and Parallel.ForEach
        "System.Threading.Tasks.TaskReplicator+Replica"
    ];

    // Fields of the types above whose atomics only publish internal state, so they must not order threads
    public static readonly ImmutableArray<(string TypeName, string FieldName)> NonOrderingFields =
    [
        ("System.Threading.CancellationTokenSource", "_registrations")
    ];
}

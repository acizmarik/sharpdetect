# Supported Synchronization Primitives

This page lists what each analysis plugin understands. Anything not listed here is not treated as synchronization; see [Limitations](limitations.md).

## Data Race Detection — FastTrack

Two accesses to the same field race when at least one of them is a write and nothing listed below orders them.

- **Locks**: `lock` / `Monitor` (including `Wait` and `Pulse`), `Lock`, `ReaderWriterLockSlim`, `ReaderWriterLock`, and `[MethodImpl(MethodImplOptions.Synchronized)]` on .NET 10
- **Semaphores and wait handles**: `SemaphoreSlim` (including `WaitAsync`), and unnamed `Semaphore`, `Mutex`, `AutoResetEvent` and `ManualResetEvent`, including `WaitHandle.WaitAll` / `WaitAny`
- **Signals**: `ManualResetEventSlim`, `CountdownEvent`, `Barrier`, `CancellationTokenSource`, and callbacks registered with `CancellationToken.Register`
- **Threads and tasks**: thread start and join, `ThreadPool.QueueUserWorkItem`, starting and waiting for tasks (`Task.Run`, `Wait`, `Result`, `IsCompleted`, `await`, `ContinueWith`, `WhenAll`, `WhenAny`, `WaitAll`), `async` methods, `TaskCompletionSource<T>`, PLINQ queries that finish before their results are read (e.g. with `ToArray`), and `Parallel.For` / `ForEach` / `Invoke`
- **Channels**: completing a pending `ReadAsync`, `WaitToReadAsync`, `WriteAsync` or `WaitToWriteAsync` is ordered before the code that observes the completion
- **Value publication**: an object handed over through `Lazy<T>`, `ConcurrentDictionary`, `ConcurrentQueue`, `ConcurrentStack`, `ConcurrentBag`, `ObjectPool<T>` or a channel is ordered with the code that published it
- **Library types that use atomics**: for example `Lazy<T>`. Other types can be added with [`AdditionalSynchronizationTypes`](running-analysis-with-configuration-file.md#data-race-plugin-options)
- **Type initialization**: accesses to static fields are ordered after the type's static constructor

The analysis covers direct reads and writes of static and instance fields.
Fields accessed through `volatile`, `Volatile`, `Thread.VolatileRead` / `VolatileWrite` or `Interlocked` never race with each other, but they do race with unordered plain writes of the same field.

## Deadlock Detection

A deadlock is reported when threads wait for each other in a cycle through `lock` / `Monitor`, `Lock`, `ReaderWriterLockSlim` write locks or `Thread.Join`.

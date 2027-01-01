# Limitations / Known Issues

## Data Race Detection

### Races That Are Not Reported

- Code generated at run time (`System.Reflection.Emit`) is not analyzed.
- Tasks that ran one after another on the same thread-pool thread are treated as ordered.
- Accesses to array elements, to fields of a struct stored inside an object (`holder.Point.X`), and through `ref` parameters are not analyzed.
- Using the same library object from two threads can hide a race between them. If its type synchronizes with atomics of its own, for example `ConcurrentStack<T>` or `CancellationTokenSource`.
- Constructor writes can be missed when the constructor publishes `this` to another thread before writing its fields.

### Reports That May Not Be Real Races

Accesses ordered only by synchronization that is not [supported](supported-primitives.md) are reported as races. Common examples:
- `SpinLock`, `LazyInitializer`, named wait handles, and `[MethodImpl(MethodImplOptions.Synchronized)]` before .NET 10
- `Interlocked` and `Volatile` calls on anything other than a field of a class, such as an array element, a field of a struct or a `ref` parameter
- Value types passed through a `ConcurrentDictionary`, a `ConcurrentQueue` or an unbounded channel, since publication is tracked by object identity
- A `foreach` over a `ConcurrentDictionary` that reads a value which replaced the previous value of the same key
- `ConcurrentDictionary.AddOrUpdate` with an update factory that reads the value it replaces
- A `foreach` over a PLINQ query, which reads results while the query is still running
- Async iterators (`await foreach`, including `ChannelReader.ReadAllAsync`), when the next element is produced on another thread just before the consumer awaits it

### Overhead

Every analyzed field access, synchronization operation and thread or task action emits an event, and the target runs without JIT optimizations and inlining, so programs that do a lot of these slow down significantly.
Stack-trace collection adds to this; pass `--no-stack-traces` to report a single frame instead.
Memory use also grows with the number of thread-pool and native threads that exit during a long run.

## Deadlock Detection

Deadlocks involving synchronization not listed in [Supported synchronization primitives](supported-primitives.md#deadlock-detection) are not detected.

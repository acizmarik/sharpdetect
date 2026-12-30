// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging.Abstractions;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Plugins;
using SharpDetect.Plugins.DataRace.FastTrack.Tests.Fakes;
using Xunit;

namespace SharpDetect.Plugins.DataRace.FastTrack.Tests;

public class PublicationClassificationTests
{
    private readonly TestMetadata _metadata = new();
    private readonly FastTrackDetector _detector;
    private static readonly ProcessThreadId Publisher = new(TestMetadata.ProcessId, new ThreadId(1));
    private static readonly ProcessThreadId Observer = new(TestMetadata.ProcessId, new ThreadId(2));
    private static readonly ProcessThreadId Mutator = new(TestMetadata.ProcessId, new ThreadId(3));
    private static readonly ProcessTrackedObjectId Container = new(TestMetadata.ProcessId, new TrackedObjectId(99));
    private static readonly ProcessTrackedObjectId Value = new(TestMetadata.ProcessId, new TrackedObjectId(100));
    private readonly MdToken _field;

    public PublicationClassificationTests()
    {
        _detector = new FastTrackDetector(
            FastTrackPluginConfiguration.Default,
            _metadata,
            TimeProvider.System,
            NullLogger.Instance,
            threadNameResolver: _ => null);

        _detector.RecordThreadCreated(Publisher);
        _detector.RecordThreadCreated(Observer);
        _detector.RecordThreadCreated(Mutator);

        var type = _metadata.AddType("PublishedType");
        _field = _metadata.AddField(type, "State", isStatic: false);
    }

    private static CapturedStackTrace Stack(MdMethodDef method)
        => new(new CapturedStackFrame(TestMetadata.ModuleId, method));

    private void Write(ProcessThreadId thread, MdMethodDef method)
        => _detector.RecordWrite(thread, methodOffset: 0, _field, Value, declaringTypeHandle: 0, Stack(method));

    private bool ReadIsRace(ProcessThreadId thread, MdMethodDef method)
        => _detector.RecordRead(thread, methodOffset: 0, _field, Value, declaringTypeHandle: 0, Stack(method)) is not null;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecondPublicationOfSameValue_KeepsTheFirstPublisherOrdered_OnlyWhenJoining(bool isJoining)
    {
        // Arrange
        var mode = isJoining ? PublicationMode.Join : PublicationMode.Replace;
        var container = new ProcessTrackedObjectId(TestMetadata.ProcessId, new TrackedObjectId(200));
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");

        // Act
        Write(Publisher, init);
        _detector.RecordValuePublished(Publisher, new PublicationSlot(container, Value), mode);
        _detector.RecordValuePublished(Mutator, new PublicationSlot(container, Value), mode);
        _detector.RecordValueObserved(Observer, new PublicationSlot(container, Value));

        // Assert
        Assert.Equal(!isJoining, ReadIsRace(Observer, read));
    }

    [Fact]
    public void InitWriteThenCrossThreadRead_WithoutPublication_IsReported()
    {
        // Arrange
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");

        // Act
        Write(Publisher, init);

        // Assert
        Assert.True(ReadIsRace(Observer, read));
    }

    [Fact]
    public void InitWriteThenPublishThenObserveThenRead_IsNotReported()
    {
        // Arrange
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");

        // Act
        Write(Publisher, init);
        _detector.RecordValuePublished(Publisher, new PublicationSlot(Container, Value), PublicationMode.Replace);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));

        // Assert
        Assert.False(ReadIsRace(Observer, read));
    }

    [Fact]
    public void ObserveWithoutMatchingPublish_DoesNotCreateHappensBeforeEdge_IsReported()
    {
        // Arrange
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");

        // Act
        Write(Publisher, init);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));

        // Assert
        Assert.True(ReadIsRace(Observer, read));
    }

    [Fact]
    public void PostPublicationWriteByAnotherThread_IsStillReported()
    {
        // Arrange
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");
        var mutate = _metadata.AddMethod(_metadata.AddType("Mutator"), "Mutate");

        // Act & Assert
        Write(Publisher, init);
        _detector.RecordValuePublished(Publisher, new PublicationSlot(Container, Value), PublicationMode.Replace);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));
        Assert.False(ReadIsRace(Observer, read));
        // Unsynchronized post-publication write
        Write(Mutator, mutate);
        Assert.True(ReadIsRace(Observer, read));
    }

    [Fact]
    public void StoreLoadOnBothSides_EstablishesHappensBeforeEdge_IsNotReported()
    {
        // Arrange
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");

        // Act
        Write(Publisher, init);
        _detector.RecordValuePublished(Publisher, new PublicationSlot(Container, Value), PublicationMode.KeepFirst);
        _detector.RecordValueObserved(Publisher, new PublicationSlot(Container, Value));
        _detector.RecordValuePublished(Observer, new PublicationSlot(Container, Value), PublicationMode.KeepFirst);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));

        // Assert
        Assert.False(ReadIsRace(Observer, read));
    }

    [Fact]
    public void RepeatedUnconditionalStore_DoesCreateHappensBeforeEdge_IsNotReported()
    {
        // Arrange
        var mutate = _metadata.AddMethod(_metadata.AddType("Mutator"), "Mutate");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");
        var unrelated = new ProcessTrackedObjectId(TestMetadata.ProcessId, new TrackedObjectId(200));

        // Act
        _detector.RecordValuePublished(Publisher, new PublicationSlot(Container, Value), PublicationMode.Replace);
        _detector.RecordWrite(Mutator, methodOffset: 0, _field, unrelated, declaringTypeHandle: 0, Stack(mutate));
        _detector.RecordValuePublished(Mutator, new PublicationSlot(Container, Value), PublicationMode.Replace);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));

        // Assert
        Assert.Null(_detector.RecordRead(Observer, methodOffset: 0, _field, unrelated, declaringTypeHandle: 0, Stack(read)));
    }

    [Fact]
    public void RepeatedStoreLoad_DoesNotCreateObserverToObserverEdge_UnrelatedRaceIsStillReported()
    {
        // Arrange
        var mutate = _metadata.AddMethod(_metadata.AddType("Mutator"), "Mutate");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");
        var unrelated = new ProcessTrackedObjectId(TestMetadata.ProcessId, new TrackedObjectId(200));

        // Act
        _detector.RecordValuePublished(Publisher, new PublicationSlot(Container, Value), PublicationMode.KeepFirst);
        _detector.RecordValueObserved(Publisher, new PublicationSlot(Container, Value));
        _detector.RecordWrite(Mutator, methodOffset: 0, _field, unrelated, declaringTypeHandle: 0, Stack(mutate));
        _detector.RecordValuePublished(Mutator, new PublicationSlot(Container, Value), PublicationMode.KeepFirst);
        _detector.RecordValueObserved(Mutator, new PublicationSlot(Container, Value));
        _detector.RecordValuePublished(Observer, new PublicationSlot(Container, Value), PublicationMode.KeepFirst);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));

        // Assert
        Assert.NotNull(_detector.RecordRead(Observer, methodOffset: 0, _field, unrelated, declaringTypeHandle: 0, Stack(read)));
    }

    [Fact]
    public void PublisherLaterMutatesAfterPublish_RaceWithObserver_IsStillReported()
    {
        // Arrange
        var init = _metadata.AddMethod(_metadata.AddType("Initializer"), "Init");
        var read = _metadata.AddMethod(_metadata.AddType("Consumer"), "Consume");
        var mutate = _metadata.AddMethod(_metadata.AddType("Mutator"), "Mutate");

        // Act
        Write(Publisher, init);
        _detector.RecordValuePublished(Publisher, new PublicationSlot(Container, Value), PublicationMode.Replace);
        _detector.RecordValueObserved(Observer, new PublicationSlot(Container, Value));
        // Publisher mutates the already-published object synchronization.
        Write(Publisher, mutate);

        // Assert
        Assert.True(ReadIsRace(Observer, read));
    }
}

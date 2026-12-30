// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Plugins.DataRace.FastTrack.Tests.Fakes;
using Xunit;

namespace SharpDetect.Plugins.DataRace.FastTrack.Tests;

public class ValuePublicationAliasingTests
{
    private readonly DetectorHarness _harness = new();

    [Fact]
    public void SecondContainerPublishingAMutatedValue_OrdersTheConsumerAfterTheMutation()
    {
        // Arrange
        var producer = _harness.NewThread();
        var consumer = _harness.NewThread();
        var firstContainer = _harness.NewObject();
        var secondContainer = _harness.NewObject();
        var value = _harness.NewObject();
        var field = _harness.NewInstanceField("State");

        // Act
        _harness.Detector.RecordValuePublished(producer, new PublicationSlot(firstContainer, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(producer, new PublicationSlot(firstContainer, value));
        _harness.Write(producer, field, value);
        _harness.Detector.RecordValuePublished(producer, new PublicationSlot(secondContainer, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(producer, new PublicationSlot(secondContainer, value));
        _harness.Detector.RecordValuePublished(consumer, new PublicationSlot(secondContainer, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(consumer, new PublicationSlot(secondContainer, value));

        // Assert
        Assert.False(_harness.ReadIsRace(consumer, field, value));
    }

    [Fact]
    public void ConsumerOfTheSecondContainer_IsNotOrderedAfterTheFirstContainersPublisher()
    {
        // Arrange
        var firstProducer = _harness.NewThread();
        var secondProducer = _harness.NewThread();
        var consumer = _harness.NewThread();
        var firstContainer = _harness.NewObject();
        var secondContainer = _harness.NewObject();
        var value = _harness.NewObject();
        var field = _harness.NewInstanceField("State");

        // Act
        _harness.Write(firstProducer, field, value);
        _harness.Detector.RecordValuePublished(firstProducer, new PublicationSlot(firstContainer, value), PublicationMode.Replace);
        _harness.Detector.RecordValuePublished(secondProducer, new PublicationSlot(secondContainer, value), PublicationMode.Replace);
        _harness.Detector.RecordValueObserved(consumer, new PublicationSlot(secondContainer, value));

        // Assert
        Assert.True(_harness.ReadIsRace(consumer, field, value));
    }

    [Fact]
    public void ConsumerOfAContainerTheValueWasNeverPublishedInto_IsNotOrderedAfterThePublisher()
    {
        // Arrange
        var producer = _harness.NewThread();
        var consumer = _harness.NewThread();
        var publishedContainer = _harness.NewObject();
        var unrelatedContainer = _harness.NewObject();
        var value = _harness.NewObject();
        var field = _harness.NewInstanceField("State");

        // Act
        _harness.Write(producer, field, value);
        _harness.Detector.RecordValuePublished(producer, new PublicationSlot(publishedContainer, value), PublicationMode.Replace);
        _harness.Detector.RecordValueObserved(consumer, new PublicationSlot(unrelatedContainer, value));

        // Assert
        Assert.True(_harness.ReadIsRace(consumer, field, value));
    }

    [Fact]
    public void SecondPublicationAsAnUnconditionalStore_OrdersTheConsumerAfterTheMutation()
    {
        // Arrange
        var producer = _harness.NewThread();
        var consumer = _harness.NewThread();
        var container = _harness.NewObject();
        var value = _harness.NewObject();
        var field = _harness.NewInstanceField("State");

        // Act
        _harness.Detector.RecordValuePublished(producer, new PublicationSlot(container, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(producer, new PublicationSlot(container, value));
        _harness.Write(producer, field, value);
        _harness.Detector.RecordValuePublished(producer, new PublicationSlot(container, value), PublicationMode.Replace);
        _harness.Detector.RecordValueObserved(producer, new PublicationSlot(container, value));
        _harness.Detector.RecordValuePublished(consumer, new PublicationSlot(container, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(consumer, new PublicationSlot(container, value));

        // Assert
        Assert.False(_harness.ReadIsRace(consumer, field, value));
    }

    [Fact]
    public void TwoFactoriesMutatingTheSameValueConcurrently_IsReported()
    {
        // Arrange
        var producer = _harness.NewThread();
        var contender = _harness.NewThread();
        var container = _harness.NewObject();
        var value = _harness.NewObject();
        var field = _harness.NewInstanceField("State");

        // Act
        _harness.Detector.RecordValuePublished(producer, new PublicationSlot(container, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(producer, new PublicationSlot(container, value));
        _harness.Detector.RecordValuePublished(contender, new PublicationSlot(container, value), PublicationMode.KeepFirst);
        _harness.Detector.RecordValueObserved(contender, new PublicationSlot(container, value));

        _harness.Write(producer, field, value);

        // Assert
        var race = _harness.Write(contender, field, value);
        Assert.NotNull(race);
        Assert.Equal(producer, race.LastAccess.ProcessThreadId);
        Assert.Equal(contender, race.CurrentAccess.ProcessThreadId);
    }
}

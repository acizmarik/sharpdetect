// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Configuration;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Plugins;
using SharpDetect.Plugins.DataRace.Common;
using SharpDetect.Plugins.DataRace.FastTrack.Tests.Fakes;
using Xunit;

namespace SharpDetect.Plugins.DataRace.FastTrack.Tests;

public class DataRaceSuppressorTests
{
    private const string CountField = "TestNamespace.Stats.Count";

    private readonly TestMetadata _metadata = new();
    private readonly MdToken _count;
    private readonly MdToken _countDown;
    private readonly MdMethodDef _increment;
    private readonly MdMethodDef _dump;

    public DataRaceSuppressorTests()
    {
        var stats = _metadata.AddType("Stats");
        _count = _metadata.AddField(stats, "Count", isStatic: true);
        _countDown = _metadata.AddField(stats, "CountDown", isStatic: true);
        _increment = _metadata.AddMethod(stats, "Increment");
        _dump = _metadata.AddMethod(stats, "Dump");
    }

    [Fact]
    public void TrySuppress_WithoutRules_ReturnsFalse()
    {
        var suppressor = CreateSuppressor();

        Assert.False(suppressor.TrySuppress(CreateRace(_count, _increment, _dump)));
        Assert.Equal(0, suppressor.RaceCount);
        Assert.Empty(suppressor.GetUsages());
    }

    [Fact]
    public void TrySuppress_FieldRule_CoversOnlyThatField()
    {
        var suppressor = CreateSuppressor(new SuppressionRule(Field: CountField));

        Assert.True(suppressor.TrySuppress(CreateRace(_count, _increment, _increment)));
        Assert.False(suppressor.TrySuppress(CreateRace(_countDown, _increment, _increment)));
    }

    [Fact]
    public void Counts_RepeatedOccurrences_FoldIntoOneRace()
    {
        var suppressor = CreateSuppressor(new SuppressionRule(Field: CountField, Justification: "Approximate counter"));

        suppressor.TrySuppress(CreateRace(_count, _increment, _dump));
        suppressor.TrySuppress(CreateRace(_count, _dump, _increment));
        suppressor.TrySuppress(CreateRace(_count, _increment, _increment));

        Assert.Equal(2, suppressor.RaceCount);
        Assert.Equal(3, suppressor.OccurrenceCount);
        var usage = Assert.Single(suppressor.GetUsages());
        Assert.Equal($"Field {CountField}", usage.Suppression);
        Assert.Equal("Approximate counter", usage.Justification);
        Assert.Equal(2, usage.RaceCount);
        Assert.Equal(3, usage.OccurrenceCount);
        Assert.Equal(CountField, Assert.Single(usage.Fields));
    }

    [Fact]
    public void GetUsages_OverlappingRules_CreditsEachButCountsRaceOnce()
    {
        var suppressor = CreateSuppressor(
            new SuppressionRule(Field: "TestNamespace.Stats.*"),
            new SuppressionRule(Field: CountField),
            new SuppressionRule(Field: "TestNamespace.Missing"));

        suppressor.TrySuppress(CreateRace(_count, _increment, _dump));

        Assert.Equal(1, suppressor.RaceCount);
        Assert.Equal([1, 1, 0], suppressor.GetUsages().Select(usage => usage.RaceCount));
    }

    private static DataRaceSuppressor CreateSuppressor(params SuppressionRule[] rules)
        => new(new SuppressionsConfiguration { DataRace = [.. rules] });

    private DataRaceInfo CreateRace(MdToken field, MdMethodDef earlier, MdMethodDef later)
    {
        var fieldDef = _metadata.ResolveField(TestMetadata.ProcessId, TestMetadata.ModuleId, field).Value;
        return new DataRaceInfo(
            TestMetadata.ProcessId,
            FieldId.Create(TestMetadata.ProcessId, fieldDef, declaringTypeHandle: 0),
            ObjectId: null,
            CurrentAccess: CreateAccess(threadId: 2, later),
            LastAccess: CreateAccess(threadId: 1, earlier),
            DateTime.UnixEpoch);
    }

    private static AccessInfo CreateAccess(uint threadId, MdMethodDef method)
        => new(
            new ProcessThreadId(TestMetadata.ProcessId, new ThreadId(threadId)),
            ThreadName: null,
            MethodOffset: 0,
            AccessType.Write,
            new CapturedStackTrace(new CapturedStackFrame(TestMetadata.ModuleId, method)));
}

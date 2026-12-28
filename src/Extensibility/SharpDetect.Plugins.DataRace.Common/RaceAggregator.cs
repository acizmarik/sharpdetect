// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Plugins;

namespace SharpDetect.Plugins.DataRace.Common;

public sealed record RaceGroup(
    RaceKey Key,
    DataRaceInfo Representative,
    long OccurrenceCount,
    int ObjectCount,
    bool BothOrderingsObserved)
{
    public AccessInfo Earlier => Representative.LastAccess;
    public AccessInfo Later => Representative.CurrentAccess;
    public FieldId FieldId => Key.FieldId;
}

public sealed class RaceAggregator
{
    private readonly Dictionary<RaceKey, Accumulator> _accumulators = [];
    private readonly List<RaceKey> _order = [];

    public long OccurrenceCount { get; private set; }

    public void Add(DataRaceInfo race)
    {
        var earlier = RaceSite.From(race.LastAccess);
        var later = RaceSite.From(race.CurrentAccess);
        var key = RaceKey.Create(race.FieldId, earlier, later);

        if (!_accumulators.TryGetValue(key, out var accumulator))
        {
            accumulator = new Accumulator(race);
            _accumulators.Add(key, accumulator);
            _order.Add(key);
        }

        accumulator.Add(race.ObjectId, isReversed: earlier.CompareTo(later) > 0);
        OccurrenceCount++;
    }

    public IReadOnlyList<RaceGroup> GetGroups()
        => [.. _order.Select(key => _accumulators[key].ToGroup(key))];

    private sealed class Accumulator
    {
        private readonly DataRaceInfo _representative;
        private readonly HashSet<ProcessTrackedObjectId> _objectIds = [];
        private long _occurrences;
        private bool _sawForward;
        private bool _sawReversed;

        public Accumulator(DataRaceInfo representative)
        {
            _representative = representative;
        }

        public void Add(ProcessTrackedObjectId? objectId, bool isReversed)
        {
            _occurrences++;

            if (isReversed)
                _sawReversed = true;
            else
                _sawForward = true;

            if (objectId is { } id)
                _objectIds.Add(id);
        }

        public RaceGroup ToGroup(RaceKey key) => new(
            Key: key,
            Representative: _representative,
            OccurrenceCount: _occurrences,
            ObjectCount: _objectIds.Count,
            BothOrderingsObserved: _sawForward && _sawReversed);
    }
}

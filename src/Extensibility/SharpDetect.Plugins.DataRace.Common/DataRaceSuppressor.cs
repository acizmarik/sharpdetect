// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using dnlib.DotNet;
using SharpDetect.Core.Configuration;
using SharpDetect.Core.Reporting.Model;

namespace SharpDetect.Plugins.DataRace.Common;

public sealed class DataRaceSuppressor(SuppressionsConfiguration configuration)
{
    private readonly Suppression[] _suppressions = [.. configuration.DataRace.Select(rule => new Suppression(rule))];
    private readonly Dictionary<FieldDef, Suppression[]> _matches = [];
    private readonly HashSet<RaceKey> _races = [];

    public int RaceCount => _races.Count;
    public long OccurrenceCount { get; private set; }

    public bool TrySuppress(DataRaceInfo race)
    {
        // Every matching rule is credited, otherwise overlapping rules would look unused
        var matches = GetMatches(race.FieldId.FieldDef);
        if (matches.Length == 0)
            return false;

        var key = RaceKey.Create(race.FieldId, RaceSite.From(race.LastAccess), RaceSite.From(race.CurrentAccess));
        foreach (var suppression in matches)
            suppression.Record(key);

        _races.Add(key);
        OccurrenceCount++;
        return true;
    }

    public IReadOnlyList<SuppressionUsage> GetUsages()
        => [.. _suppressions.Select(suppression => suppression.ToUsage())];

    private Suppression[] GetMatches(FieldDef field)
    {
        if (_suppressions.Length == 0)
            return [];

        if (!_matches.TryGetValue(field, out var matches))
        {
            var fieldName = DataRaceLogger.GetFieldDisplayName(field);
            matches = [.. _suppressions.Where(suppression => suppression.Field.IsMatch(fieldName))];
            _matches.Add(field, matches);
        }

        return matches;
    }

    private sealed class Suppression(SuppressionRule rule)
    {
        private readonly HashSet<RaceKey> _races = [];
        private long _occurrences;

        public NamePattern Field { get; } = new(rule.Field);

        public void Record(RaceKey race)
        {
            _races.Add(race);
            _occurrences++;
        }

        public SuppressionUsage ToUsage() => new(
            Suppression: $"Field {rule.Field}",
            Justification: rule.Justification,
            RaceCount: _races.Count,
            OccurrenceCount: _occurrences,
            Fields: [.. _races
                .Select(race => DataRaceLogger.GetFieldDisplayName(race.FieldId))
                .Distinct()
                .Order(StringComparer.Ordinal)]);
    }
}

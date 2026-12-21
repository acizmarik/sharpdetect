// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;

namespace SharpDetect.Core.Configuration;

public sealed class SuppressionsConfiguration
{
    public ImmutableArray<SuppressionRule> DataRace { get; init; } = [];
}

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;
using SharpDetect.Core.Configuration;
using SharpDetect.Plugins.DataRace.Common;

namespace SharpDetect.Plugins.DataRace.FastTrack;

public sealed class FastTrackPluginConfiguration : PluginOptionsConfiguration, IPluginOptionsConfig<FastTrackPluginConfiguration>, IDataRacePluginConfiguration
{
    public static FastTrackPluginConfiguration Default => new();
    
    // Instrumentation
    public bool EnableFieldsAccessInstrumentation { get; init; } = true;
    public ImmutableArray<string> SkipInstrumentationForAssemblies { get; init; } = WellKnownModules.SystemModulePrefixes;
    public ImmutableArray<string> AdditionalSynchronizationTypes { get; init; } = [];
    
    // Stack trace collection
    public bool EnableStackTraceCollection { get; init; } = true;
    public int StackTraceCollectionMaxDepth { get; init; } = DataRaceStackTraceOptions.DefaultMaxDepth;
    public ImmutableArray<string> StackTraceCollectionForFields { get; init; } = [];

    // Analysis
    public bool ReportPlainReadsRacingWithAtomicWrites { get; init; } = false;
}



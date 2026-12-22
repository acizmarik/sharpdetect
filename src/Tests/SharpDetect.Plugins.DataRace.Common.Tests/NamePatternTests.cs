// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Xunit;

namespace SharpDetect.Plugins.DataRace.Common.Tests;

public class NamePatternTests
{
    [Theory]
    [InlineData("MyApp.Stats.Count", "MyApp.Stats.Count")]
    [InlineData("MyApp.Stats.*", "MyApp.Stats.Count")]
    [InlineData("*.Count", "MyApp.Stats.Count")]
    [InlineData("MyApp.*.Count*", "MyApp.Stats.CountDown")]
    [InlineData("MyApp.Cache`1._items", "MyApp.Cache`1._items")]
    [InlineData("MyApp.Stats.<Total>k__BackingField", "MyApp.Stats.<Total>k__BackingField")]
    [InlineData("MyApp.Program/<>c__DisplayClass*.captured", "MyApp.Program/<>c__DisplayClass4_0.captured")]
    public void IsMatch_MatchingName_ReturnsTrue(string pattern, string name)
    {
        Assert.True(new NamePattern(pattern).IsMatch(name));
    }

    [Theory]
    [InlineData("MyApp.Stats.Count", "MyApp.Stats.CountDown")]
    [InlineData("MyApp.Stats.Count", "Other.MyApp.Stats.Count")]
    [InlineData("MyApp.Stats.Count", "myapp.stats.count")]
    [InlineData("MyApp.Stats.Count", "MyApp.Stats_Count")]
    [InlineData("MyApp.Stats.*", "MyApp.StatsReader.Count")]
    public void IsMatch_DifferentName_ReturnsFalse(string pattern, string name)
    {
        Assert.False(new NamePattern(pattern).IsMatch(name));
    }

    [Theory]
    [InlineData("MyApp.Outer/Inner.Value", "MyApp.Outer.Inner.Value")]
    [InlineData("MyApp.Outer.Inner.Value", "MyApp.Outer/Inner.Value")]
    public void IsMatch_NestedTypeSeparators_AreEquivalent(string pattern, string name)
    {
        Assert.True(new NamePattern(pattern).IsMatch(name));
    }
}

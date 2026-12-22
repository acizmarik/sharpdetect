// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Shared;
using Xunit;

namespace SharpDetect.E2ETests.Subject.XunitV3Console;

public class DataRaceTests
{
    [Fact]
    public void RaceFact() => DataRaceWorkloads.RaceFact();

    [Fact]
    public void CleanFact() => DataRaceWorkloads.CleanFact();
}

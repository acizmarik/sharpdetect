// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Shared;
using NUnit.Framework;

namespace SharpDetect.E2ETests.Subject.NUnit;

public class DataRaceTests
{
    [Test]
    public void RaceFact() => DataRaceWorkloads.RaceFact();

    [Test]
    public void CleanFact() => DataRaceWorkloads.CleanFact();
}

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Shared;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace SharpDetect.E2ETests.Subject.MSTest;

[TestClass]
public class DataRaceTests
{
    [TestMethod]
    public void RaceFact() => DataRaceWorkloads.RaceFact();

    [TestMethod]
    public void CleanFact() => DataRaceWorkloads.CleanFact();
}

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

namespace SharpDetect.Worker.Commands.Run;

public enum TestRunner
{
    // Runs the test assembly directly (also includes the console runner of xUnit v3 without Microsoft.Testing.Platform)
    Mtp = 0,
    VsTest = 1
}

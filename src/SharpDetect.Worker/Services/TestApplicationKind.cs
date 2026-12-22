// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

namespace SharpDetect.Worker.Services;

public enum TestApplicationKind
{
    Unknown = 0,
    TUnit,
    XunitV3TestingPlatform,
    XunitV3Console,
    NUnit,
    MSTest
}

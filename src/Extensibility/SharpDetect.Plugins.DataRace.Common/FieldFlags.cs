// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

namespace SharpDetect.Plugins.DataRace.Common;

[Flags]
public enum FieldFlags
{
    None = 0,
    IsReadOnly = 1 << 1,
    IsThreadStatic = 1 << 2,
    IsAsyncStateMachineInternalField = 1 << 3,
    IsTaskOrContinuationInternalField = 1 << 4,
    IsCompilerGeneratedDelegateCache = 1 << 5,
    IsSynchronizationTypeInternalField = 1 << 6,
    IsRegexRunnerField = 1 << 7,
    IsNonOrderingField = 1 << 8,
}


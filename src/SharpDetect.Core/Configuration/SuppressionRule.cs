// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

namespace SharpDetect.Core.Configuration;

/// <summary>
/// Names issues that are known and should not be reported.
/// </summary>
/// <param name="Field">Full name of the racy field, as shown in reports. Supports <c>*</c> as a wildcard.</param>
/// <param name="Justification">Why the issue is suppressed.</param>
public sealed record SuppressionRule(
    string Field,
    string? Justification = null);

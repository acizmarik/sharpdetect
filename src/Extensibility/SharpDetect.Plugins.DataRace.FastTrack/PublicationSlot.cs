// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Plugins;

namespace SharpDetect.Plugins.DataRace.FastTrack;

internal readonly record struct PublicationSlot(
    ProcessTrackedObjectId Container,
    ProcessTrackedObjectId Value,
    ProcessTrackedObjectId? Qualifier = null);

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging;
using SharpDetect.Core.Communication;
using SharpDetect.Core.Configuration;
using SharpDetect.Core.Loader;
using SharpDetect.Core.Metadata;
using SharpDetect.Core.Reporting.Model;
using SharpDetect.Core.Serialization;
using SharpDetect.Plugins.DataRace.FastTrack;

namespace SharpDetect.E2ETests.Utils;

public sealed class TestFastTrackPlugin : FastTrackPlugin, ITestPlugin
{
    public TestFastTrackPlugin(
        PluginOptionsConfiguration pluginOptionsConfiguration,
        IModuleBindContext moduleBindContext,
        IMetadataContext metadataContext,
        ISymbolResolver symbolResolver,
        IArgumentsParser argumentsParser,
        IProfilerCommandSenderProvider profilerCommandSenderProvider,
        PathsConfiguration pathsConfiguration,
        SuppressionsConfiguration suppressionsConfiguration,
        TimeProvider timeProvider,
        ILogger<FastTrackPlugin> logger)
        : base(
            pluginOptionsConfiguration,
            moduleBindContext,
            metadataContext,
            symbolResolver,
            argumentsParser,
            profilerCommandSenderProvider,
            pathsConfiguration,
            suppressionsConfiguration,
            timeProvider,
            logger)
    {
    }
    
    public IEnumerable<Report> GetSubjectReports()
    {
        var allReports = CreateDiagnostics().GetAllReports();
        return allReports.Where(IsSubjectReport);
    }

    private static bool IsSubjectReport(Report report)
    {
        var target = report.Target ?? report.Title;
        if (target.Contains("SharpDetect.E2ETests.Subject"))
            return true;

        return !(target.StartsWith("System.") ||
                 target.StartsWith("Microsoft.") ||
                 target.StartsWith("Internal."));
    }
}

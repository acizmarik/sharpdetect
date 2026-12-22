// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

#:sdk Cake.Sdk@6.2.0

using System.Text.RegularExpressions;

//////////////////////////////////////////////////////////////////////
////////////////////////// ARGUMENTS /////////////////////////////////
//////////////////////////////////////////////////////////////////////

var rid = Argument("rid", GetDefaultRuntimeIdentifier());
var libraryExtension = GetLibraryExtension(rid);
var target = Argument("target", "Build-Local-Environment");
var configuration = Argument("configuration", "Debug");
var sdk = Argument("sdk", GetTargetFramework());
var version = XmlPeek("./Directory.Build.props", "/Project/PropertyGroup/Version/text()");
if (string.IsNullOrWhiteSpace(version))
    throw new Exception("Could not read <Version> from src/Directory.Build.props.");
var strictNuGetAudit = HasArgument("strict-nuget-audit");

string GetTargetFramework()
{
    var tfm = XmlPeek("./Directory.Build.props", "/Project/PropertyGroup/TargetFramework/text()");
    return !string.IsNullOrEmpty(tfm) ? tfm : throw new Exception("Could not read <TargetFramework> from Directory.Build.props.");
}

string GetDefaultRuntimeIdentifier()
{
    if (IsRunningOnWindows())
        return "win-x64";
    if (IsRunningOnLinux())
        return "linux-x64";
    
    throw new Exception("Unknown or unsupported platform. Please specify the runtime identifier using --rid parameter.");
}

//////////////////////////////////////////////////////////////////////
////////////////////////// CONFIGURATION /////////////////////////////
//////////////////////////////////////////////////////////////////////

const string solution = "./SharpDetect.slnx";
const string artifactsDirectory = "./artifacts";
const string testResultsDirectory = "./TestResults";
const string profilerSourceDirectory = "./SharpDetect.Profiler";
const string profilerArtifactsRootDirectory = profilerSourceDirectory + "/artifacts";
const string ipqProject = "./SharpDetect.InterProcessQueue";
const string cliProject = "./SharpDetect.Cli";

var supportedRuntimeIdentifiers = new[] { "win-x64", "linux-x64" };
var nativeArtifactsDirectory = $"{artifactsDirectory}/Profilers/{rid}/";
var profilerBuildDirectory = $"{profilerArtifactsRootDirectory}/{rid}";
var profilerTestsBuildDirectory = $"{profilerArtifactsRootDirectory}/{rid}-tests";
var profilers = new[] { "SharpDetect.Concurrency.Profiler" };

// Projects that are intentionally excluded from the solution (MTP and VSTest must not be in same solution)
var standaloneProjects = new[]
{
    "./Samples/SimpleDataRaceTestsMtp/SimpleDataRaceTestsMtp.csproj",
    "./Samples/SimpleDataRaceTestsVSTest/SimpleDataRaceTestsVSTest.csproj",
    "./Tests/SharpDetect.E2ETests.Subject.MSTest/SharpDetect.E2ETests.Subject.MSTest.csproj",
    "./Tests/SharpDetect.E2ETests.Subject.NUnit/SharpDetect.E2ETests.Subject.NUnit.csproj",
    "./Tests/SharpDetect.E2ETests.Subject.XunitV3/SharpDetect.E2ETests.Subject.XunitV3.csproj",
    "./Tests/SharpDetect.E2ETests.Subject.XunitV3Console/SharpDetect.E2ETests.Subject.XunitV3Console.csproj",
    "./Tests/SharpDetect.E2ETests.Subject.XunitV3MtpOff/SharpDetect.E2ETests.Subject.XunitV3MtpOff.csproj"
};

//////////////////////////////////////////////////////////////////////
//////////////////////////// HELPERS /////////////////////////////////
//////////////////////////////////////////////////////////////////////

DotNetMSBuildSettings CreateMSBuildSettings(bool warningsAsErrors = false)
{
    var settings = new DotNetMSBuildSettings();
    if (warningsAsErrors)
        settings.TreatAllWarningsAs = MSBuildTreatAllWarningsAs.Error;
    if (strictNuGetAudit)
        settings.WithProperty("StrictNuGetAudit", "true");
    return settings;
}

void RunTool(string tool, string description, string? workingDirectory, Action<ProcessArgumentBuilder> configureArguments)
{
    var arguments = new ProcessArgumentBuilder();
    configureArguments(arguments);

    var settings = new ProcessSettings { Arguments = arguments };
    if (workingDirectory is not null)
        settings.WorkingDirectory = workingDirectory;

    var exitCode = StartProcess(tool, settings);
    if (exitCode != 0)
        throw new Exception($"{description} failed with exit code: {exitCode}");
}

void CMakeConfigure(string buildDirectory, params string[] options)
{
    EnsureDirectoryExists(buildDirectory);
    RunTool("cmake", $"CMake configure ({buildDirectory})", buildDirectory, arguments =>
    {
        arguments.AppendQuoted(MakeAbsolute(Directory(profilerSourceDirectory)).FullPath);
        arguments.Append($"-DCMAKE_BUILD_TYPE={configuration}");
        arguments.Append($"-DSHARPDETECT_VERSION={version.Split('-')[0]}");
        foreach (var option in options)
            arguments.AppendQuoted(option);
    });
}

void CMakeBuild(string buildDirectory, string? cmakeTarget = null)
{
    RunTool("cmake", $"CMake build ({cmakeTarget ?? "all"})", buildDirectory, arguments =>
    {
        arguments.Append("--build").Append(".")
                 .Append("--config").Append(configuration)
                 .Append("--parallel");
        if (cmakeTarget is not null)
            arguments.Append("--target").Append(cmakeTarget);
    });
}

DotNetBuildSettings CreateBuildSettings() => new DotNetBuildSettings
{
    Configuration = configuration,
    NoRestore = true,
    MSBuildSettings = CreateMSBuildSettings(warningsAsErrors: true)
};

DotNetTestSettings CreateTestSettings(TimeSpan timeout, string? filter = null) => new DotNetTestSettings
{
    Configuration = configuration,
    Filter = filter,
    Loggers = ["trx"],
    Collectors = ["XPlat Code Coverage"],
    ResultsDirectory = testResultsDirectory,
    Settings = File("./CodeCoverage.runsettings"),
    NoRestore = true,
    NoBuild = true,
    ToolTimeout = timeout
};

//////////////////////////////////////////////////////////////////////
////////////////////// SETUP / TEARDOWN //////////////////////////////
//////////////////////////////////////////////////////////////////////

Setup(_ =>
{
    if (!supportedRuntimeIdentifiers.Contains(rid))
        throw new Exception($"Unsupported runtime identifier '{rid}'");

    Information($"Target:                     {target}");
    Information($"Configuration:              {configuration}");
    Information($"Runtime identifier:         {rid}");
    Information($"Target framework:           {sdk}");
    Information($"Version:                    {version}");
    Information($"Artifacts directory:        {artifactsDirectory}");
    Information($"Native artifacts directory: {nativeArtifactsDirectory}");
    Information($"Strict NuGet audit:         {(strictNuGetAudit ? "yes" : "no")}");
});

//////////////////////////////////////////////////////////////////////
////////////////////////////// TASKS /////////////////////////////////
//////////////////////////////////////////////////////////////////////

Task("Clean")
    .WithCriteria(c => HasArgument("rebuild"))
    .Does(() =>
{
    DotNetClean(solution, new DotNetCleanSettings
    {
        Configuration = configuration
    });
    CleanDirectory(artifactsDirectory);
    CleanDirectory(profilerArtifactsRootDirectory);
});

Task("Restore")
    .IsDependentOn("Clean")
    .Does(() =>
{
    var restoreSettings = new DotNetRestoreSettings { MSBuildSettings = CreateMSBuildSettings() };
    DotNetRestore(solution, restoreSettings);
    foreach (var project in standaloneProjects)
        DotNetRestore(project, restoreSettings);
});

Task("Build-Managed")
    .IsDependentOn("Restore")
    .Does(() =>
{
    DotNetBuild(solution, CreateBuildSettings());

    foreach (var project in standaloneProjects)
        DotNetBuild(project, CreateBuildSettings());
});

Task("Build-IPQ")
    .IsDependentOn("Restore")
    .Does(() =>
{
    DotNetPublish(ipqProject, new DotNetPublishSettings
    {
        Configuration = configuration,
        Runtime = rid,
        MSBuildSettings = CreateMSBuildSettings()
    });
});

Task("Build-Profiler")
    .IsDependentOn("Clean")
    .Does(() =>
{
    var keepSymbols = HasArgument("keep-symbols") ? "ON" : "OFF";
    CMakeConfigure(profilerBuildDirectory, $"-DSHARPDETECT_KEEP_SYMBOLS={keepSymbols}");
    CMakeBuild(profilerBuildDirectory);
});

Task("Copy-Native-Artifacts")
    .IsDependentOn("Build-IPQ")
    .IsDependentOn("Build-Profiler")
    .Does(() =>
{
    EnsureDirectoryExists(artifactsDirectory);
    EnsureDirectoryExists(nativeArtifactsDirectory);

    var ipqLibrary = $"{ipqProject}/bin/{configuration}/{sdk}/{rid}/native/SharpDetect.InterProcessQueue.{libraryExtension}";
    if (!System.IO.File.Exists(ipqLibrary))
        throw new Exception($"IPQ native library not found at: {ipqLibrary}");
    CopyFileToDirectory(ipqLibrary, nativeArtifactsDirectory);

    foreach (var profilerName in profilers)
    {
        var profilerLibrary = GetProfilerLibraryPath(profilerName);
        if (!System.IO.File.Exists(profilerLibrary))
            throw new Exception($"Profiler library not found at: {profilerLibrary}");
        
        CopyFileToDirectory(profilerLibrary, nativeArtifactsDirectory);
    }
});

string GetLibraryExtension(string runtimeIdentifier) => runtimeIdentifier.StartsWith("win") ? "dll" : "so";

IEnumerable<string> GetNativeLibraryPaths(string runtimeIdentifier) =>
    profilers.Append("SharpDetect.InterProcessQueue")
        .Select(name => $"Profilers/{runtimeIdentifier}/{name}.{GetLibraryExtension(runtimeIdentifier)}");

string GetProfilerLibraryPath(string profilerName)
{
    var baseDirectory = $"{profilerBuildDirectory}/{profilerName}";
    return rid.StartsWith("win")
        ? $"{baseDirectory}/{configuration}/{profilerName}.{libraryExtension}"
        : $"{baseDirectory}/{profilerName}.{libraryExtension}";
}

Task("Build-Local-Environment")
    .IsDependentOn("Build-Managed")
    .IsDependentOn("Copy-Native-Artifacts");

Task("Verify-Native-Compatibility")
    .Does(() =>
{
    var supportedGlibc = new Version(2, 34);
    foreach (var (name, headers) in ReadStagedNativeLibraryHeaders("linux-x64"))
    {
        var requiredGlibc = Regex.Matches(headers, @"GLIBC_([\d.]+)")
            .Select(match => Version.Parse(match.Groups[1].Value))
            .Max() ?? throw new Exception($"{name} does not reference any glibc version.");
        Information($"{name} requires glibc {requiredGlibc}");

        if (requiredGlibc > supportedGlibc)
            throw new Exception($"{name} requires glibc {requiredGlibc}, but only {supportedGlibc} is supported.");
        if (headers.Contains("libstdc++.so"))
            throw new Exception($"{name} must link libstdc++ statically.");
    }

    foreach (var (name, headers) in ReadStagedNativeLibraryHeaders("win-x64"))
    {
        if (Regex.IsMatch(headers, @"DLL Name: (MSVCP|VCRUNTIME)", RegexOptions.IgnoreCase))
            throw new Exception($"{name} must link the MSVC runtime statically.");
    }
});

IEnumerable<(string Name, string Headers)> ReadStagedNativeLibraryHeaders(string runtimeIdentifier)
{
    foreach (var path in GetNativeLibraryPaths(runtimeIdentifier))
    {
        FilePath library = $"{artifactsDirectory}/{path}";
        if (!FileExists(library))
            throw new Exception($"Native library not found: {library}");

        var settings = new ProcessSettings
        {
            Arguments = new ProcessArgumentBuilder().Append("-p").AppendQuoted(library.FullPath),
            RedirectStandardOutput = true
        };
        var exitCode = StartProcess("objdump", settings, out var output);
        if (exitCode != 0)
            throw new Exception($"objdump {library} failed with exit code: {exitCode}");

        yield return (library.GetFilename().ToString(), string.Join('\n', output));
    }
}

Task("Test-Unit-Managed")
    .IsDependentOn("Build-Managed")
    .Does(() =>
{
    DotNetTest(solution, CreateTestSettings(
        timeout: TimeSpan.FromMinutes(10),
        filter: "FullyQualifiedName!~SharpDetect.E2ETests"));
});

Task("Test-Unit-Native")
    .IsDependentOn("Clean")
    .Does(() =>
{
    EnsureDirectoryExists(testResultsDirectory);
    DeleteFiles($"{testResultsDirectory}/native-tests-*.xml");

    CMakeConfigure(profilerTestsBuildDirectory,
        "-DSHARPDETECT_BUILD_TESTS=ON",
        $"-DSHARPDETECT_TEST_RESULTS_DIR={MakeAbsolute(Directory(testResultsDirectory)).FullPath}");
    CMakeBuild(profilerTestsBuildDirectory, "SharpDetect.NativeTests");

    RunTool("ctest", $"Native tests (reports in {testResultsDirectory})", profilerTestsBuildDirectory, arguments =>
    {
        arguments.Append("--output-on-failure")
                 .Append("--build-config").Append(configuration);
    });
});

Task("Test-Unit")
    .IsDependentOn("Test-Unit-Managed")
    .IsDependentOn("Test-Unit-Native");

Task("Test-E2E")
    .IsDependentOn("Build-Local-Environment")
    .Does(() =>
{
    DotNetTest("./Tests/SharpDetect.E2ETests/SharpDetect.E2ETests.csproj", CreateTestSettings(timeout: TimeSpan.FromMinutes(20)));
});

Task("Tests")
    .IsDependentOn("Test-Unit")
    .IsDependentOn("Test-E2E");

Task("Validate-Benchmark-Configuration")
    .Does(() =>
{
    if (!configuration.Equals("Release", StringComparison.OrdinalIgnoreCase) && !HasArgument("allow-debug-benchmark"))
        throw new Exception("Benchmark baselines must be measured with --configuration=Release (pass --allow-debug-benchmark to override).");
});

Task("Benchmark")
    .IsDependentOn("Validate-Benchmark-Configuration")
    .IsDependentOn("Build-Local-Environment")
    .Does(() =>
{
    var benchmarkArguments = new ProcessArgumentBuilder()
        .Append("--workload")
        .AppendQuoted(MakeAbsolute(File($"./Samples/PerfWorkload/bin/{configuration}/{sdk}/PerfWorkload.dll")).FullPath);

    foreach (var name in new[] { "iterations", "threads", "warmup", "runs", "output" })
    {
        if (HasArgument(name))
            benchmarkArguments.Append($"--{name}").AppendQuoted(Argument<string>(name));
    }

    DotNetRun("./Tools/SharpDetect.Benchmarks/SharpDetect.Benchmarks.csproj",
        benchmarkArguments,
        new DotNetRunSettings
        {
            Configuration = configuration,
            NoBuild = true
        });
});

Task("Coverage-Report")
    .Does(() =>
{
    const string reportDirectory = testResultsDirectory + "/CoverageReport";
    EnsureDirectoryExists(reportDirectory);

    RunTool("dotnet", "ReportGenerator", workingDirectory: null, arguments =>
    {
        arguments.Append("tool")
                 .Append("run")
                 .Append("reportgenerator")
                 .Append($"-reports:{testResultsDirectory}/**/coverage.cobertura.xml")
                 .Append($"-targetdir:{reportDirectory}")
                 .Append("-reporttypes:Html;MarkdownSummaryGithub");
    });

    Information($"Coverage report generated in: {reportDirectory}");
});

Task("CI-Pack")
    .Does(() =>
{
    EnsureDirectoryExists(artifactsDirectory);

    DotNetPack(cliProject, new DotNetPackSettings
    {
        Configuration = configuration,
        OutputDirectory = artifactsDirectory,
        MSBuildSettings = CreateMSBuildSettings()
    });

    Information($"Package created in: {artifactsDirectory}");
    var packages = GetFiles($"{artifactsDirectory}/*.nupkg");
    foreach (var package in packages)
        Information($"  - {package.GetFilename()}");
});

Task("CI-Pack-Verified")
    .IsDependentOn("Verify-Native-Compatibility")
    .IsDependentOn("CI-Pack")
    .Does(() =>
{
    var packagePath = $"{artifactsDirectory}/SharpDetect.{version}.nupkg";
    if (!System.IO.File.Exists(packagePath))
        throw new Exception($"Expected package not found: {packagePath}");

    using var archive = System.IO.Compression.ZipFile.OpenRead(packagePath);
    var entries = archive.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
    var missing = supportedRuntimeIdentifiers
        .SelectMany(GetNativeLibraryPaths)
        .Select(path => $"tools/{sdk}/any/{path}")
        .Where(entry => !entries.Contains(entry))
        .ToList();

    if (missing.Count > 0)
        throw new Exception($"Native libraries missing in {packagePath}:{Environment.NewLine}  {string.Join($"{Environment.NewLine}  ", missing)}");

    Information($"Verified native libraries for {string.Join(", ", supportedRuntimeIdentifiers)} in {packagePath}");
});

await RunTargetAsync(target);

// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Text.RegularExpressions;
using SharpDetect.E2ETests.Utils;
using SharpDetect.Plugins.Descriptors.Methods;
using Xunit;
using Xunit.Abstractions;

namespace SharpDetect.E2ETests;

[Collection(CollectionName)]
public class CommandLineTests : IDisposable
{
    public const string CollectionName = "E2E_CommandLineTests";
    private const string Sdk = "net10.0";

    private readonly ITestOutputHelper _testOutput;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("sharpdetect-cli-");

    public CommandLineTests(ITestOutputHelper testOutput)
    {
        _testOutput = testOutput;
    }

    [Fact]
    public async Task PassThroughArguments_ReachTargetAsSeparateArguments()
    {
        // Arrange
        var echoFile = Path.Combine(_directory.FullName, "echo.txt");

        // Act
        var result = await CliRunner.RunAsync(
            ["run", "-t", CliRunner.GetSubjectPath(Sdk), "--no-report", "--", "Test_EchoArguments", echoFile, "two words", "--flag", "--", ""],
            _testOutput);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["two words", "--flag", "--", ""], await File.ReadAllLinesAsync(echoFile));
        Assert.Null(result.ReportPath);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfigurationFileArguments_ReachTargetAsSeparateArguments(bool useArrayForm)
    {
        // Arrange
        var echoFile = Path.Combine(_directory.FullName, "echo.txt").Replace('\\', '/');
        var args = useArrayForm
            ? $$"""[ "Test_EchoArguments", "{{echoFile}}", "two words", "--flag" ]"""
            : $$"""
              "Test_EchoArguments \"{{echoFile}}\" \"two words\" --flag"
              """;
        var configurationFile = WriteConfiguration(
            $$"""
            {
              "Target": {
                "Path": "{{CliRunner.GetSubjectPath(Sdk).Replace('\\', '/')}}",
                "Args": {{args}}
              },
              "Analysis": { "PluginName": "FastTrack", "RenderReport": false }
            }
            """);

        // Act
        var result = await CliRunner.RunAsync(["run", configurationFile], _testOutput);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["two words", "--flag"], await File.ReadAllLinesAsync(echoFile));
    }

    [Fact]
    public async Task ConfigurationFile_PathsAreRelativeToTheFile()
    {
        // Arrange
        var configurationDirectory = _directory.CreateSubdirectory("config");
        configurationDirectory.CreateSubdirectory("work");
        var subjectPath = Path.GetRelativePath(configurationDirectory.FullName, CliRunner.GetSubjectPath(Sdk)).Replace('\\', '/');
        var configurationFile = Path.Combine(configurationDirectory.FullName, "sharpdetect.json");
        await File.WriteAllTextAsync(
            configurationFile,
            $$"""
            {
              "Target": {
                "Path": "{{subjectPath}}",
                "Args": [ "Test_EchoArguments", "echo.txt", "x" ],
                "WorkingDirectory": "work"
              },
              "Analysis": { "PluginName": "FastTrack", "RenderReport": true, "ReportsFolder": "reports" }
            }
            """);

        // Act
        var result = await CliRunner.RunAsync(["run", configurationFile], _testOutput);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["x"], await File.ReadAllLinesAsync(Path.Combine(configurationDirectory.FullName, "work", "echo.txt")));
        Assert.NotNull(result.ReportPath);
        Assert.Equal(Path.Combine(configurationDirectory.FullName, "reports"), Path.GetDirectoryName(result.ReportPath));
        Assert.True(File.Exists(result.ReportPath));
    }

    [Fact]
    public async Task ConfigurationFile_DefaultsToTheInvokingDirectory()
    {
        // Arrange
        var echoFileName = $"echo-{Guid.NewGuid():N}.txt";
        var echoFile = Path.Combine(Directory.GetCurrentDirectory(), echoFileName);
        var configurationFile = WriteConfiguration(
            $$"""
            {
              "Target": {
                "Path": "{{CliRunner.GetSubjectPath(Sdk).Replace('\\', '/')}}",
                "Args": [ "Test_EchoArguments", "{{echoFileName}}", "x" ]
              },
              "Analysis": { "PluginName": "FastTrack", "RenderReport": true }
            }
            """);

        try
        {
            // Act
            var result = await CliRunner.RunAsync(["run", configurationFile], _testOutput);
            DeleteReport(result);

            // Assert
            Assert.Equal(0, result.ExitCode);
            Assert.True(File.Exists(echoFile), "The target did not run in the invoking directory.");
            Assert.Equal(Directory.GetCurrentDirectory(), Path.GetDirectoryName(result.ReportPath));
        }
        finally
        {
            File.Delete(echoFile);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfigurationFile_ReportOptionsOverrideTheFile(bool noReport)
    {
        // Arrange
        var reportPath = Path.Combine(_directory.FullName, "custom", "race.html");
        var configurationFile = WriteConfiguration(
            $$"""
            {
              "Target": {
                "Path": "{{CliRunner.GetSubjectPath(Sdk).Replace('\\', '/')}}",
                "Args": [ "Test_DataRace_ReferenceType_Static_ReadWriteRace" ]
              },
              "Analysis": { "PluginName": "FastTrack", "RenderReport": true, "ReportsFolder": "reports" }
            }
            """);

        // Act
        string[] reportOptions = noReport ? ["--no-report"] : ["--report", reportPath];
        var result = await CliRunner.RunAsync(["run", configurationFile, "-v", "quiet", .. reportOptions], _testOutput);

        // Assert
        Assert.Equal(5, result.ExitCode);
        Assert.False(Directory.Exists(Path.Combine(_directory.FullName, "reports")));
        if (noReport)
        {
            Assert.Null(result.ReportPath);
            Assert.False(File.Exists(reportPath));
        }
        else
        {
            Assert.Equal(reportPath, result.ReportPath);
            Assert.True(File.Exists(reportPath));
        }
    }

    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public async Task MethodDescriptors_AreFoundInEveryRuntime(string sdk)
    {
        // Arrange
        var assemblyNames = SynchronizationMethodDescriptors.GetAllMethods()
            .Select(descriptor => descriptor.DeclaringAssemblyName)
            .Distinct();
        var errorFile = Path.Combine(_directory.FullName, "stderr.txt").Replace('\\', '/');
        var configurationFile = WriteConfiguration(
            $$"""
            {
              "Target": {
                "Path": "{{CliRunner.GetSubjectPath(sdk).Replace('\\', '/')}}",
                "Args": [ "Test_LoadAssemblies", "{{string.Join("\", \"", assemblyNames)}}" ],
                "RedirectInputOutput": { "StderrFilePath": "{{errorFile}}" }
              },
              "Analysis": { "PluginName": "FastTrack", "RenderReport": false }
            }
            """);

        // Act
        var result = await CliRunner.RunAsync(["run", configurationFile], _testOutput);
        var profilerWarnings = await File.ReadAllTextAsync(errorFile);
        _testOutput.WriteLine(profilerWarnings);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(profilerWarnings);
    }

    [Fact]
    public async Task Summary_MatchesTheReport()
    {
        // Arrange
        var reportPath = Path.Combine(_directory.FullName, "race.html");

        // Act
        var result = await CliRunner.RunAsync(
            ["run", "-t", CliRunner.GetSubjectPath(Sdk), "--report", reportPath, "--", "Test_DataRace_ReferenceType_Static_ReadWriteRace"],
            _testOutput);

        // Assert
        Assert.Equal(5, result.ExitCode);
        var headline = Regex.Match(result.Error, @"^FastTrack: (\d+ data races? in \d+ fields?)\r?$", RegexOptions.Multiline);
        Assert.True(headline.Success, "The summary headline is missing.");
        Assert.Contains(headline.Groups[1].Value, await File.ReadAllTextAsync(reportPath));
        var target = Regex.Match(result.Error, @"^  1\. \S+\.Test_DataRace_ReferenceType_Static  \((\d+ races?)\)\r?$", RegexOptions.Multiline);
        Assert.True(target.Success, "The summary does not list the racy field.");
        Assert.Contains($">{target.Groups[1].Value}<", await File.ReadAllTextAsync(reportPath));
        Assert.Contains($"Report: {reportPath}", result.Error);
        Assert.DoesNotContain("Report:", result.Output);
    }

    [Fact]
    public async Task Summary_IsPrintedWhenTheReportCannotBeWritten()
    {
        // Arrange
        var reportPath = Path.Combine(_directory.FullName, "taken.html");
        Directory.CreateDirectory(reportPath);

        // Act
        var result = await CliRunner.RunAsync(
            ["run", "-t", CliRunner.GetSubjectPath(Sdk), "--report", reportPath, "--", "Test_DataRace_ReferenceType_Static_ReadWriteRace"],
            _testOutput);

        // Assert
        Assert.Equal(2, result.ExitCode);
        Assert.Matches(@"(?m)^FastTrack: \d+ data races? in \d+ fields?\r?$", result.Error);
        Assert.Null(result.ReportPath);
    }

    [Fact]
    public async Task Suppressions_MatchingRule_HidesTheRace()
    {
        // Arrange
        var reportPath = Path.Combine(_directory.FullName, "race.html");
        var suppressionFile = WriteFile(
            "suppressions.json",
            """
            {
              "DataRace": [
                { "Field": "*.Test_DataRace_ReferenceType_Static", "Justification": "Known <race>" },
                { "Field": "*.Test_DataRace_ReferenceType" }
              ]
            }
            """);

        // Act
        var result = await CliRunner.RunAsync(
            ["run", "-t", CliRunner.GetSubjectPath(Sdk), "--suppressions", suppressionFile, "--report", reportPath, "--", "Test_DataRace_ReferenceType_Static_ReadWriteRace"],
            _testOutput);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"(?m)^FastTrack: No data races detected \(\d+ suppressed\)\r?$", result.Error);
        var report = await File.ReadAllTextAsync(reportPath);
        Assert.Contains("Every detected data race matches a suppression.", report);
        Assert.DoesNotContain("appear properly synchronized", report);
        Assert.Contains("Known &lt;race&gt;", report);
        Assert.Contains("Matched nothing in this run", report);
    }

    [Fact]
    public async Task Suppressions_OtherField_KeepsTheRace()
    {
        // Arrange
        var suppressionFile = WriteFile(
            "suppressions.json",
            """{ "DataRace": [ { "Field": "*.Test_DataRace_ReferenceType" } ] }""");

        // Act
        var result = await CliRunner.RunAsync(
            ["run", "-t", CliRunner.GetSubjectPath(Sdk), "--suppressions", suppressionFile, "--no-report", "--", "Test_DataRace_ReferenceType_Static_ReadWriteRace"],
            _testOutput);

        // Assert
        Assert.Equal(5, result.ExitCode);
        Assert.Matches(@"(?m)^FastTrack: \d+ data races? in 1 field\r?$", result.Error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Suppressions_ConfigurationFileAndOption_AreCombined(bool matchingRuleInConfigurationFile)
    {
        // Arrange
        const string matchingRule = """{ "DataRace": [ { "Field": "*.Test_DataRace_ReferenceType_Static" } ] }""";
        const string otherRule = """{ "DataRace": [ { "Field": "Other.Field" } ] }""";
        WriteFile("configured.json", matchingRuleInConfigurationFile ? matchingRule : otherRule);
        var additionalFile = WriteFile("additional.json", matchingRuleInConfigurationFile ? otherRule : matchingRule);
        var configurationFile = WriteConfiguration(
            $$"""
            {
              "Target": {
                "Path": "{{CliRunner.GetSubjectPath(Sdk).Replace('\\', '/')}}",
                "Args": [ "Test_DataRace_ReferenceType_Static_ReadWriteRace" ]
              },
              "Analysis": { "PluginName": "FastTrack", "SuppressionFiles": [ "configured.json" ] }
            }
            """);

        // Act
        var result = await CliRunner.RunAsync(["run", configurationFile, "--suppressions", additionalFile], _testOutput);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("suppressed)", result.Error);
    }

    [Fact]
    public async Task Suppressions_InvalidFile_IsAConfigurationError()
    {
        // Arrange
        var suppressionFile = WriteFile("suppressions.json", """{ "DataRace": [ { "Justification": "Known" } ] }""");

        // Act
        var result = await CliRunner.RunAsync(
            ["run", "-t", CliRunner.GetSubjectPath(Sdk), "--suppressions", suppressionFile, "--no-report"],
            _testOutput);

        // Assert
        Assert.Equal(3, result.ExitCode);
        Assert.Contains(suppressionFile, result.Error);
    }

    private string WriteConfiguration(string json) => WriteFile("sharpdetect.json", json);

    private string WriteFile(string name, string json)
    {
        var path = Path.Combine(_directory.FullName, name);
        File.WriteAllText(path, json);
        return path;
    }

    private static void DeleteReport(CliRunResult result)
    {
        if (result.ReportPath is { } reportPath && File.Exists(reportPath))
            File.Delete(reportPath);
    }

    public void Dispose()
    {
        _directory.Delete(recursive: true);
    }
}

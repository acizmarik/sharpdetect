// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Configuration;
using SharpDetect.Worker.Configuration;
using Xunit;

namespace SharpDetect.Cli.Tests;

public sealed class SuppressionFileLoaderTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("sharpdetect-suppressions-");

    [Fact]
    public void Load_WithoutFiles_ReturnsNoRules()
    {
        Assert.Empty(SuppressionFileLoader.Load([]).DataRace);
    }

    [Fact]
    public void Load_SeveralFiles_ReturnsRulesInOrder()
    {
        var first = WriteFile(
            """
            {
              // Comments and trailing commas are allowed
              "DataRace": [
                { "Field": "MyApp.Stats.Count", "Justification": "Approximate counter" },
                { "Field": "MyApp.Cache`1.*" },
              ]
            }
            """);
        var second = WriteFile("""{ "DataRace": [ { "Field": "MyApp.Legacy.*" } ] }""");

        var configuration = SuppressionFileLoader.Load([first, second]);

        Assert.Equal(
            [
                new SuppressionRule(Field: "MyApp.Stats.Count", Justification: "Approximate counter"),
                new SuppressionRule(Field: "MyApp.Cache`1.*"),
                new SuppressionRule(Field: "MyApp.Legacy.*")
            ],
            configuration.DataRace.AsEnumerable());
    }

    [Theory]
    [InlineData("""{ "DataRace": [ { "Feild": "MyApp.Stats.Count" } ] }""", "Feild")]
    [InlineData("""{ "DataRaces": [] }""", "DataRaces")]
    [InlineData("""{ "DataRace": [ { "Field": "A.B" }, { "Justification": "Known" } ] }""", "DataRace[1] must specify")]
    [InlineData("""{ "DataRace": [ null ] }""", "DataRace[0] must specify")]
    [InlineData("""{ "DataRace": [ { "Field": "A.B", "Method": "A.C" } ] }""", "Method")]
    [InlineData("""{ "DataRace": [ { "Field": " " } ] }""", "DataRace[0] contains an empty name")]
    [InlineData("null", "does not contain a JSON object")]
    [InlineData("{", "Path: $")]
    public void Load_InvalidFile_NamesTheFileAndTheProblem(string json, string problem)
    {
        var path = WriteFile(json);

        var exception = Assert.Throws<ArgumentException>(() => SuppressionFileLoader.Load([path]));

        Assert.Contains(path, exception.Message);
        Assert.Contains(problem, exception.Message);
    }

    private string WriteFile(string content)
    {
        var path = Path.Combine(_directory.FullName, $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}

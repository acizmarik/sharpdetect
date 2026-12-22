// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;
using System.Text.Json;
using SharpDetect.Core.Configuration;
using SharpDetect.Worker.Commands;

namespace SharpDetect.Worker.Configuration;

public static class SuppressionFileLoader
{
    public static SuppressionsConfiguration Load(IEnumerable<string> paths)
        => new() { DataRace = [.. paths.SelectMany(path => Load(path).DataRace)] };

    private static SuppressionsConfiguration Load(string path)
    {
        try
        {
            var configuration = JsonSerializer.Deserialize<SuppressionsConfiguration>(
                File.ReadAllText(path),
                CommandDeserializer.JsonSerializerOptions) ?? throw new JsonException("The file does not contain a JSON object.");
            Validate(configuration.DataRace, nameof(SuppressionsConfiguration.DataRace));
            return configuration;
        }
        catch (JsonException exception)
        {
            throw new ArgumentException($"Could not parse suppression file \"{path}\": {CommandDeserializer.Describe(exception)}", exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ArgumentException($"Could not read suppression file \"{path}\": {exception.Message}", exception);
        }
    }

    private static void Validate(ImmutableArray<SuppressionRule> rules, string section)
    {
        foreach (var (index, rule) in rules.Index())
        {
            if (rule is null or { Field: null })
                throw new JsonException($"Rule {section}[{index}] must specify \"{nameof(SuppressionRule.Field)}\".");

            if (string.IsNullOrWhiteSpace(rule.Field))
                throw new JsonException($"Rule {section}[{index}] contains an empty name.");
        }
    }
}

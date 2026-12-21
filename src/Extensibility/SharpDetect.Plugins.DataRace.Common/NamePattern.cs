// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Text.RegularExpressions;

namespace SharpDetect.Plugins.DataRace.Common;

public sealed class NamePattern
{
    private readonly Regex _regex;

    public NamePattern(string pattern)
    {
        var expression = string.Join(".*", Normalize(pattern).Split('*').Select(Regex.Escape));
        _regex = new Regex(
            $@"\A{expression}\z",
            RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.NonBacktracking);
    }

    public bool IsMatch(string name) => _regex.IsMatch(Normalize(name));

    // Reports separate nested types with '/', which users tend to write as '.'
    private static string Normalize(string name) => name.Replace('/', '.');
}

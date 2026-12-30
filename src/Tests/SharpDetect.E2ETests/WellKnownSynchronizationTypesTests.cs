// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using SharpDetect.E2ETests.Utils;
using SharpDetect.Plugins.DataRace.Common;
using Xunit;

namespace SharpDetect.E2ETests;

public class WellKnownSynchronizationTypesTests
{
    [Theory]
    [MemberData(nameof(SdkVersions.All), MemberType = typeof(SdkVersions))]
    public void WellKnownSynchronizationTypes_ExistInEveryRuntime(string sdk)
    {
        // Arrange
        var expected = WellKnownSynchronizationTypes.All.Where(type => type.StartsWith("System.", StringComparison.Ordinal));

        // Act
        var declared = GetRuntimeAssemblies(sdk).SelectMany(ReadTypeNames).ToHashSet();

        // Assert
        Assert.Empty(expected.Except(declared));
    }

    private static string[] GetRuntimeAssemblies(string sdk)
    {
        var versionPrefix = sdk["net".Length..] + ".";
        var runtimes = Directory.GetParent(Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory()))!;
        var runtime = runtimes.EnumerateDirectories().First(directory => directory.Name.StartsWith(versionPrefix, StringComparison.Ordinal));
        return Directory.GetFiles(runtime.FullName, "System.*.dll");
    }

    private static IEnumerable<string> ReadTypeNames(string assemblyPath)
    {
        using var peReader = new PEReader(File.OpenRead(assemblyPath));
        if (!peReader.HasMetadata)
            yield break;

        var metadata = peReader.GetMetadataReader();
        foreach (var handle in metadata.TypeDefinitions)
            yield return GetFullName(metadata, handle);
    }

    private static string GetFullName(MetadataReader metadata, TypeDefinitionHandle handle)
    {
        var type = metadata.GetTypeDefinition(handle);
        var name = metadata.GetString(type.Name);
        return type.IsNested
            ? $"{GetFullName(metadata, type.GetDeclaringType())}+{name}"
            : $"{metadata.GetString(type.Namespace)}.{name}";
    }
}

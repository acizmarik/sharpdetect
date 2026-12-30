// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.CodeAnalysis;
using dnlib.DotNet;

namespace SharpDetect.Loader.Services;

// References carry only an assembly name, which another process can use for a different copy
internal sealed class ProcessAssemblies
{
    private readonly Dictionary<string, AssemblyDef> _assemblies = [];
    private readonly AssemblyResolver _assemblyResolver;

    public ModuleCreationOptions CreationOptions { get; }

    public ProcessAssemblies()
    {
        var moduleContext = ModuleDef.CreateModuleContext();
        CreationOptions = new ModuleCreationOptions
        {
            Context = moduleContext,
            TryToLoadPdbFromDisk = false
        };
        _assemblyResolver = (AssemblyResolver)moduleContext.AssemblyResolver;
        _assemblyResolver.UseGAC = false;
        _assemblyResolver.EnableFrameworkRedirect = false;
        _assemblyResolver.FindExactMatch = false;
    }

    public bool TryGet(string path, [NotNullWhen(true)] out AssemblyDef? assembly)
        => _assemblies.TryGetValue(path, out assembly);

    public void Add(string path, AssemblyDef assembly)
    {
        _assemblies.Add(path, assembly);
        _assemblyResolver.AddToCache(assembly);
    }
}

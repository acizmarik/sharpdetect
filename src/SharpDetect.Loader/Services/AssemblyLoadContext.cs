// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using dnlib.DotNet;
using Microsoft.Extensions.Logging;
using OperationResult;
using SharpDetect.Core.Loader;
using static OperationResult.Helpers;

namespace SharpDetect.Loader.Services;

internal class AssemblyLoadContext : IAssemblyLoadContext
{
    private readonly Dictionary<uint, ProcessAssemblies> _assembliesByProcess;
    private readonly ILogger<AssemblyLoadContext> _logger;

    public AssemblyLoadContext(ILogger<AssemblyLoadContext> logger)
    {
        _logger = logger;
        _assembliesByProcess = new();
    }

    public Result<AssemblyDef, AssemblyLoadErrorType> LoadAssemblyFromPath(uint processId, string path)
    {
        var assemblies = GetProcessAssemblies(processId);
        if (assemblies.TryGet(path, out var assembly))
            return Ok(assembly);

        try
        {
            if (!Path.IsPathFullyQualified(path))
                return Error(AssemblyLoadErrorType.InvalidPath);

            assembly = AssemblyDef.Load(path, assemblies.CreationOptions);
            assemblies.Add(path, assembly);
            return Ok(assembly);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred during loading assembly from path: {Path}", path);
            return Error(AssemblyLoadErrorType.ErrorDuringLoading);
        }
    }

    public Result<AssemblyDef, AssemblyLoadErrorType> LoadAssemblyFromStream(uint processId, Stream stream, string virtualPath)
    {
        var assemblies = GetProcessAssemblies(processId);
        if (assemblies.TryGet(virtualPath, out var assembly))
            return Ok(assembly);

        try
        {
            assembly = AssemblyDef.Load(stream, assemblies.CreationOptions);
            assemblies.Add(virtualPath, assembly);
            return Ok(assembly);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred during loading assembly from stream with virtual path: {Path}", virtualPath);
            return Error(AssemblyLoadErrorType.ErrorDuringLoading);
        }
    }

    private ProcessAssemblies GetProcessAssemblies(uint processId)
    {
        if (!_assembliesByProcess.TryGetValue(processId, out var assemblies))
        {
            assemblies = new ProcessAssemblies();
            _assembliesByProcess.Add(processId, assemblies);
        }

        return assemblies;
    }
}

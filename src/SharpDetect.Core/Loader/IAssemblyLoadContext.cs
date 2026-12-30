// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using dnlib.DotNet;
using OperationResult;

namespace SharpDetect.Core.Loader;

public interface IAssemblyLoadContext
{
    Result<AssemblyDef, AssemblyLoadErrorType> LoadAssemblyFromPath(uint processId, string path);
    Result<AssemblyDef, AssemblyLoadErrorType> LoadAssemblyFromStream(uint processId, Stream stream, string virtualPath);
}

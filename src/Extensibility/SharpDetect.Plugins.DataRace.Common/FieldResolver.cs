// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using dnlib.DotNet;
using Microsoft.Extensions.Logging;
using SharpDetect.Core.Events.Profiler;
using SharpDetect.Core.Metadata;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace SharpDetect.Plugins.DataRace.Common;

public sealed class FieldResolver(IMetadataContext metadataContext, ILogger logger)
{
    private const string LambdaCacheFieldNamePrefix = "<>9__";
    private const string RegexRunnerTypeName = "System.Text.RegularExpressions.RegexRunner";
    private readonly record struct ResolvedFieldInfo(FieldDef FieldDef, FieldFlags Flags);
    private readonly Dictionary<FieldDefOrRef, ResolvedFieldInfo?> _resolvedFields = [];
    private TypeRef? _threadStaticAttributeTypeRef;
    private TypeRef? _compilerGeneratedAttributeTypeRef;
    private TypeRef? _multicastDelegateTypeRef;
    private TypeRef? _asyncStateMachineTypeRef;
    private TypeRef? _taskTypeRef;
    private TypeRef? _continuationTypeRef;

    public bool TryResolve(
        uint processId,
        ModuleId moduleId,
        MdToken fieldToken,
        out FieldDef? fieldDef,
        out FieldFlags fieldFlags)
    {
        var fieldDefOrRef = new FieldDefOrRef(processId, moduleId, fieldToken);

        if (_resolvedFields.TryGetValue(fieldDefOrRef, out var cached))
        {
            if (cached is not { } cachedInfo)
            {
                fieldDef = null;
                fieldFlags = FieldFlags.None;
                return false;
            }

            fieldDef = cachedInfo.FieldDef;
            fieldFlags = cachedInfo.Flags;
            return true;
        }

        var resolver = metadataContext.GetResolver(processId);
        var resolveResult = resolver.ResolveField(processId, moduleId, fieldToken);

        if (resolveResult.IsError)
        {
            if (resolveResult.Error != MetadataResolverErrorType.ModuleDynamicallyGenerated)
            {
                logger.LogWarning(
                    "Skipping analysis of field with token={FieldToken} in module {ModuleId} because it could not be resolved",
                    fieldToken.Value,
                    moduleId);
            }

            _resolvedFields.Add(fieldDefOrRef, null);
            fieldDef = null;
            fieldFlags = FieldFlags.None;
            return false;
        }

        fieldDef = resolveResult.Value;
        fieldFlags = ComputeFieldFlags(fieldDef);

        _resolvedFields.Add(fieldDefOrRef, new ResolvedFieldInfo(fieldDef, fieldFlags));
        return true;
    }

    private const FieldFlags ExcludeFromAnalysisMask =
        FieldFlags.IsReadOnly |
        FieldFlags.IsThreadStatic |
        FieldFlags.IsAsyncStateMachineInternalField |
        FieldFlags.IsTaskOrContinuationInternalField |
        FieldFlags.IsCompilerGeneratedDelegateCache |
        FieldFlags.IsSynchronizationTypeInternalField |
        FieldFlags.IsRegexRunnerField;

    public static bool ShouldExcludeFromAnalysis(
        FieldFlags flags,
        IDataRacePluginConfiguration configuration)
    {
        return (flags & ExcludeFromAnalysisMask) != 0;
    }

    public static bool CanOrderThreads(FieldFlags flags)
        => (flags & FieldFlags.IsNonOrderingField) == 0;

    private FieldFlags ComputeFieldFlags(FieldDef fieldDef)
    {
        var flags = FieldFlags.None;

        if (IsFieldReadonly(fieldDef))
            flags |= FieldFlags.IsReadOnly;

        if (IsFieldThreadStatic(fieldDef))
            flags |= FieldFlags.IsThreadStatic;

        if (IsFieldInternalTaskStateMachineField(fieldDef))
            flags |= FieldFlags.IsAsyncStateMachineInternalField;

        if (IsFieldInternalTaskOrContinuationField(fieldDef))
            flags |= FieldFlags.IsTaskOrContinuationInternalField;

        if (IsFieldDelegateCacheInCompilerGeneratedType(fieldDef))
            flags |= FieldFlags.IsCompilerGeneratedDelegateCache;

        if (IsFieldInternalSynchronizationTypeField(fieldDef))
            flags |= FieldFlags.IsSynchronizationTypeInternalField;

        if (IsRegexRunnerField(fieldDef))
            flags |= FieldFlags.IsRegexRunnerField;

        if (IsNonOrderingField(fieldDef))
            flags |= FieldFlags.IsNonOrderingField;

        return flags;
    }

    private bool HasCompilerGeneratedAttribute(IHasCustomAttribute member, ModuleDef module)
    {
        _compilerGeneratedAttributeTypeRef ??= module.CorLibTypes.GetTypeRef(
            @namespace: "System.Runtime.CompilerServices",
            name: "CompilerGeneratedAttribute");

        var comparer = new SigComparer();
        return member.CustomAttributes.Any(a => comparer.Equals(a.AttributeType, _compilerGeneratedAttributeTypeRef));
    }

    private static bool IsFieldReadonly(FieldDef fieldDef)
    {
        return fieldDef.IsInitOnly || fieldDef.IsLiteral;
    }

    private bool IsFieldThreadStatic(FieldDef fieldDef)
    {
        _threadStaticAttributeTypeRef ??= fieldDef.ModuleOrThrow.CorLibTypes
            .GetTypeRef(@namespace: "System", name: "ThreadStaticAttribute");

        var comparer = new SigComparer();
        return fieldDef.CustomAttributes.Any(a =>
            comparer.Equals(a.AttributeType, _threadStaticAttributeTypeRef));
    }

    private bool IsFieldInternalTaskStateMachineField(FieldDef fieldDef)
    {
        _asyncStateMachineTypeRef ??= fieldDef.ModuleOrThrow.CorLibTypes
            .GetTypeRef(@namespace: "System.Runtime.CompilerServices", name: "IAsyncStateMachine");

        var comparer = new SigComparer();
        return fieldDef.DeclaringTypeOrThrow.HasInterfaces && fieldDef.DeclaringTypeOrThrow.Interfaces.Any(i =>
            comparer.Equals(i.Interface, _asyncStateMachineTypeRef));
    }

    private bool IsFieldInternalTaskOrContinuationField(FieldDef fieldDef)
    {
        _taskTypeRef ??= fieldDef.ModuleOrThrow.CorLibTypes
            .GetTypeRef(@namespace: "System.Threading.Tasks", name: "Task");
        _continuationTypeRef ??= fieldDef.ModuleOrThrow.CorLibTypes
            .GetTypeRef(@namespace: "System.Threading.Tasks", name: "TaskContinuation");

        var comparer = new SigComparer();
        ITypeDefOrRef? current = fieldDef.DeclaringTypeOrThrow;
        while (current != null)
        {
            if (comparer.Equals(current, _taskTypeRef) ||
                comparer.Equals(current, _continuationTypeRef))
                return true;

            current = current.ResolveTypeDef()?.BaseType;
        }

        return false;
    }

    private bool IsFieldDelegateCacheInCompilerGeneratedType(FieldDef fieldDef)
    {
        var declaringType = fieldDef.DeclaringTypeOrThrow;
        if (fieldDef.IsInitOnly ||
            !declaringType.IsNested ||
            declaringType.HasInterfaces)
        {
            return false;
        }

        if (!fieldDef.IsStatic && !IsLambdaCacheField(fieldDef))
            return false;

        if (!HasCompilerGeneratedAttribute(declaringType, fieldDef.ModuleOrThrow))
            return false;

        _multicastDelegateTypeRef ??= fieldDef.ModuleOrThrow.CorLibTypes
            .GetTypeRef(@namespace: "System", name: "MulticastDelegate");

        var sigComparer = new SigComparer();
        var fieldType = fieldDef.FieldType.ToTypeDefOrRef();
        while (fieldType != null)
        {
            if (sigComparer.Equals(fieldType, _multicastDelegateTypeRef))
                return true;

            fieldType = fieldType.ResolveTypeDef()?.BaseType;
        }

        return false;
    }

    private static bool IsFieldInternalSynchronizationTypeField(FieldDef fieldDef)
    {
        for (var type = fieldDef.DeclaringType; type != null; type = type.DeclaringType)
        {
            if (WellKnownSynchronizationTypes.All.Contains(type.ReflectionFullName))
                return true;
        }

        return false;
    }

    private static bool IsNonOrderingField(FieldDef fieldDef)
    {
        return WellKnownSynchronizationTypes.NonOrderingFields.Contains(
            (fieldDef.DeclaringTypeOrThrow.ReflectionFullName, fieldDef.Name.String));
    }

    // Generated regexes access these fields from user code. Regex lends each runner to one thread at a time
    private static bool IsRegexRunnerField(FieldDef fieldDef)
    {
        var declaringType = fieldDef.DeclaringTypeOrThrow;
        return declaringType.FullName == RegexRunnerTypeName ||
               declaringType.BaseType?.FullName == RegexRunnerTypeName;
    }

    private static bool IsLambdaCacheField(FieldDef fieldDef)
    {
        return fieldDef.Name.String.StartsWith(LambdaCacheFieldNamePrefix, StringComparison.Ordinal);
    }
}


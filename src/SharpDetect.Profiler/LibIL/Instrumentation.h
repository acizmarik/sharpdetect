// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

#pragma once

#include <atomic>
#include <deque>
#include <functional>
#include <string>
#include <unordered_map>
#include <vector>

#include "cor.h"
#include "corprof.h"

#include "../LibIPC/Client.h"
#include "FieldAccessIntrinsics.h"
#include "ILRewriter.h"
#include "InjectedMethods.h"
#include "ModuleDef.h"

namespace LibProfiler
{
	static constexpr COR_SIGNATURE g_ObjectTypeSignature[] = { ELEMENT_TYPE_OBJECT };

	constexpr UINT64 VolatileStoreCompletedMarkOffset = 1;
	constexpr UINT64 VolatileStoreMarksCount = 2;

	enum class FieldsAccessInstrumentation
	{
		None,
		InstanceAtomics,
		All
	};

	bool ShouldSkipInstrumentation(
		IN const ModuleDef& moduleDef,
		IN const std::vector<std::string>& skipInstrumentationForAssemblies);

	bool IsSynchronizationType(
		IN const ModuleDef& moduleDef,
		IN mdTypeDef typeDef,
		IN const std::vector<std::string>& synchronizationTypes);

	HRESULT PatchMethodBody(
		IN ICorProfilerInfo& corProfilerInfo,
		IN LibIPC::Client& client,
		IN UINT64 threadId,
		IN const ModuleDef& moduleDef,
		IN mdMethodDef mdMethodDef,
		IN const std::unordered_map<mdToken, mdToken>& tokensToPatch,
		IN const InjectedMethodsMap& injectedMethods,
		IN const FieldAccessIntrinsicsMap& fieldAccessIntrinsics,
		IN FieldsAccessInstrumentation fieldsAccessInstrumentation,
		IN BOOL enableStackTraceCollection,
		IN const std::vector<std::string>& stackTraceFieldPatterns);

	HRESULT CreateManagedWrapperMethod(
		IN ICorProfilerInfo& corProfilerInfo,
		IN ModuleDef& moduleDef,
		IN mdTypeDef mdTypeDef,
		IN mdMethodDef mdWrappedMethodDef,
		OUT mdMethodDef& mdWrapperMethodDef,
		OUT std::string& wrapperMethodName);

	HRESULT InstrumentStaticFieldAccess(
		IN ICorProfilerInfo& corProfilerInfo,
		IN LibIPC::Client& client,
		IN UINT64 threadId,
		IN ILRewriter& rewriter,
		IN ILInstr* currentInstruction,
		IN UINT64 instrumentationMark,
		IN const ModuleDef& moduleDef,
		IN mdMethodDef mdMethodDef,
		IN const InjectedMethodsMap& injectedMethods,
		IN BOOL enableStackTraceCollection,
		IN const std::vector<std::string>& stackTraceFieldPatterns,
		OUT ILInstr** nextInstruction);

	HRESULT InstrumentFieldAccessIntrinsic(
		IN ICorProfilerInfo& corProfilerInfo,
		IN LibIPC::Client& client,
		IN UINT64 threadId,
		IN ILRewriter& rewriter,
		IN ILInstr* callInstruction,
		IN ILInstr* addressInstruction,
		IN FieldAccessIntrinsicKind intrinsicKind,
		IN UINT16 importedLocalsCount,
		IN std::vector<std::pair<PCCOR_SIGNATURE, ULONG>>& addedLocals,
		IN std::deque<std::vector<BYTE>>& ownedSignatures,
		IN UINT64 instrumentationMark,
		IN const ModuleDef& moduleDef,
		IN mdMethodDef mdMethodDef,
		IN const InjectedMethodsMap& injectedMethods,
		IN BOOL enableStackTraceCollection,
		IN const std::vector<std::string>& stackTraceFieldPatterns,
		OUT ILInstr** lastInstruction);

	HRESULT InstrumentInstanceFieldAccess(
		IN ICorProfilerInfo& corProfilerInfo,
		IN LibIPC::Client& client,
		IN UINT64 threadId,
		IN ILRewriter& rewriter,
		IN ILInstr* currentInstruction,
		IN UINT16 importedLocalsCount,
		IN std::vector<std::pair<PCCOR_SIGNATURE, ULONG>>& addedLocals,
		IN std::deque<std::vector<BYTE>>& ownedSignatures,
		IN UINT64 instrumentationMark,
		IN const ModuleDef& moduleDef,
		IN mdMethodDef mdMethodDef,
		IN const InjectedMethodsMap& injectedMethods,
		IN BOOL enableStackTraceCollection,
		IN const std::vector<std::string>& stackTraceFieldPatterns,
		OUT ILInstr** nextInstruction);

	HRESULT AddLocalVariables(
		IN const ModuleDef& moduleDef,
		IN ILRewriter& rewriter,
		IN PCCOR_SIGNATURE oldSignature,
		IN ULONG oldSignatureLength,
		IN const std::vector<std::pair<PCCOR_SIGNATURE, ULONG>>& addedLocals);
}
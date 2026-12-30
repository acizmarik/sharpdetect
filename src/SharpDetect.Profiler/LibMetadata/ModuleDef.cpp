// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

#include <memory>
#include <string>

#include "../lib/loguru/loguru.hpp"

#include "ModuleDef.h"
#include "PAL.h"
#include "WString.h"

HRESULT LibProfiler::ModuleDef::Initialize(const ModuleID moduleId)
{
	auto hr = _corProfilerInfo.GetModuleMetaData(moduleId, ofRead, IID_IMetaDataImport2, reinterpret_cast<IUnknown**>(&_metadataModuleImport));
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not obtain IMetaDataImport for %" UINT_PTR_FORMAT ". Error: 0x%x.", moduleId, hr);
		return E_FAIL;
	}

	_methodBodyPatchStates = std::make_unique<MethodBodyPatchStates>(GetMethodDefsCount(moduleId));

	hr = _corProfilerInfo.GetModuleMetaData(moduleId, ofRead | ofWrite, IID_IMetaDataEmit2, reinterpret_cast<IUnknown**>(&_metadataModuleEmit));
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not obtain IMetaDataEmit for %" UINT_PTR_FORMAT ". Error: 0x%x.", moduleId, hr);
		return E_FAIL;
	}

	hr = _corProfilerInfo.GetILFunctionBodyAllocator(moduleId, &_methodMalloc);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not obtain IMethodMalloc for %" UINT_PTR_FORMAT ". Error: 0x%x.", moduleId, hr);
		return E_FAIL;
	}

	ULONG nameLength;
	hr = _corProfilerInfo.GetModuleInfo2(moduleId, nullptr, 0, &nameLength, nullptr, &_assemblyId, nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not obtain module information for %" UINT_PTR_FORMAT ". Error: 0x%x.", moduleId, hr);
		return E_FAIL;
	}

	const auto nameBuffer = std::unique_ptr<WCHAR[]>(new WCHAR[nameLength]);
	hr = _corProfilerInfo.GetModuleInfo2(moduleId, nullptr, nameLength, nullptr, nameBuffer.get(), nullptr, nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not obtain module path for %" UINT_PTR_FORMAT ". Error: 0x%x.", moduleId, hr);
		return E_FAIL;
	}

	_moduleId = moduleId;
	_fullPath = LibProfiler::ToString(nameBuffer.get());
	_name = GetFileNameFromPath(_fullPath);
	return S_OK;
}

std::size_t LibProfiler::ModuleDef::GetMethodDefsCount(const ModuleID moduleId) const
{
	constexpr ULONG methodDefTable = mdtMethodDef >> 24;
	ComPtr<IMetaDataTables> metadataTables;
	ULONG rowSize;
	ULONG rowsCount;
	ULONG columnsCount;
	ULONG keyColumn;
	const char* tableName;
	auto hr = GetMetadataImport().QueryInterface(IID_IMetaDataTables, reinterpret_cast<void**>(&metadataTables));
	if (SUCCEEDED(hr))
		hr = metadataTables->GetTableInfo(methodDefTable, &rowSize, &rowsCount, &columnsCount, &keyColumn, &tableName);

	if (FAILED(hr))
	{
		LOG_F(WARNING, "Could not count method definitions of %" UINT_PTR_FORMAT ". Error: 0x%x.", moduleId, hr);
		return 0;
	}

	return rowsCount;
}

std::string LibProfiler::ModuleDef::GetFileNameFromPath(const std::string& path)
{
	const auto lastDelimiter = path.find_last_of("/\\");
	if (lastDelimiter == std::string::npos) {
		return path;
	}

	return path.substr(lastDelimiter + 1);
}

HRESULT LibProfiler::ModuleDef::AddTypeDef(
	IN const std::string& name,
	IN const CorTypeAttr flags,
	IN const mdToken baseType,
	OUT mdTypeDef* typeDef) const
{
	auto& metadataEmit = GetMetadataEmit();
	const auto nameWstring = ToWSTRING(name);
	return metadataEmit.DefineTypeDef(nameWstring.c_str(), flags, baseType, nullptr, typeDef);
}

HRESULT LibProfiler::ModuleDef::AllocMethodBody(IN const ULONG size, OUT void** body) const
{
	auto& methodMalloc = GetMethodMalloc();
	const auto memory = methodMalloc.Alloc(size);
	if (memory == nullptr)
	{
		LOG_F(ERROR, "Could not allocate method body for size=%" ULONG_FORMAT ".", size);
		return E_FAIL;
	}

	*body = memory;
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::AddMethodDef(
	IN const std::string& name,
	IN const CorMethodAttr flags,
	IN const mdTypeDef typeDef,
	IN const PCCOR_SIGNATURE signature,
	IN const ULONG signatureLength,
	IN const CorMethodImpl implFlags,
	OUT mdMethodDef* methodDefinition)
{
	UINT rva;
	auto hr = GetPlaceHolderMethodRVA(&rva);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not placeholder RVA. Error: 0x%x.", hr);
		return E_FAIL;
	}

	auto& metadataEmit = GetMetadataEmit();
	const auto nameWstring = ToWSTRING(name);
	hr = metadataEmit.DefineMethod(typeDef, nameWstring.c_str(), flags, signature, signatureLength, rva, implFlags, methodDefinition);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not create method with name=%s. Error: 0x%x.", name.c_str(), hr);
		return E_FAIL;
	}

	return S_OK;
}

HRESULT LibProfiler::ModuleDef::AddTypeRef(
	IN const mdAssemblyRef declaringAssemblyRef,
	IN const std::string& typeName,
	OUT mdTypeRef* typeRef) const
{
	auto& metadataEmit = GetMetadataEmit();
	const auto nameWstring = ToWSTRING(typeName);
	return metadataEmit.DefineTypeRefByName(declaringAssemblyRef, nameWstring.c_str(), typeRef);
}

template<typename TToken, typename TEnclosingToken, typename TFindFunc>
HRESULT LibProfiler::ModuleDef::FindTypeWithNesting(
	IN const std::string& name,
	IN const TEnclosingToken enclosingToken,
	OUT TToken* token,
	TFindFunc findFunc) const
{
	// Split nested type name by '+'
	TToken currentToken = enclosingToken;
	size_t start = 0;
	size_t end = 0;

	while ((end = name.find('+', start)) != std::string::npos)
	{
		const auto currentTypeName = name.substr(start, end - start);
		const auto currentTypeNameWstring = ToWSTRING(currentTypeName);

		// Find the type at this level
		TToken nextToken;
		const auto hr = findFunc(currentToken, currentTypeNameWstring.c_str(), &nextToken);
		if (FAILED(hr))
			return hr;

		currentToken = nextToken;
		start = end + 1;
	}

	const auto finalTypeName = name.substr(start);
	const auto finalTypeNameWstring = ToWSTRING(finalTypeName);
	return findFunc(currentToken, finalTypeNameWstring.c_str(), token);
}

HRESULT LibProfiler::ModuleDef::FindTypeDef(IN const std::string& name, OUT mdTypeDef* typeDef) const
{
	auto& metadataImport = GetMetadataImport();
	return FindTypeWithNesting(
		name,
		mdTokenNil,
		typeDef,
		[&metadataImport](mdToken enclosing, const WCHAR* typeName, mdTypeDef* outToken) {
			return metadataImport.FindTypeDefByName(typeName, enclosing, outToken);
		});
}

HRESULT LibProfiler::ModuleDef::FindTypeRef(
	IN const mdAssemblyRef assemblyRef,
	IN const std::string& name,
	OUT mdTypeRef* typeRef) const
{
	auto& metadataImport = GetMetadataImport();
	return FindTypeWithNesting(
		name,
		assemblyRef,
		typeRef,
		[&metadataImport](mdToken enclosing, const WCHAR* typeName, mdTypeRef* outToken) {
			return metadataImport.FindTypeRef(enclosing, typeName, outToken);
		});
}

HRESULT LibProfiler::ModuleDef::FindTypeRefByName(
	IN const std::string& name,
	OUT mdTypeRef* typeRef) const
{
	auto& metadataImport = GetMetadataImport();

	constexpr ULONG batchSize = 64;
	HCORENUM enumerator = nullptr;
	mdTypeRef typeRefs[batchSize];
	ULONG count = 0;
	HRESULT result = E_FAIL;
	ULONG matches = 0;

	while (SUCCEEDED(metadataImport.EnumTypeRefs(&enumerator, typeRefs, batchSize, &count)) && count > 0)
	{
		for (ULONG i = 0; i < count; ++i)
		{
			std::string typeRefName;
			if (FAILED(GetTypeRefProps(typeRefs[i], nullptr, typeRefName)))
				continue;

			if (typeRefName != name)
				continue;

			if (matches++ == 0)
			{
				*typeRef = typeRefs[i];
				result = S_OK;
			}
		}
	}

	metadataImport.CloseEnum(enumerator);

	if (matches > 1)
	{
		LOG_F(
			WARNING,
			"Type reference %s is ambiguous in module %s (%u candidates); using the first one.",
			name.c_str(),
			_name.c_str(),
			matches);
	}

	return result;
}

HRESULT LibProfiler::ModuleDef::FindMethodDef(
	IN const std::string& name,
	IN const PCCOR_SIGNATURE signature,
	IN const ULONG signatureLength,
	IN const mdTypeDef typeDef,
	OUT mdMethodDef* methodDef) const
{
	auto& metadataImport = GetMetadataImport();
	const auto nameWstring = ToWSTRING(name);
	return metadataImport.FindMethod(typeDef, nameWstring.c_str(), signature, signatureLength, methodDef);
}

HRESULT LibProfiler::ModuleDef::FindMethodRef(
	IN const std::string& name,
	IN const PCCOR_SIGNATURE signature,
	IN const ULONG signatureLength,
	IN const mdTypeRef typeRef,
	OUT mdMemberRef* methodRef) const
{
	auto& metadataImport = GetMetadataImport();
	const auto nameWstring = ToWSTRING(name);
	return metadataImport.FindMemberRef(typeRef, nameWstring.c_str(), signature, signatureLength, methodRef);
}

HRESULT LibProfiler::ModuleDef::GetMethodSpecParent(
	IN const mdMethodSpec methodSpec,
	OUT mdToken* parent) const
{
	auto& metadataImport = GetMetadataImport();
	return metadataImport.GetMethodSpecProps(methodSpec, parent, nullptr, nullptr);
}

HRESULT LibProfiler::ModuleDef::GetMethodSpecProps(
	IN const mdMethodSpec methodSpec,
	OUT mdToken* parent,
	OUT PCCOR_SIGNATURE* instantiation,
	OUT ULONG* instantiationLength) const
{
	auto& metadataImport = GetMetadataImport();
	return metadataImport.GetMethodSpecProps(methodSpec, parent, instantiation, instantiationLength);
}

HRESULT LibProfiler::ModuleDef::GetMemberRefSignature(
	IN const mdMemberRef memberRef,
	OUT PCCOR_SIGNATURE* signature,
	OUT ULONG* signatureLength) const
{
	auto& metadataImport = GetMetadataImport();
	return metadataImport.GetMemberRefProps(memberRef, nullptr, nullptr, 0, nullptr, signature, signatureLength);
}

static HRESULT FindGenericParam(
	IN IMetaDataImport2& metadataImport,
	IN const mdToken owner,
	IN const ULONG index,
	OUT mdGenericParam* genericParam,
	OUT DWORD* attributes)
{
	HCORENUM enumerator = nullptr;
	mdGenericParam candidate;
	ULONG fetched = 0;
	while (metadataImport.EnumGenericParams(&enumerator, owner, &candidate, 1, &fetched) == S_OK && fetched == 1)
	{
		ULONG sequence;
		DWORD flags;
		if (FAILED(metadataImport.GetGenericParamProps(candidate, &sequence, &flags, nullptr, nullptr, nullptr, 0, nullptr)))
			break;

		if (sequence == index)
		{
			metadataImport.CloseEnum(enumerator);
			*genericParam = candidate;
			*attributes = flags;
			return S_OK;
		}
	}

	metadataImport.CloseEnum(enumerator);
	return E_FAIL;
}

HRESULT LibProfiler::ModuleDef::GetGenericParamAttributes(
	IN const mdToken owner,
	IN const ULONG index,
	OUT DWORD* attributes) const
{
	mdGenericParam genericParam;
	return FindGenericParam(GetMetadataImport(), owner, index, &genericParam, attributes);
}

HRESULT LibProfiler::ModuleDef::GetGenericParamConstraints(
	IN const mdToken owner,
	IN const ULONG index,
	OUT std::vector<mdToken>& constraintTypes) const
{
	auto& metadataImport = GetMetadataImport();
	mdGenericParam genericParam;
	DWORD attributes;
	if (FAILED(FindGenericParam(metadataImport, owner, index, &genericParam, &attributes)))
		return E_FAIL;

	HCORENUM enumerator = nullptr;
	mdGenericParamConstraint constraint;
	ULONG fetched = 0;
	auto hr = S_OK;
	while (metadataImport.EnumGenericParamConstraints(&enumerator, genericParam, &constraint, 1, &fetched) == S_OK && fetched == 1)
	{
		mdGenericParam constrainedParam;
		mdToken constraintType;
		hr = metadataImport.GetGenericParamConstraintProps(constraint, &constrainedParam, &constraintType);
		if (FAILED(hr))
			break;

		constraintTypes.push_back(constraintType);
	}

	metadataImport.CloseEnum(enumerator);
	return hr;
}

HRESULT LibProfiler::ModuleDef::AddMethodRef(
	IN const std::string& name,
	IN const mdTypeRef typeRef,
	IN const PCCOR_SIGNATURE signature,
	IN const ULONG signatureLength,
	OUT mdMemberRef* memberReference) const
{
	auto& metadataEmit = GetMetadataEmit();
	const auto nameWstring = ToWSTRING(name);
	return metadataEmit.DefineMemberRef(typeRef, nameWstring.c_str(), signature, signatureLength, memberReference);
}

IMetaDataImport2& LibProfiler::ModuleDef::GetMetadataImport() const
{
	return *_metadataModuleImport;
}

IMetaDataEmit2& LibProfiler::ModuleDef::GetMetadataEmit() const
{
	return *_metadataModuleEmit;
}

IMethodMalloc& LibProfiler::ModuleDef::GetMethodMalloc() const
{
	return *_methodMalloc;
}

HRESULT LibProfiler::ModuleDef::GetMethodProps(
	IN const mdMethodDef methodDef,
	OUT mdTypeDef* typeDef,
	OUT std::string& name,
	OUT CorMethodAttr* flags,
	OUT PCCOR_SIGNATURE* signature,
	OUT ULONG* signatureLength) const
{
	auto& metadataImport = GetMetadataImport();
	ULONG methodNameLength;
	DWORD methodFlags;
	auto hr = metadataImport.GetMethodProps(methodDef, typeDef, nullptr, 0, &methodNameLength, &methodFlags, signature, signatureLength, nullptr, nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get method props for mdMethodDef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", methodDef, _moduleId, hr);
		return E_FAIL;
	}

	const auto nameBuffer = std::unique_ptr<WCHAR[]>(new WCHAR[methodNameLength]);
	hr = metadataImport.GetMethodProps(methodDef, nullptr, nameBuffer.get(), methodNameLength, nullptr, nullptr, nullptr, nullptr, nullptr, nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get method name for mdMethodDef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", methodDef, _moduleId, hr);
		return E_FAIL;
	}

	if (flags != nullptr)
		*flags = static_cast<CorMethodAttr>(methodFlags);

	name = ToString(nameBuffer.get());
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetTypeProps(
	IN const mdTypeDef typeDef,
	OUT mdToken* extendsTypeDef,
	OUT std::string& name) const
{
	auto& metadataImport = GetMetadataImport();
	ULONG typeNameLength;
	auto hr = metadataImport.GetTypeDefProps(typeDef, nullptr, 0, &typeNameLength, nullptr, extendsTypeDef);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get type props for mdTypeDef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", typeDef, _moduleId, hr);
		return E_FAIL;
	}

	const auto nameBuffer = std::unique_ptr<WCHAR[]>(new WCHAR[typeNameLength]);
	hr = metadataImport.GetTypeDefProps(typeDef, nameBuffer.get(), typeNameLength, nullptr, nullptr, nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get type name for mdTypeDef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", typeDef, _moduleId, hr);
		return E_FAIL;
	}

	name = ToString(nameBuffer.get());
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetTypeFullName(
	IN const mdTypeDef typeDef,
	OUT std::string& fullName) const
{
	auto hr = GetTypeProps(typeDef, nullptr, fullName);
	if (FAILED(hr))
		return hr;

	auto& metadataImport = GetMetadataImport();
	mdTypeDef enclosingType;
	for (auto nestedType = typeDef; SUCCEEDED(metadataImport.GetNestedClassProps(nestedType, &enclosingType)); nestedType = enclosingType)
	{
		std::string enclosingName;
		hr = GetTypeProps(enclosingType, nullptr, enclosingName);
		if (FAILED(hr))
			return hr;

		fullName = enclosingName + '+' + fullName;
	}

	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetTypeRefProps(
	IN const mdTypeRef typeRef,
	OUT mdToken* resolutionScope,
	OUT std::string& name) const
{
	auto& metadataImport = GetMetadataImport();

	ULONG typeNameLength;
	auto hr = metadataImport.GetTypeRefProps(typeRef, resolutionScope, nullptr, 0, &typeNameLength);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get type ref props for mdTypeRef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", typeRef, _moduleId, hr);
		return E_FAIL;
	}

	const auto nameBuffer = std::unique_ptr<WCHAR[]>(new WCHAR[typeNameLength]);
	hr = metadataImport.GetTypeRefProps(typeRef, nullptr, nameBuffer.get(), typeNameLength, nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get type name for mdTypeRef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", typeRef, _moduleId, hr);
		return E_FAIL;
	}

	name = ToString(nameBuffer.get());
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetFieldProps(
	IN const mdFieldDef fieldDef,
	OUT mdTypeDef* typeDef,
	OUT PCCOR_SIGNATURE* fieldSignature,
	OUT ULONG* fieldSignatureLength) const
{
	auto& metadataImport = GetMetadataImport();
	HRESULT hr = metadataImport.GetFieldProps(
		fieldDef,
		typeDef,
		nullptr,
		0,
		nullptr,
		nullptr,
		fieldSignature,
		fieldSignatureLength,
		nullptr,
		nullptr,
		nullptr);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get field props for mdFieldDef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", fieldDef, _moduleId, hr);
		return E_FAIL;
	}

	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetTypeDefAttributes(
	IN const mdTypeDef typeDef,
	OUT DWORD* attributes) const
{
	auto& metadataImport = GetMetadataImport();
	return metadataImport.GetTypeDefProps(typeDef, nullptr, 0, nullptr, attributes, nullptr);
}

HRESULT LibProfiler::ModuleDef::GetFieldAttributes(
	IN const mdFieldDef fieldDef,
	OUT DWORD* attributes) const
{
	auto& metadataImport = GetMetadataImport();
	return metadataImport.GetFieldProps(
		fieldDef,
		nullptr,
		nullptr,
		0,
		nullptr,
		attributes,
		nullptr,
		nullptr,
		nullptr,
		nullptr,
		nullptr);
}

HRESULT LibProfiler::ModuleDef::HasCustomAttribute(
	IN const mdToken token,
	IN const WCHAR* attributeFullName,
	OUT BOOL* hasAttribute) const
{
	auto& metadataImport = GetMetadataImport();
	const void* attributeData = nullptr;
	ULONG attributeDataLength = 0;

	HRESULT hr = metadataImport.GetCustomAttributeByName(token, attributeFullName, &attributeData, &attributeDataLength);
	if (FAILED(hr))
		return hr;

	*hasAttribute = (hr == S_OK);
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetFieldRefProps(
	IN const mdToken fieldMemberRef,
	OUT mdToken* parent,
	OUT PCCOR_SIGNATURE* fieldSignature,
	OUT ULONG* fieldSignatureLength) const
{
	auto& metadataImport = GetMetadataImport();
	HRESULT hr = metadataImport.GetMemberRefProps(fieldMemberRef, parent, nullptr, 0, nullptr, fieldSignature, fieldSignatureLength);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get member ref props for mdMemberRef=%d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", fieldMemberRef, _moduleId, hr);
		return E_FAIL;
	}

	if (**fieldSignature != CorCallingConvention::IMAGE_CEE_CS_CALLCONV_FIELD)
	{
		LOG_F(ERROR, "Token %d is a member reference for module=%" UINT_PTR_FORMAT " but does not have field signature. Error: 0x%x.", fieldMemberRef, _moduleId, hr);
		return E_FAIL;
	}

	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetFieldFullName(
	IN const mdToken fieldToken,
	OUT std::string& fullName) const
{
	auto& metadataImport = GetMetadataImport();
	std::string fieldName;
	mdToken declaringType;

	if (TypeFromToken(fieldToken) == mdtFieldDef)
	{
		ULONG nameLength = 0;
		mdTypeDef typeDef;
		HRESULT hr = metadataImport.GetFieldProps(fieldToken, &typeDef, nullptr, 0, &nameLength, nullptr, nullptr, nullptr, nullptr, nullptr, nullptr);
		if (FAILED(hr))
			return E_FAIL;

		const auto nameBuffer = std::unique_ptr<WCHAR[]>(new WCHAR[nameLength]);
		hr = metadataImport.GetFieldProps(fieldToken, nullptr, nameBuffer.get(), nameLength, nullptr, nullptr, nullptr, nullptr, nullptr, nullptr, nullptr);
		if (FAILED(hr))
			return E_FAIL;

		fieldName = ToString(nameBuffer.get());
		declaringType = typeDef;
	}
	else if (TypeFromToken(fieldToken) == mdtMemberRef)
	{
		ULONG nameLength = 0;
		mdToken parent;
		HRESULT hr = metadataImport.GetMemberRefProps(fieldToken, &parent, nullptr, 0, &nameLength, nullptr, nullptr);
		if (FAILED(hr))
			return E_FAIL;

		const auto nameBuffer = std::unique_ptr<WCHAR[]>(new WCHAR[nameLength]);
		hr = metadataImport.GetMemberRefProps(fieldToken, nullptr, nameBuffer.get(), nameLength, nullptr, nullptr, nullptr);
		if (FAILED(hr))
			return E_FAIL;

		fieldName = ToString(nameBuffer.get());
		declaringType = parent;
	}
	else
	{
		return E_FAIL;
	}

	std::string typeName;
	HRESULT hr;
	switch (TypeFromToken(declaringType))
	{
		case mdtTypeDef:
			hr = GetTypeProps(declaringType, nullptr, typeName);
			break;
		case mdtTypeRef:
			hr = GetTypeRefProps(declaringType, nullptr, typeName);
			break;
		default:
			// TypeSpec (generic instantiations) and others are not supported for pattern matching.
			return E_FAIL;
	}
	if (FAILED(hr))
		return E_FAIL;

	fullName = typeName + "." + fieldName;
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetTypeSpecProps(
	IN const mdTypeSpec typeSpec,
	OUT PCCOR_SIGNATURE* signature,
	OUT ULONG* signatureLength) const
{
	auto& metadataImport = GetMetadataImport();
	HRESULT hr = metadataImport.GetTypeSpecFromToken(typeSpec, signature, signatureLength);
	if (FAILED(hr))
	{
		LOG_F(ERROR, "Could not get TypeSpec props for token %d from module=%" UINT_PTR_FORMAT ". Error: 0x%x.", typeSpec, _moduleId, hr);
		return E_FAIL;
	}
	return S_OK;
}

HRESULT LibProfiler::ModuleDef::GetSignatureFromToken(
	const mdSignature signatureToken,
	PCCOR_SIGNATURE* signature,
	ULONG* signatureLength) const
{
	auto& metadataImport = GetMetadataImport();
	return metadataImport.GetSigFromToken(signatureToken, signature, signatureLength);
}

HRESULT LibProfiler::ModuleDef::GetTokenFromSignature(
	const PCCOR_SIGNATURE signature,
	const ULONG signatureLength,
	mdSignature *signatureToken) const
{
	auto& metadataEmit = GetMetadataEmit();
	return metadataEmit.GetTokenFromSig(signature, signatureLength, signatureToken);
}

HRESULT LibProfiler::ModuleDef::FindImplementedInterface(
	IN const mdTypeDef typeDef,
	IN const std::string& interfaceName, 
	OUT mdTypeDef* implementedInterface) const
{
	auto& metadataImport = GetMetadataImport();
	*implementedInterface = mdTypeDefNil;

	HRESULT hr;
	ULONG count;
	HCORENUM enumerator = nullptr;
	mdInterfaceImpl mdInterfaceImpl;

	do
	{
		hr = metadataImport.EnumInterfaceImpls(&enumerator, typeDef, &mdInterfaceImpl, 1, &count);
		if (FAILED(hr) || count == 0)
			break;

		mdTypeDef mdImplementation;
		hr = metadataImport.GetInterfaceImplProps(mdInterfaceImpl, nullptr, &mdImplementation);
		if (FAILED(hr))
		{
			LOG_F(ERROR, "Could not obtain interface implementation props for mdInterfaceImpl=%d for module=%" UINT_PTR_FORMAT ". Error: 0x%x", mdInterfaceImpl, _moduleId, hr);
			return E_FAIL;
		}

		std::string implementationTypeName;
		if (TypeFromToken(mdImplementation) == mdtTypeDef)
		{
			hr = GetTypeProps(mdImplementation, nullptr, implementationTypeName);
			if (FAILED(hr))
			{
				LOG_F(WARNING, "Could not obtain interface props for mdTypeDef=%d for module=%" UINT_PTR_FORMAT ". Error: 0x%x", mdImplementation, _moduleId, hr);
				continue;
			}
		}
		else if (TypeFromToken(mdImplementation) == mdtTypeRef)
		{
			hr = GetTypeRefProps(mdImplementation, nullptr, implementationTypeName);
			if (FAILED(hr))
			{
				LOG_F(WARNING, "Could not obtain interface props for mdTypeRef=%d for module=%" UINT_PTR_FORMAT ". Error: 0x%x", mdImplementation, _moduleId, hr);
				continue;
			}
		}
		else
		{
			// Type spec or other token types are not interesting to us
			continue;
		}

		if (implementationTypeName == interfaceName)
		{
			*implementedInterface = mdImplementation;
			return S_OK;
		}
	} while (SUCCEEDED(hr));

	return E_FAIL;
}

HRESULT LibProfiler::ModuleDef::GetPlaceHolderMethodRVA(OUT UINT* rva)
{
	// Note: for some reason CLR does not like receiving 0 as RVA for a method
	// We will provide the implementation later, until then place there System.Object::ctor() to make it happy

	const std::string systemObjectMetadataName = "System.Object";
	const std::string systemObjectCtorMethodName = ".ctor";

	HRESULT hr;

	if (_objectTypeDef == mdTypeDefNil)
	{
		hr = FindTypeDef(systemObjectMetadataName, &_objectTypeDef);
		if (FAILED(hr))
		{
			LOG_F(ERROR, "Could not find type=%s. Error: 0x%x.", systemObjectMetadataName.c_str(), hr);
			return E_FAIL;
		}
	}

	if (_objectCtorDef == mdMethodDefNil)
	{
		constexpr COR_SIGNATURE signature[] = {
			// Calling convention
			CorCallingConvention::IMAGE_CEE_CS_CALLCONV_HASTHIS,
			// Parameters count
			0,
			// Return type
			CorElementType::ELEMENT_TYPE_VOID
		};

		constexpr ULONG signatureLength = std::size(signature);
		hr = FindMethodDef(systemObjectCtorMethodName, signature, signatureLength, _objectTypeDef, &_objectCtorDef);
		if (FAILED(hr))
		{
			LOG_F(ERROR, "Could not find method=%s on type=%s. Error: 0x%x.", systemObjectCtorMethodName.c_str(), systemObjectMetadataName.c_str(), hr);
			return E_FAIL;
		}
	}

	if (_objectCtorRva == 0)
	{
		auto& metadataImport = GetMetadataImport();

		ULONG rva;
		hr = metadataImport.GetMethodProps(_objectCtorDef, nullptr, nullptr, 0, nullptr, nullptr, nullptr, nullptr, &rva, nullptr);
		if (FAILED(hr))
		{
			LOG_F(ERROR, "Could not obtain RVA for method=%s on type=%s. Error: 0x%x.", systemObjectCtorMethodName.c_str(), systemObjectMetadataName.c_str(), hr);
			return E_FAIL;
		}

		_objectCtorRva = rva;
	}

	return S_OK;
}

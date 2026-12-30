// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

#include <cstring>
#include <string>
#include <unordered_map>
#include <vector>

#include "../lib/loguru/loguru.hpp"

#include "../LibIL/Instrumentation.h"
#include "../LibProfilerCore/PAL.h"

#include "TypeInjector.h"

namespace
{
    bool IsFieldAccessEvent(const LibIPC::RecordedEventType eventType)
    {
        return eventType == LibIPC::RecordedEventType::StaticFieldRead ||
            eventType == LibIPC::RecordedEventType::StaticFieldWrite ||
            eventType == LibIPC::RecordedEventType::GenericStaticFieldRead ||
            eventType == LibIPC::RecordedEventType::GenericStaticFieldWrite ||
            eventType == LibIPC::RecordedEventType::InstanceFieldRead ||
            eventType == LibIPC::RecordedEventType::InstanceFieldWrite;
    }

    bool IsInstanceFieldAccessEvent(const LibIPC::RecordedEventType eventType)
    {
        return eventType == LibIPC::RecordedEventType::InstanceFieldRead ||
            eventType == LibIPC::RecordedEventType::InstanceFieldWrite;
    }

    bool IsGenericStaticFieldAccessEvent(const LibIPC::RecordedEventType eventType)
    {
        return eventType == LibIPC::RecordedEventType::GenericStaticFieldRead ||
            eventType == LibIPC::RecordedEventType::GenericStaticFieldWrite;
    }

    void EmitOpcode(std::vector<BYTE>& code, const BYTE opcode)
    {
        code.push_back(opcode);
    }

    void EmitPointer(std::vector<BYTE>& code, const void* pointer)
    {
        // LDC.I8 <pointer>; CONV.I
        const auto value = static_cast<INT64>(reinterpret_cast<UINT_PTR>(pointer));
        code.push_back(CEE_LDC_I8);
        const auto offset = code.size();
        code.resize(offset + sizeof(INT64));
        std::memcpy(code.data() + offset, &value, sizeof(INT64));
        code.push_back(CEE_CONV_I);
    }

    void EmitToken(std::vector<BYTE>& code, const BYTE opcode, const mdToken token)
    {
        code.push_back(opcode);
        const auto offset = code.size();
        code.resize(offset + sizeof(mdToken));
        std::memcpy(code.data() + offset, &token, sizeof(mdToken));
    }

    void EmitCalli(std::vector<BYTE>& code, const mdSignature signature)
    {
        code.push_back(CEE_CALLI);
        const auto offset = code.size();
        code.resize(offset + sizeof(mdSignature));
        std::memcpy(code.data() + offset, &signature, sizeof(mdSignature));
    }
}

Profiler::TypeInjector::TypeInjector(
    ICorProfilerInfo10*& corProfilerInfo,
    LibIPC::Client& client,
    const Configuration& configuration,
    const ModuleID& coreModule,
    MetadataStore& metadataStore,
    MethodDescriptorRegistry& methodDescriptorRegistry,
    const std::vector<FieldAccessIntrinsicDescriptor>& fieldAccessIntrinsics,
    RewriteRegistry& rewriteRegistry,
    std::function<UINT64()> getCurrentThreadId) :
    _corProfilerInfo(corProfilerInfo),
    _client(client),
    _configuration(configuration),
    _coreModule(coreModule),
    _metadataStore(metadataStore),
    _methodDescriptorRegistry(methodDescriptorRegistry),
    _fieldAccessIntrinsics(fieldAccessIntrinsics),
    _rewriteRegistry(rewriteRegistry),
    _getCurrentThreadId(std::move(getCurrentThreadId))
{
}

LibIPC::MetadataMsg Profiler::TypeInjector::CreateMetadataMsg() const
{
    return LibIPC::Helpers::CreateMetadataMsg(LibProfiler::PAL_GetCurrentPid(), _getCurrentThreadId());
}

static void AppendCompressedToken(mdToken token, std::vector<COR_SIGNATURE>& result)
{
    BYTE bytes[4];
    const ULONG length = CorSigCompressToken(token, bytes);
    result.insert(result.end(), bytes, bytes + length);
}

static void AppendCompressedData(ULONG value, std::vector<COR_SIGNATURE>& result)
{
    BYTE bytes[4];
    const ULONG length = CorSigCompressData(value, bytes);
    result.insert(result.end(), bytes, bytes + length);
}

static bool TrySkipOneType(const std::vector<CorElementType>& elementTypes, size_t index, size_t& next)
{
    if (index >= elementTypes.size())
    {
        next = index;
        return true;
    }

    switch (elementTypes[index])
    {
        case CorElementType::ELEMENT_TYPE_VAR:
        case CorElementType::ELEMENT_TYPE_MVAR:
            next = std::min(index + 2, elementTypes.size());
            return true;
        case CorElementType::ELEMENT_TYPE_BYREF:
        case CorElementType::ELEMENT_TYPE_SZARRAY:
        case CorElementType::ELEMENT_TYPE_PTR:
            return TrySkipOneType(elementTypes, index + 1, next);
        case CorElementType::ELEMENT_TYPE_GENERICINST:
        case CorElementType::ELEMENT_TYPE_CLASS:
        case CorElementType::ELEMENT_TYPE_VALUETYPE:
            return false;
        default:
            next = index + 1;
            return true;
    }
}

static bool TryCountGenericArguments(const std::vector<CorElementType>& elementTypes, size_t start, ULONG& count)
{
    count = 0;
    for (size_t i = start; i < elementTypes.size(); )
    {
        size_t next;
        if (!TrySkipOneType(elementTypes, i, next))
            return false;

        ++count;
        i = next;
    }

    return true;
}

static HRESULT ResolveTypeToken(
    const LibProfiler::ModuleDef& moduleDef,
    const std::string& typeName,
    mdToken& token)
{
    mdTypeDef typeDef;
    if (SUCCEEDED(moduleDef.FindTypeDef(typeName, &typeDef)))
    {
        token = typeDef;
        return S_OK;
    }

    mdTypeRef typeRef;
    if (SUCCEEDED(moduleDef.FindTypeRefByName(typeName, &typeRef)))
    {
        token = typeRef;
        return S_OK;
    }

    return E_FAIL;
}

static HRESULT SerializeArgumentTypeDescriptor(
    const Profiler::ArgumentTypeDescriptor& descriptor,
    const LibProfiler::ModuleDef& moduleDef,
    std::vector<COR_SIGNATURE>& result)
{
    const auto& elementTypes = descriptor.elementTypes;

    for (size_t i = 0; i < elementTypes.size(); )
    {
        const auto elementType = elementTypes[i];
        result.push_back(elementType);

        if (elementType == CorElementType::ELEMENT_TYPE_GENERICINST)
        {
            if (i + 1 >= elementTypes.size())
            {
                LOG_F(ERROR, "GENERICINST is missing its generic type definition kind.");
                return E_FAIL;
            }

            result.push_back(elementTypes[i + 1]);

            mdToken genericTypeToken;
            if (FAILED(ResolveTypeToken(moduleDef, descriptor.typeName.value(), genericTypeToken)))
            {
                LOG_F(ERROR, "Generic type %s not found in module", descriptor.typeName.value().c_str());
                return E_FAIL;
            }
            AppendCompressedToken(genericTypeToken, result);

            ULONG genericArgumentCount = 0;
            if (!TryCountGenericArguments(elementTypes, i + 2, genericArgumentCount))
            {
                LOG_F(
                    ERROR,
                    "Generic type %s has a nested named type argument, which is not representable.",
                    descriptor.typeName.value().c_str());
                return E_FAIL;
            }
            AppendCompressedData(genericArgumentCount, result);

            i += 2;
            continue;
        }

        if (elementType == CorElementType::ELEMENT_TYPE_CLASS || elementType == CorElementType::ELEMENT_TYPE_VALUETYPE)
        {
            mdToken typeToken;
            if (FAILED(ResolveTypeToken(moduleDef, descriptor.typeName.value(), typeToken)))
            {
                LOG_F(ERROR, "Type %s not found in module", descriptor.typeName.value().c_str());
                return E_FAIL;
            }
            AppendCompressedToken(typeToken, result);
        }

        ++i;
    }

    return S_OK;
}

static std::vector<COR_SIGNATURE> SerializeMethodSignatureDescriptor(
    const Profiler::MethodSignatureDescriptor& descriptor,
    const LibProfiler::ModuleDef& moduleDef)
{
    std::vector<COR_SIGNATURE> result;
    result.push_back(descriptor.callingConvention);
    if ((descriptor.callingConvention & CorCallingConvention::IMAGE_CEE_CS_CALLCONV_GENERIC) != 0)
        AppendCompressedData(descriptor.genericParametersCount, result);
    result.push_back(descriptor.parametersCount);
    if (FAILED(SerializeArgumentTypeDescriptor(descriptor.returnType, moduleDef, result)))
    {
        LOG_F(ERROR, "Could not serialize return type of method signature.");
        return { };
    }

    for (auto&& argumentType : descriptor.argumentTypeElements)
    {
        if (FAILED(SerializeArgumentTypeDescriptor(argumentType, moduleDef, result)))
        {
            LOG_F(ERROR, "Could not serialize argument type of method signature.");
            return { };
        }
    }

    return result;
}

HRESULT Profiler::TypeInjector::WrapAnalyzedExternMethods(const LibProfiler::AssemblyDef& assemblyDef, LibProfiler::ModuleDef& moduleDef)
{
    std::unordered_map<mdToken, mdToken> rewritingsBuilder;

    {
        for (auto&& methodPtr : _methodDescriptorRegistry.Descriptors())
        {
            auto&[
                methodName,
                declaringTypeFullName,
                versionDescriptor,
                signatureDescriptor,
                rewritingDescriptor,
                declaringAssemblyName,
                isOptional] = *methodPtr.get();

            // Method should be marked for wrapper injection in order to continue
            if (!rewritingDescriptor.injectManagedWrapper)
                continue;

            if (declaringAssemblyName != assemblyDef.GetName())
                continue;

            mdTypeDef typeDef;
            auto hr = moduleDef.FindTypeDef(declaringTypeFullName, &typeDef);
            if (FAILED(hr))
                continue;

            mdMethodDef methodDef;
            auto methodSignature = SerializeMethodSignatureDescriptor(signatureDescriptor, moduleDef);
            hr = moduleDef.FindMethodDef(
                methodName,
                methodSignature.data(),
                methodSignature.size(),
                typeDef,
                &methodDef);
            if (FAILED(hr))
                continue;

            mdMethodDef wrapperMethodDef;
            std::string wrapperMethodName;
            hr = LibProfiler::CreateManagedWrapperMethod(
                *_corProfilerInfo,
                moduleDef,
                typeDef,
                methodDef,
                wrapperMethodDef,
                wrapperMethodName);
            if (FAILED(hr))
            {
                LOG_F(ERROR, "Could not inject managed method wrapper for method %s in type %s in module %s. Error: 0x%x.",
                    methodName.c_str(),
                    declaringTypeFullName.c_str(),
                    moduleDef.GetName().c_str(),
                    hr);

                return E_FAIL;
            }

            rewritingsBuilder.emplace(methodDef, wrapperMethodDef);
            _rewriteRegistry.AddStub(moduleDef.GetModuleId(), wrapperMethodDef);

            _client.Send(LibIPC::Helpers::CreateMethodWrapperInjectionMsg(CreateMetadataMsg(), moduleDef.GetModuleId(), typeDef, methodDef, wrapperMethodDef, wrapperMethodName));

            LOG_F(INFO, "Wrapped %s::%s (%d) -> (%d) in module %s.",
                declaringTypeFullName.c_str(),
                methodName.c_str(), methodDef,
                wrapperMethodDef,
                moduleDef.GetName().c_str());
        }
    }

    _rewriteRegistry.AddModuleRewritings(moduleDef.GetModuleId(), rewritingsBuilder);
    return S_OK;
}

HRESULT Profiler::TypeInjector::ImportMethodWrappers(const LibProfiler::AssemblyDef& assemblyDef, const LibProfiler::ModuleDef& moduleDef)
{
    for (auto&& methodPointer : _methodDescriptorRegistry.Descriptors())
    {
        auto& method = *methodPointer.get();
        if (!method.rewritingDescriptor.injectManagedWrapper)
            continue;

        auto& originalReferences = assemblyDef.GetOriginalReferences();
        for (auto&& assemblyRef : originalReferences)
            ImportMethodWrapper(moduleDef, assemblyRef, method);
    }

    return S_OK;
}

HRESULT Profiler::TypeInjector::ImportMethodWrapper(
    const LibProfiler::ModuleDef& moduleDef,
    const LibProfiler::AssemblyRef& assemblyRef,
    const MethodDescriptor& method)
{
    // Try to find reference to the declaring type
    mdTypeRef typeRef;
    auto hr = moduleDef.FindTypeRef(
        assemblyRef.GetMdAssemblyRef(),
        method.declaringTypeFullName,
        &typeRef);
    if (FAILED(hr))
        return E_FAIL;

    // Try to find reference to the wrapped method
    mdMemberRef methodRef;
    auto const signature = SerializeMethodSignatureDescriptor(method.signatureDescriptor, moduleDef);
    hr = moduleDef.FindMethodRef(
        method.methodName,
        signature.data(),
        signature.size(),
        typeRef,
        &methodRef);
    if (FAILED(hr))
        return E_FAIL;

    // Create reference to the wrapper method
    mdMemberRef wrapperMethodRef;
    hr = moduleDef.AddMethodRef(
        "." + method.methodName,
        typeRef,
        signature.data(),
        signature.size(),
        &wrapperMethodRef);
    if (FAILED(hr))
    {
        LOG_F(ERROR, "Could not import wrapper for %s. Error: 0x%x.", method.declaringTypeFullName.c_str(), hr);
        return E_FAIL;
    }
    _rewriteRegistry.AddRewriting(moduleDef.GetModuleId(), methodRef, wrapperMethodRef);

    _client.Send(LibIPC::Helpers::CreateMethodReferenceInjectionMsg(
        CreateMetadataMsg(),
        moduleDef.GetModuleId(),
        method.declaringTypeFullName + "::" + method.methodName));

    LOG_F(INFO, "Imported %s::.%s for module %s",
        method.declaringTypeFullName.c_str(),
        method.methodName.c_str(),
        moduleDef.GetName().c_str());

    return S_OK;
}

static LibProfiler::FieldAccessIntrinsicKind ToFieldAccessIntrinsicKind(const Profiler::FieldAccessIntrinsicInterpretation interpretation)
{
    switch (interpretation)
    {
        case Profiler::FieldAccessIntrinsicInterpretation::VolatileRead:
            return LibProfiler::FieldAccessIntrinsicKind::VolatileRead;

        case Profiler::FieldAccessIntrinsicInterpretation::VolatileWrite:
            return LibProfiler::FieldAccessIntrinsicKind::VolatileWrite;

        case Profiler::FieldAccessIntrinsicInterpretation::CompareExchange:
            return LibProfiler::FieldAccessIntrinsicKind::CompareExchange;

        case Profiler::FieldAccessIntrinsicInterpretation::AtomicReadModifyWrite:
        default:
            return LibProfiler::FieldAccessIntrinsicKind::ReadModifyWrite;
    }
}

HRESULT Profiler::TypeInjector::ResolveFieldAccessIntrinsics(
    const LibProfiler::AssemblyDef& assemblyDef,
    const LibProfiler::ModuleDef& moduleDef) const
{
    LibProfiler::FieldAccessIntrinsicsMap intrinsics;

    std::unordered_map<std::string, mdTypeRef> typeRefs;
    for (auto&& assemblyRef : assemblyDef.GetOriginalReferences())
    {
        typeRefs.clear();

        for (auto&& intrinsic : _fieldAccessIntrinsics)
        {
            auto typeRefIt = typeRefs.find(intrinsic.declaringTypeFullName);
            if (typeRefIt == typeRefs.cend())
            {
                mdTypeRef typeRef;
                if (FAILED(moduleDef.FindTypeRef(assemblyRef.GetMdAssemblyRef(), intrinsic.declaringTypeFullName, &typeRef)))
                    typeRef = mdTokenNil;

                typeRefIt = typeRefs.emplace(intrinsic.declaringTypeFullName, typeRef).first;
            }

            if (typeRefIt->second == mdTokenNil)
                continue;

            mdMemberRef methodRef;
            auto const signature = SerializeMethodSignatureDescriptor(intrinsic.signatureDescriptor, moduleDef);
            if (FAILED(moduleDef.FindMethodRef(
                intrinsic.methodName,
                signature.data(),
                signature.size(),
                typeRefIt->second,
                &methodRef)))
            {
                continue;
            }

            intrinsics.emplace(methodRef, ToFieldAccessIntrinsicKind(intrinsic.interpretation));

            LOG_F(INFO, "Recognized field access intrinsic %s::%s (%d) in module %s.",
                intrinsic.declaringTypeFullName.c_str(),
                intrinsic.methodName.c_str(),
                methodRef,
                moduleDef.GetName().c_str());
        }
    }

    if (assemblyDef.GetName() == "System.Private.CoreLib")
    {
        for (auto&& intrinsic : _fieldAccessIntrinsics)
        {
            mdTypeDef typeDef;
            if (FAILED(moduleDef.FindTypeDef(intrinsic.declaringTypeFullName, &typeDef)))
                continue;

            mdMethodDef methodDef;
            auto const signature = SerializeMethodSignatureDescriptor(intrinsic.signatureDescriptor, moduleDef);
            if (FAILED(moduleDef.FindMethodDef(
                intrinsic.methodName,
                signature.data(),
                signature.size(),
                typeDef,
                &methodDef)))
            {
                continue;
            }

            intrinsics.emplace(methodDef, ToFieldAccessIntrinsicKind(intrinsic.interpretation));

            LOG_F(INFO, "Recognized field access intrinsic %s::%s (%d) in module %s.",
                intrinsic.declaringTypeFullName.c_str(),
                intrinsic.methodName.c_str(),
                methodDef,
                moduleDef.GetName().c_str());
        }
    }

    if (!intrinsics.empty())
        _rewriteRegistry.AddModuleFieldAccessIntrinsics(moduleDef.GetModuleId(), std::move(intrinsics));

    return S_OK;
}

HRESULT Profiler::TypeInjector::ImportCustomRecordedEventTypes(const LibProfiler::AssemblyDef& assemblyDef, const LibProfiler::ModuleDef& moduleDef)
{
    const auto moduleRewritings = _rewriteRegistry.GetModuleRewritings(moduleDef.GetModuleId());

    for (auto&& methodPointer : _methodDescriptorRegistry.Descriptors())
    {
        auto&[
            methodName,
            declaringTypeFullName,
            versionDescriptor,
            signatureDescriptor,
            rewritingDescriptor,
            declaringAssemblyName,
            isOptional] = *methodPointer.get();

        if (declaringAssemblyName != assemblyDef.GetName())
            continue;

        // Get declaring type
        mdTypeDef typeDef;
        HRESULT hr = moduleDef.FindTypeDef(declaringTypeFullName, &typeDef);
        if (FAILED(hr))
        {
            if (!isOptional)
            {
                LOG_F(WARNING, "Could not find type %s in module %s for custom event mapping of method %s.",
                    declaringTypeFullName.c_str(),
                    moduleDef.GetName().c_str(),
                    methodName.c_str());
            }
            continue;
        }

        // Get method
        mdMethodDef methodDef;
        auto const signature = SerializeMethodSignatureDescriptor(signatureDescriptor, moduleDef);
        const PCCOR_SIGNATURE signaturePointer = signature.data();
        hr = moduleDef.FindMethodDef(methodName, signaturePointer, signature.size(), typeDef, &methodDef);
        if (FAILED(hr))
        {
            if (!isOptional)
            {
                LOG_F(WARNING, "Could not find method %s::%s in module %s for custom event mapping.",
                    declaringTypeFullName.c_str(),
                    methodName.c_str(),
                    moduleDef.GetName().c_str());
            }
            continue;
        }

        auto const wrapperIt = moduleRewritings.find(methodDef);
        auto const hasWrapper = wrapperIt != moduleRewritings.cend();
        auto const sourceToken = hasWrapper ? wrapperIt->second : methodDef;

        // Store mappings
        const ModuleID moduleId = moduleDef.GetModuleId();
        if (rewritingDescriptor.methodEnterInterpretation.has_value())
        {
            auto const mapping = rewritingDescriptor.methodEnterInterpretation.value();
            _rewriteRegistry.AddMethodEnterMapping(
                moduleId,
                sourceToken,
                static_cast<USHORT>(LibIPC::RecordedEventType::MethodEnter),
                mapping);

            _rewriteRegistry.AddMethodEnterMapping(
                moduleId,
                sourceToken,
                static_cast<USHORT>(LibIPC::RecordedEventType::MethodEnterWithArguments),
                mapping);
        }
        if (rewritingDescriptor.methodExitInterpretation.has_value())
        {
            auto const mapping = rewritingDescriptor.methodExitInterpretation.value();
            _rewriteRegistry.AddMethodExitMapping(
                moduleId,
                sourceToken,
                static_cast<USHORT>(LibIPC::RecordedEventType::MethodExit),
                mapping);

            _rewriteRegistry.AddMethodExitMapping(
                moduleId,
                sourceToken,
                static_cast<USHORT>(LibIPC::RecordedEventType::MethodExitWithArguments),
                mapping);
        }

        _methodDescriptorRegistry.AddLookup(moduleDef.GetModuleId(), sourceToken, methodPointer);
        LOG_F(INFO, "Imported custom event on method %s::%s (%d) in module %s.", declaringTypeFullName.c_str(), methodName.c_str(), sourceToken, moduleDef.GetName().c_str());
    }

    return S_OK;
}

HRESULT Profiler::TypeInjector::InjectTypesForProfilingFeatures(LibProfiler::ModuleDef &moduleDef)
{
    constexpr auto injectedTypeFlags = static_cast<CorTypeAttr>(
        CorTypeAttr::tdClass |
        CorTypeAttr::tdPublic |
        CorTypeAttr::tdAbstract |
        CorTypeAttr::tdSealed |
        CorTypeAttr::tdBeforeFieldInit);
    constexpr auto injectedMethodFlags = static_cast<CorMethodAttr>(
        CorMethodAttr::mdPublic |
        CorMethodAttr::mdStatic |
        CorMethodAttr::mdHideBySig);
    constexpr auto injectedMethodImplFlags = static_cast<CorMethodImpl>(
        CorMethodImpl::miManaged |
        CorMethodImpl::miNoInlining);

    mdTypeDef systemObjectTypeDef;
    if (FAILED(moduleDef.FindTypeDef("System.Object", &systemObjectTypeDef)))
    {
        LOG_F(ERROR, "Could not find System.Object in module %s for type injection.",
            moduleDef.GetName().c_str());
        return E_FAIL;
    }

    for (auto& [typeFullName, methods] : _configuration.typeInjectionDescriptors)
    {
        mdTypeDef injectedTypeDef;
        if (FAILED(moduleDef.AddTypeDef(
            typeFullName,
            injectedTypeFlags,
            systemObjectTypeDef,
            &injectedTypeDef)))
        {
            LOG_F(ERROR, "Could not inject type %s into module %s.",
                typeFullName.c_str(),
                moduleDef.GetName().c_str());
            continue;
        }

        LOG_F(INFO, "Injected type %s (%d) into module %s.",
            typeFullName.c_str(),
            injectedTypeDef,
            moduleDef.GetName().c_str());

        _client.Send(LibIPC::Helpers::CreateTypeDefinitionInjectionMsg(
            CreateMetadataMsg(),
            moduleDef.GetModuleId(),
            injectedTypeDef,
            typeFullName));

        LibProfiler::InjectedMethodsMap injectedMethods;
        for (auto& [methodName, eventType, captureStackTrace, methodSignatureDescriptor] : methods)
        {
            mdMethodDef injectedMethodDef;
            auto const methodSignature = SerializeMethodSignatureDescriptor(
                methodSignatureDescriptor,
                moduleDef);

            if (FAILED(moduleDef.AddMethodDef(
                methodName,
                injectedMethodFlags,
                injectedTypeDef,
                methodSignature.data(),
                methodSignature.size(),
                injectedMethodImplFlags,
                &injectedMethodDef)))
            {
                LOG_F(ERROR, "Could not inject method %s into type %s in module %s.",
                    methodName.c_str(),
                    typeFullName.c_str(),
                    moduleDef.GetName().c_str());
                continue;
            }

            std::vector<BYTE> methodBody { static_cast<BYTE>(0b00000110), CEE_RET };
            if (IsFieldAccessEvent(eventType) &&
                FAILED(CreateFieldAccessHelperBody(moduleDef, injectedMethodDef, eventType, captureStackTrace, methodBody)))
            {
                LOG_F(ERROR, "Could not create body for injected field access helper %s in module %s. Its accesses will not be reported.",
                    methodName.c_str(),
                    moduleDef.GetName().c_str());
                methodBody = { static_cast<BYTE>(0b00000110), CEE_RET };
            }

            void* rawNewMethodBody;
            if (FAILED(moduleDef.AllocMethodBody(static_cast<ULONG>(methodBody.size()), &rawNewMethodBody)))
            {
                LOG_F(ERROR, "Could not allocate memory for injected method %s in module %s.",
                    methodName.c_str(),
                    moduleDef.GetName().c_str());
                return E_FAIL;
            }
            const auto newMethodBody = static_cast<BYTE*>(rawNewMethodBody);
            std::memcpy(newMethodBody, methodBody.data(), methodBody.size());
            if (FAILED(_corProfilerInfo->SetILFunctionBody(moduleDef.GetModuleId(), injectedMethodDef, newMethodBody)))
            {
                LOG_F(ERROR, "Could not set method body for injected method %s in module %s.",
                    methodName.c_str(),
                    moduleDef.GetName().c_str());
                return E_FAIL;
            }

            LOG_F(INFO, "Injected method %s (%d) into type %s in module %s.",
                methodName.c_str(),
                injectedMethodDef,
                typeFullName.c_str(),
                moduleDef.GetName().c_str());

            auto& injectedTokens = injectedMethods[eventType];
            (captureStackTrace ? injectedTokens.withStackCapture : injectedTokens.plain) = injectedMethodDef;
            _rewriteRegistry.AddStub(moduleDef.GetModuleId(), injectedMethodDef);
        }

        _rewriteRegistry.AddModuleInjectedMethods(moduleDef.GetModuleId(), injectedMethods);
    }

    return S_OK;
}

HRESULT Profiler::TypeInjector::CreateFieldAccessHelperBody(
    LibProfiler::ModuleDef& moduleDef,
    const mdMethodDef methodDef,
    const LibIPC::RecordedEventType eventType,
    const BOOL captureStackTrace,
    std::vector<BYTE>& body)
{
    if (_fieldAccessCallSignature == mdTokenNil)
    {
        mdTypeDef suppressGcTransitionTypeDef;
        if (FAILED(moduleDef.FindTypeDef("System.Runtime.CompilerServices.CallConvSuppressGCTransition", &suppressGcTransitionTypeDef)))
        {
            LOG_F(ERROR, "Could not find CallConvSuppressGCTransition in module %s.", moduleDef.GetName().c_str());
            return E_FAIL;
        }

        // unmanaged[SuppressGCTransition] void (FieldAccessHelperInfo*, UINT64, ObjectID)
        std::vector<BYTE> signature { IMAGE_CEE_CS_CALLCONV_UNMANAGED, 3, ELEMENT_TYPE_CMOD_OPT };
        BYTE compressedToken[4];
        const auto compressedTokenLength = CorSigCompressToken(suppressGcTransitionTypeDef, compressedToken);
        signature.insert(signature.end(), compressedToken, compressedToken + compressedTokenLength);
        signature.insert(signature.end(), { ELEMENT_TYPE_VOID, ELEMENT_TYPE_I, ELEMENT_TYPE_U8, ELEMENT_TYPE_I });
        if (FAILED(moduleDef.GetTokenFromSignature(signature.data(), static_cast<ULONG>(signature.size()), &_fieldAccessCallSignature)))
        {
            LOG_F(ERROR, "Could not create field access call signature in module %s.", moduleDef.GetName().c_str());
            return E_FAIL;
        }

        // unmanaged void ()
        constexpr BYTE stackSignature[] { IMAGE_CEE_CS_CALLCONV_UNMANAGED, 0, ELEMENT_TYPE_VOID };
        if (FAILED(moduleDef.GetTokenFromSignature(stackSignature, sizeof(stackSignature), &_fieldAccessStackCallSignature)))
        {
            LOG_F(ERROR, "Could not create field access stack call signature in module %s.", moduleDef.GetName().c_str());
            return E_FAIL;
        }

        // instance native int RuntimeTypeHandle::get_Value()
        mdTypeDef runtimeTypeHandleTypeDef;
        constexpr BYTE valueGetterSignature[] { IMAGE_CEE_CS_CALLCONV_HASTHIS, 0, ELEMENT_TYPE_I };
        if (FAILED(moduleDef.FindTypeDef("System.RuntimeTypeHandle", &runtimeTypeHandleTypeDef)) ||
            FAILED(moduleDef.FindMethodDef("get_Value", valueGetterSignature, sizeof(valueGetterSignature), runtimeTypeHandleTypeDef, &_runtimeTypeHandleValueGetter)))
        {
            LOG_F(ERROR, "Could not find RuntimeTypeHandle.get_Value in module %s.", moduleDef.GetName().c_str());
            return E_FAIL;
        }
    }

    const auto isInstance = IsInstanceFieldAccessEvent(eventType);
    const auto& helper = _fieldAccessHelpers.emplace_back(FieldAccessHelperInfo {
        moduleDef.GetModuleId(),
        methodDef,
        static_cast<USHORT>(eventType),
        isInstance,
        captureStackTrace != FALSE });

    std::vector<BYTE> code;
    if (captureStackTrace)
    {
        // CALLI unmanaged FieldAccessStackStub()
        EmitPointer(code, reinterpret_cast<const void*>(&FieldAccessStackStub));
        EmitCalli(code, _fieldAccessStackCallSignature);
    }

    // CALLI unmanaged[SuppressGCTransition] FieldAccessStub(&helper, instrumentationMark, &instance or declaringType.Value)
    EmitPointer(code, &helper);
    EmitOpcode(code, CEE_LDARG_0);
    if (isInstance)
    {
        EmitOpcode(code, CEE_LDARGA_S);
        EmitOpcode(code, 1);
        EmitOpcode(code, CEE_CONV_U);
    }
    else if (IsGenericStaticFieldAccessEvent(eventType))
    {
        EmitOpcode(code, CEE_LDARGA_S);
        EmitOpcode(code, 1);
        EmitToken(code, CEE_CALL, _runtimeTypeHandleValueGetter);
    }
    else
    {
        EmitOpcode(code, CEE_LDC_I4_0);
        EmitOpcode(code, CEE_CONV_U);
    }
    EmitPointer(code, reinterpret_cast<const void*>(&FieldAccessStub));
    EmitCalli(code, _fieldAccessCallSignature);
    EmitOpcode(code, CEE_RET);

    if (code.size() >= 64)
    {
        LOG_F(ERROR, "Field access helper body has %" SIZE_FORMAT " bytes and does not fit a tiny header.", code.size());
        return E_FAIL;
    }

    body.clear();
    body.push_back(static_cast<BYTE>((code.size() << 2) | CorILMethod_TinyFormat));
    body.insert(body.end(), code.cbegin(), code.cend());
    return S_OK;
}

HRESULT Profiler::TypeInjector::ImportInjectedTypes(
    const LibProfiler::AssemblyDef &assemblyDef,
    const LibProfiler::ModuleDef &moduleDef)
{
    if (_configuration.typeInjectionDescriptors.empty())
        return S_OK;

    const auto& coreModuleDef = *_metadataStore.GetModuleDef(_coreModule).get();
    const auto& coreAssemblyDef = *_metadataStore.GetAssemblyDef(coreModuleDef.GetAssemblyId()).get();
    const void* coreAssemblyPublicKeyData;
    ULONG coreAssemblyPublicKeyDataSize;
    ASSEMBLYMETADATA coreAssemblyMetadata{};
    DWORD coreAssemblyFlags;
    if (FAILED(coreAssemblyDef.GetProps(
        &coreAssemblyPublicKeyData,
        &coreAssemblyPublicKeyDataSize,
        &coreAssemblyMetadata,
        &coreAssemblyFlags)))
    {
        LOG_F(ERROR, "Could not obtain core assembly properties for type injection.");
        return E_FAIL;
    }

    mdAssemblyRef coreAssemblyRef;
    BOOL wasCoreAssemblyRefInjected;
    if (FAILED(assemblyDef.AddOrGetAssemblyRef(
        coreAssemblyDef.GetName(),
        coreAssemblyPublicKeyData,
        coreAssemblyPublicKeyDataSize,
        coreAssemblyMetadata,
        coreAssemblyFlags,
        &coreAssemblyRef,
        &wasCoreAssemblyRefInjected)))
    {
        LOG_F(ERROR, "Could not add reference to core assembly for type injection.");
        return E_FAIL;
    }

    // Generic static field access helpers take the declaring type's handle
    mdTypeRef runtimeTypeHandleRef;
    if (FAILED(moduleDef.FindTypeRefByName("System.RuntimeTypeHandle", &runtimeTypeHandleRef)) &&
        FAILED(moduleDef.AddTypeRef(coreAssemblyRef, "System.RuntimeTypeHandle", &runtimeTypeHandleRef)))
    {
        LOG_F(ERROR, "Could not import System.RuntimeTypeHandle into module %s.", moduleDef.GetName().c_str());
        return E_FAIL;
    }

    for (auto& [typeFullName, methods] : _configuration.typeInjectionDescriptors)
    {
        mdTypeRef typeRef;
        if (FAILED(moduleDef.AddTypeRef(
            coreAssemblyRef,
            typeFullName,
            &typeRef)))
        {
            LOG_F(ERROR, "Could not import injected type %s into module %s.",
                typeFullName.c_str(),
                moduleDef.GetName().c_str());
        }

        LibProfiler::InjectedMethodsMap injectedMethods;
        for (auto& [methodName, eventType, captureStackTrace, methodSignatureDescriptor] : methods)
        {
            mdMemberRef methodRef;
            auto const methodSignature = SerializeMethodSignatureDescriptor(
                methodSignatureDescriptor,
                moduleDef);

            if (FAILED(moduleDef.AddMethodRef(
                methodName,
                typeRef,
                methodSignature.data(),
                methodSignature.size(),
                &methodRef)))
            {
                LOG_F(ERROR, "Could not import injected method %s into type %s in module %s.",
                    methodName.c_str(),
                    typeFullName.c_str(),
                    moduleDef.GetName().c_str());
                continue;
            }

            auto& injectedTokens = injectedMethods[eventType];
            (captureStackTrace ? injectedTokens.withStackCapture : injectedTokens.plain) = methodRef;
        }

        _rewriteRegistry.AddModuleInjectedMethods(moduleDef.GetModuleId(), injectedMethods);
    }

    return S_OK;
}

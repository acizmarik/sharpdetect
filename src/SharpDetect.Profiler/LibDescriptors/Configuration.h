// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

#pragma once

#include <optional>
#include <string>
#include <vector>

#include "../lib/json/single_include/nlohmann/json.hpp"
#include "cor.h"

#include "FieldAccessIntrinsicDescriptor.h"
#include "MethodDescriptor.h"
#include "TypeInjectionDescriptor.h"

namespace Profiler
{
	struct Configuration
	{
		UINT eventMask;

		std::string sharedMemoryName;
		std::optional<std::string> sharedMemoryFile;
		UINT sharedMemorySize;
		std::string sharedMemorySemaphoreName;

		std::string commandQueueName;
		std::optional<std::string> commandQueueFile;
        UINT commandQueueSize;
        std::string commandSemaphoreName;

        std::string registrationQueueName;
        std::optional<std::string> registrationQueueFile;
        UINT registrationQueueSize;

        std::vector<MethodDescriptor> methodDescriptors;
        std::vector<FieldAccessIntrinsicDescriptor> fieldAccessIntrinsicDescriptors;
        std::vector<TypeInjectionDescriptor> typeInjectionDescriptors;
        BOOL enableFieldsAccessInstrumentation;
        std::vector<std::string> skipInstrumentationForAssemblies;
        std::vector<std::string> synchronizationTypes;
        BOOL enableStackTraceCollection {FALSE};
        UINT stackTraceCollectionMaxDepth {5};
        std::vector<std::string> stackTraceCollectionForFields;
    };

	void to_json(nlohmann::json& json, const Configuration& descriptor);
	void from_json(const nlohmann::json& json, Configuration& descriptor);
}

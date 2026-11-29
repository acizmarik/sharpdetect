// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.Core.Events.Profiler;

namespace SharpDetect.Plugins.Descriptors.Intrinsics;

public static class VolatileIntrinsicDescriptors
{
    private const string VolatileTypeName = "System.Threading.Volatile";
    private const string ThreadTypeName = "System.Threading.Thread";

    private static readonly CorElementType[] NumericTypes =
    [
        CorElementType.ELEMENT_TYPE_I1,
        CorElementType.ELEMENT_TYPE_U1,
        CorElementType.ELEMENT_TYPE_I2,
        CorElementType.ELEMENT_TYPE_U2,
        CorElementType.ELEMENT_TYPE_I4,
        CorElementType.ELEMENT_TYPE_U4,
        CorElementType.ELEMENT_TYPE_I8,
        CorElementType.ELEMENT_TYPE_U8,
        CorElementType.ELEMENT_TYPE_R4,
        CorElementType.ELEMENT_TYPE_R8,
        CorElementType.ELEMENT_TYPE_I,
        CorElementType.ELEMENT_TYPE_U
    ];

    private static readonly ArgumentTypeDescriptor[] VolatileTypes =
    [
        Sig.Boolean,
        .. NumericTypes.Select(Sig.Simple)
    ];

    private static readonly ArgumentTypeDescriptor[] ThreadVolatileTypes =
    [
        .. NumericTypes.Select(Sig.Simple),
        Sig.Object
    ];

    private static readonly FieldAccessIntrinsicDescriptor[] AllIntrinsics =
    [
        .. VolatileTypes.Select(type => CreateRead(VolatileTypeName, "Read", type, genericParametersCount: 0)),
        .. VolatileTypes.Select(type => CreateWrite(VolatileTypeName, "Write", type, genericParametersCount: 0)),
        CreateRead(VolatileTypeName, "Read", Sig.MethodTypeParameter(0), genericParametersCount: 1),
        CreateWrite(VolatileTypeName, "Write", Sig.MethodTypeParameter(0), genericParametersCount: 1),
        .. ThreadVolatileTypes.Select(type => CreateRead(ThreadTypeName, "VolatileRead", type, genericParametersCount: 0)),
        .. ThreadVolatileTypes.Select(type => CreateWrite(ThreadTypeName, "VolatileWrite", type, genericParametersCount: 0)),
    ];

    private static FieldAccessIntrinsicDescriptor CreateRead(
        string typeName,
        string methodName,
        ArgumentTypeDescriptor valueType,
        byte genericParametersCount)
    {
        return Create(
            typeName,
            methodName,
            signature: MethodSignatureDescriptor.ForStaticMethod(
                returnType: valueType,
                parameterTypes: [Sig.ByRef(valueType)],
                genericParametersCount),
            interpretation: FieldAccessIntrinsicInterpretation.VolatileRead);
    }

    private static FieldAccessIntrinsicDescriptor CreateWrite(
        string typeName,
        string methodName,
        ArgumentTypeDescriptor valueType,
        byte genericParametersCount)
    {
        return Create(
            typeName,
            methodName,
            signature: MethodSignatureDescriptor.ForStaticMethod(
                returnType: Sig.Void,
                parameterTypes: [Sig.ByRef(valueType), valueType],
                genericParametersCount),
            interpretation: FieldAccessIntrinsicInterpretation.VolatileWrite);
    }

    private static FieldAccessIntrinsicDescriptor Create(
        string typeName,
        string methodName,
        MethodSignatureDescriptor signature,
        FieldAccessIntrinsicInterpretation interpretation)
    {
        return new FieldAccessIntrinsicDescriptor(
            MethodName: methodName,
            DeclaringTypeFullName: typeName,
            VersionDescriptor: null,
            SignatureDescriptor: signature,
            Interpretation: interpretation);
    }

    public static IEnumerable<FieldAccessIntrinsicDescriptor> GetAllIntrinsics() => AllIntrinsics;
}

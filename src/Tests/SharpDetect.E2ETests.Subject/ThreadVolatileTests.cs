// Copyright 2026 Andrej Čižmárik and Contributors
// SPDX-License-Identifier: Apache-2.0

using SharpDetect.E2ETests.Subject.Helpers.DataRaces;
using SharpDetect.E2ETests.Subject.Helpers.Fields;

#pragma warning disable SYSLIB0054

namespace SharpDetect.E2ETests.Subject;

public static partial class Program
{
    public static void Test_Field_ThreadVolatileCall_ValueType_Static_Read()
    {
        _ = Thread.VolatileRead(ref StaticFieldValueType.Test_Field_ValueType_Static);
    }

    public static void Test_Field_ThreadVolatileCall_ValueType_Static_Write()
    {
        Thread.VolatileWrite(ref StaticFieldValueType.Test_Field_ValueType_Static, 123);
    }

    public static void Test_Field_ThreadVolatileCall_ValueType_Instance_Read()
    {
        var instance = new InstanceFieldValueType();
        _ = Thread.VolatileRead(ref instance.Test_Field_ValueType_Instance);
    }

    public static void Test_Field_ThreadVolatileCall_ValueType_Instance_Write()
    {
        var instance = new InstanceFieldValueType();
        Thread.VolatileWrite(ref instance.Test_Field_ValueType_Instance, 123);
    }

    public static void Test_Field_ThreadVolatileCall_ReferenceType_Static_Read()
    {
        _ = Thread.VolatileRead(ref StaticFieldReferenceType.Test_Field_ReferenceType_Static);
    }

    public static void Test_Field_ThreadVolatileCall_ReferenceType_Static_Write()
    {
        Thread.VolatileWrite(ref StaticFieldReferenceType.Test_Field_ReferenceType_Static, new object());
    }

    public static void Test_NoDataRace_ThreadVolatileFlag_PublishThenRead()
    {
        DataRace.Test_DataRace_ValueType_Static = 0;
        DataRace.Test_Atomic_ValueType_Static = 0;
        RunConcurrently(
            () =>
            {
                DataRace.Test_DataRace_ValueType_Static = 42;
                Thread.VolatileWrite(ref DataRace.Test_Atomic_ValueType_Static, 1);
            },
            () =>
            {
                var spinner = new SpinWait();
                while (Thread.VolatileRead(ref DataRace.Test_Atomic_ValueType_Static) == 0)
                    spinner.SpinOnce();

                _ = DataRace.Test_DataRace_ValueType_Static;
            });
    }

    public static void Test_DataRace_ThreadVolatileFlag_PlainWriteBeforeVolatileRead()
    {
        DataRace.Test_Atomic_ValueType_Static = 0;
        RunConcurrently(
            () => DataRace.Test_Atomic_ValueType_Static = 1,
            () =>
            {
                var spinner = new SpinWait();
                while (Thread.VolatileRead(ref DataRace.Test_Atomic_ValueType_Static) == 0)
                    spinner.SpinOnce();
            });
    }
}

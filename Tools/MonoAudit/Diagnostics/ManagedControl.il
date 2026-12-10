.assembly extern mscorlib {}
.assembly ManagedControl {}
.module ManagedControl.dll
.class public auto ansi sealed ManagedControl extends [mscorlib]System.Object
{
    .method public static int32 Invoke(int32) cil managed
    {
        .maxstack 2
        ldarg.0
        ldc.i4.2
        add
        ret
    }
}

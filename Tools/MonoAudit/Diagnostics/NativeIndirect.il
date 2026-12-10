.assembly extern mscorlib {}
.assembly NativeIndirect {}
.module NativeIndirect.dll
.class public auto ansi sealed NativeIndirect extends [mscorlib]System.Object
{
    .method public static int32 Invoke(native int, int32) cil managed
    {
        .maxstack 2
        ldarg.1
        ldarg.0
        calli unmanaged cdecl int32(int32)
        ret
    }
}

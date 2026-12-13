// The spotlight still illuminates geometry. Suppress the unsupported desktop
// scattering shell without a depth write, shadow caster or fragment workload.
Shader "Device/Beam"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            ColorMask 0
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(float3 p:POSITION):SV_POSITION { return float4(2,2,2,1); }
            half4 frag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}

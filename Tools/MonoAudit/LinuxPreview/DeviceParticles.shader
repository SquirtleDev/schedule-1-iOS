Shader "Custom/DeviceParticles"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            V vert(float3 pos:POSITION,half4 color:COLOR,float2 uv:TEXCOORD0)
            {
                V o; o.pos=TransformObjectToHClip(pos); o.color=color; o.uv=uv*2-1; return o;
            }
            half4 frag(V i):SV_Target
            {
                half a=saturate(1-dot(i.uv,i.uv));
                return half4(i.color.rgb,i.color.a*a*a);
            }
            ENDHLSL
        }
    }
}

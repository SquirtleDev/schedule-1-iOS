Shader "Custom/DeviceClouds"
{
    Properties
    {
        _CloudNoise ("Cloud noise", 2D) = "white" {}
        _CloudDensity ("Coverage", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudNoise); SAMPLER(sampler_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float _CloudDensity;
            CBUFFER_END
            float3 _SkyMiddleColor;
            struct Varyings { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings vert(float3 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clipPos = TransformWorldToHClip(o.world);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.world.xz / 210 + _Time.y * float2(0.001,0.0004);
                half n = SAMPLE_TEXTURE2D(_CloudNoise,sampler_CloudNoise,uv).r;
                n = lerp(n,SAMPLE_TEXTURE2D(_CloudNoise,sampler_CloudNoise,uv*2.7).r,0.25);
                float fade = 1 - smoothstep(125,330,distance(i.world.xz,GetCameraPositionWS().xz));
                half coverage = saturate(_CloudDensity);
                half alpha = coverage * fade * smoothstep(0.62,0.96,n+coverage*0.5);
                half3 tint = lerp(_SkyMiddleColor,1.0.xxx,saturate(_SkyMiddleColor.g));
                return half4(tint*(0.65+0.35*n),alpha);
            }
            ENDHLSL
        }
    }
}

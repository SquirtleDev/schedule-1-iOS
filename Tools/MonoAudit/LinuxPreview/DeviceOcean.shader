Shader "Custom/DeviceOcean"
{
    Properties
    {
        _BumpMap ("Ripples", 2D) = "bump" {}
        _BaseColor ("Deep water", Color) = (0.01,0.015,0.019,1)
        _ReflectionStrength ("Reflection strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _ReflectionStrength;
            CBUFFER_END
            float3 _SkyUpperColor, _SkyMiddleColor, _SkyLowerColor;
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
                float2 uv = i.world.xz / 24;
                float2 drift = _Time.y * float2(0.012,0.006);
                half2 ripple = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv+drift)).xy;
                ripple += UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv*1.7-drift.yx)).xy;
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 normal = normalize(float3(ripple.x*0.19,1,ripple.y*0.19));
                float h = saturate(reflect(-view,normal).y);
                float3 sky = lerp(_SkyLowerColor,_SkyMiddleColor,smoothstep(0,0.28,h));
                sky = lerp(sky,_SkyUpperColor,smoothstep(0.19,0.95,h));
                float angle = 1 - saturate(dot(view,normal));
                float fresnel = 0.12 + 0.65 * angle*angle*angle*angle*angle;
                return half4(lerp(_BaseColor.rgb,sky,saturate(fresnel*_ReflectionStrength)),1);
            }
            ENDHLSL
        }
    }
}

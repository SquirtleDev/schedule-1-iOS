Shader "Custom/DevicePines"
{
    Properties
    {
        _BaseMap ("Tree views", 2D) = "white" {}
        _Cutoff ("Alpha threshold", Range(0,1)) = 0.32
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Cutoff;
            CBUFFER_END
            struct Attributes { float3 pos:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half fog:TEXCOORD1; half3 light:TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 baseWS = TransformObjectToWorld(float3(0,0,0));
                float2 delta = GetCameraPositionWS().xz-baseWS.xz;
                float2 look = delta * rsqrt(max(dot(delta,delta),0.0001));
                float2 right = float2(-look.y,look.x);
                float2 axis = TransformObjectToWorldDir(float3(0,0,1)).xz;
                float viewAngle = atan2(dot(axis,right),dot(axis,look));
                float frame = floor(viewAngle * (16.0/PI) + 32.5);
                frame -= 32*floor(frame/32);
                float row = floor(frame/8);
                float size = length(mul((float3x3)GetObjectToWorldMatrix(),float3(0,1,0)));
                float3 world = baseWS + size * float3(right.x*v.pos.x,v.pos.y,right.y*v.pos.x);
                Varyings o;
                o.pos = TransformWorldToHClip(world);
                o.uv = (float2(frame-8*row,row)+lerp(0.015,0.985,v.uv))/float2(8,4);
                o.fog = ComputeFogFactor(o.pos.z);
                Light sun = GetMainLight();
                o.light = SampleSH(half3(0,1,0)) + sun.color * (0.32+0.28*saturate(sun.direction.y));
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half4 tree = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                clip(tree.a-_Cutoff);
                return half4(MixFog(tree.rgb*i.light,i.fog),1);
            }
            ENDHLSL
        }
    }
}

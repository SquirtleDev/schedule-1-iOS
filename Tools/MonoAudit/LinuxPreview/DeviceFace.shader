Shader "Device/Face"
{
    Properties
    {
        _Layer_1_Texture("Layer 1", 2D) = "black" {}
        _Layer_1_Color("Tint 1", Color) = (1,1,1,0)
        _Layer_2_Texture("Layer 2", 2D) = "black" {}
        _Layer_2_Color("Tint 2", Color) = (1,1,1,0)
        _Layer_3_Texture("Layer 3", 2D) = "black" {}
        _Layer_3_Color("Tint 3", Color) = (1,1,1,0)
        _Layer_4_Texture("Layer 4", 2D) = "black" {}
        _Layer_4_Color("Tint 4", Color) = (1,1,1,0)
        _Layer_5_Texture("Layer 5", 2D) = "black" {}
        _Layer_5_Color("Tint 5", Color) = (1,1,1,0)
        _Layer_6_Texture("Layer 6", 2D) = "black" {}
        _Layer_6_Color("Tint 6", Color) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Blend One OneMinusSrcAlpha
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Layer_1_Texture); SAMPLER(sampler_Layer_1_Texture); half4 _Layer_1_Color;
            TEXTURE2D(_Layer_2_Texture); SAMPLER(sampler_Layer_2_Texture); half4 _Layer_2_Color;
            TEXTURE2D(_Layer_3_Texture); SAMPLER(sampler_Layer_3_Texture); half4 _Layer_3_Color;
            TEXTURE2D(_Layer_4_Texture); SAMPLER(sampler_Layer_4_Texture); half4 _Layer_4_Color;
            TEXTURE2D(_Layer_5_Texture); SAMPLER(sampler_Layer_5_Texture); half4 _Layer_5_Color;
            TEXTURE2D(_Layer_6_Texture); SAMPLER(sampler_Layer_6_Texture); half4 _Layer_6_Color;

            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; };
            V vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 paint(half4 skin,half4 layer,half4 tint)
            {
                half a=saturate(layer.a*tint.a);
                return skin*(1-a)+half4(layer.rgb*tint.rgb,1)*a;
            }
            float _DeviceMenuFill;
            half3 diffuse(Light source, half3 normalWS)
            {
                return source.color*saturate(dot(normalWS,source.direction))*source.distanceAttenuation*source.shadowAttenuation;
            }
            half4 frag(V i):SV_Target
            {
                half4 albedo=0;
                albedo=paint(albedo,SAMPLE_TEXTURE2D(_Layer_1_Texture,sampler_Layer_1_Texture,i.uv),_Layer_1_Color);
                albedo=paint(albedo,SAMPLE_TEXTURE2D(_Layer_2_Texture,sampler_Layer_2_Texture,i.uv),_Layer_2_Color);
                albedo=paint(albedo,SAMPLE_TEXTURE2D(_Layer_3_Texture,sampler_Layer_3_Texture,i.uv),_Layer_3_Color);
                albedo=paint(albedo,SAMPLE_TEXTURE2D(_Layer_4_Texture,sampler_Layer_4_Texture,i.uv),_Layer_4_Color);
                albedo=paint(albedo,SAMPLE_TEXTURE2D(_Layer_5_Texture,sampler_Layer_5_Texture,i.uv),_Layer_5_Color);
                albedo=paint(albedo,SAMPLE_TEXTURE2D(_Layer_6_Texture,sampler_Layer_6_Texture,i.uv),_Layer_6_Color);
                half3 n=normalize(i.n);
                if (_DeviceMenuFill > 0) return half4(albedo.rgb * (_DeviceMenuFill + 0.23h * n.y),albedo.a);
                half3 light=SampleSH(n)+diffuse(GetMainLight(TransformWorldToShadowCoord(i.world)),n);
                #if defined(_ADDITIONAL_LIGHTS)
                int count=GetAdditionalLightsCount();
                for(int k=0;k<count;++k) light+=diffuse(GetAdditionalLight((uint)k,i.world),n);
                #endif
                return half4(albedo.rgb*max(light,_DeviceMenuFill),albedo.a);
            }
            ENDHLSL
        }
    }
}

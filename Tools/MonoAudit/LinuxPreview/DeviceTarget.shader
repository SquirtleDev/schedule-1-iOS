Shader "Device/WateringTarget"
{
    Properties {
        _BaseMap ("Marker",2D)="white" {}
        _BaseColor ("Tint",Color)=(1,1,1,1)
        _Color ("Color",Color)=(1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZWrite Off ZTest LEqual Offset -2,-2 Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float4 _BaseMap_ST;
            half4 _BaseColor;
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            V vert(float4 vertex:POSITION,float2 uv:TEXCOORD0) {
                V o;o.pos=TransformObjectToHClip(vertex.xyz);o.uv=TRANSFORM_TEX(uv,_BaseMap);return o;
            }
            half4 frag(V i):SV_Target {
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
                clip(c.a-.02h);
                return c;
            }
            ENDHLSL
        }
    }
}

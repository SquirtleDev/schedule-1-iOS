Shader "Device/SoilCoverage"
{
    Properties {
        _MainTex ("Coverage",2D)="black" {}
        _MainColor ("Tint",Color)=(0,0,0,1)
        _Transparency ("Strength",Range(0,1))=0.6
        _Round ("Round pot",Float)=0
    }
    SubShader {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZWrite Off ZTest LEqual Offset -1,-1 Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            half4 _MainColor;
            half _Transparency, _Round;
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            V vert(float4 vertex:POSITION,float2 uv:TEXCOORD0) {
                V o;o.pos=TransformObjectToHClip(vertex.xyz);o.uv=uv;return o;
            }
            half4 frag(V i):SV_Target {
                float2 d=i.uv-.5;
                if(_Round>.5) clip(.24-dot(d,d));
                // The pour kernel writes coverage into a single-channel render texture.
                half coverage=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).r;
                return half4(_MainColor.rgb,saturate(coverage*_Transparency*_MainColor.a));
            }
            ENDHLSL
        }
    }
}

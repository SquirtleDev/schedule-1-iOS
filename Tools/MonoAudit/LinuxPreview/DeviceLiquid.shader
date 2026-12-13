Shader "Device/Liquid"
{
    Properties
    {
        _Color1("Liquid", Color) = (0.32,0.65,0.83,0.45)
        _Color2("Surface", Color) = (0.65,0.88,1,0.5)
        _LevelPos("Surface height", Float) = 0
        _Level("Fill", Float) = 1
        _EmissionColor("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _LevelPos,_Level;
            half4 _Color1,_Color2,_EmissionColor;
            struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0;};
            V vert(float3 p:POSITION)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.world.y=min(o.world.y,_LevelPos);
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                clip(_Level-0.0001);
                half4 c=lerp(_Color1,_Color2,saturate(1-abs(_LevelPos-i.world.y)*100));
                return half4(c.rgb+_EmissionColor.rgb,saturate(2*c.a));
            }
            ENDHLSL
        }
    }
}

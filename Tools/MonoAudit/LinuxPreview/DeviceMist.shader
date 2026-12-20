Shader "Custom/DeviceMist"
{
    SubShader
    {
        Tags { "Queue"="Transparent-200" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _MistTint;
            float _MistDensity, _SunVisible;
            struct V {float4 pos:SV_POSITION;};
            V vert(float3 v:POSITION) { V o; o.pos=float4(v.xy,0.5,1); return o; }
            half4 frag(V i):SV_Target
            {
                float2 uv = i.pos.xy / _ScaledScreenParams.xy;
                float z = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                #endif
                float3 origin=GetCameraPositionWS();
                float3 delta=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP)-origin;
                float distanceWS=length(delta);
                float3 ray=delta/max(distanceWS,.001);
                Light sun=GetMainLight();
                // Corgi ScreenSpaceGodRays medium pass, Global Volume Profile.
                // Integrate along the depth ray in the existing atmosphere pass.
                float stepSize=min(distanceWS,32.0)/16;
                float jitter=frac(sin(dot(uv,float2(12.9898,78.233)))*43758.546875)*.4;
                const float g=-.799;
                // Equivalent to pow(d, 1.5) on the positive phase domain.
                float d=max(1+g*g-2*g*clamp(dot(ray,-sun.direction),-1,1),1e-6);
                float phase=(1-g*g)/(12.56637096*d*sqrt(d));
                float light=0;
                [branch] if(_SunVisible>0)
                [loop] for(int k=0;k<15;k++)
                {
                    float3 p=origin+ray*(jitter+k*stepSize);
                    light+=MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                }
                float path=saturate(distanceWS/32.0);
                float3 rays=min(sun.color*(light*phase*.08/16),.075)*path*_SunVisible;
                float fogStep=min(distanceWS,170.0)/10;
                float optical=0;
                [unroll] for(int j=0;j<10;j++)
                {
                    float y=origin.y+ray.y*((j+.5)*fogStep);
                    optical+=exp2(-max(y-2,0)*.055)*fogStep*_MistDensity;
                }
                float alpha=1-exp(-optical);
                return half4(_MistTint.rgb*alpha+rays,alpha);
            }
            ENDHLSL
        }
    }
}

Shader "Custom/ScheduleOneSky"
{
    Properties
    {
        _SunTexture ("Sun", 2D) = "white" {}
        _MoonTexture ("Moon", 2D) = "white" {}
        _SunSizeModifier ("Sun diameter", Float) = 0.15
        _MoonSizeModifier ("Moon diameter", Float) = 0.15
        _SunShine ("Sun glow", Color) = (1,1,1,1)
        _MoonShine ("Moon glow", Color) = (1,1,1,1)
        _StarShine ("Stars", Color) = (1,1,1,1)
        _StarFadeOutStart ("Dawn", Float) = 0.074
        _StarFadeOutEnd ("Day", Float) = 0.277
        _StarFadeInStart ("Dusk", Float) = 0.77
        _StarFadeInEnd ("Night", Float) = 0.961
        _FogInfluence ("Horizon haze", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_SunTexture); SAMPLER(sampler_SunTexture);
            TEXTURE2D(_MoonTexture); SAMPLER(sampler_MoonTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 _SunShine, _MoonShine, _StarShine;
                float _SunSizeModifier, _MoonSizeModifier, _FogInfluence;
                float _StarFadeOutStart, _StarFadeOutEnd, _StarFadeInStart, _StarFadeInEnd;
            CBUFFER_END
            // Supplied by the live weather and day/night controllers.
            float3 _SkyUpperColor, _SkyMiddleColor, _SkyLowerColor, _FogColor;
            float3 _SunDirection, _MoonDirection, _SunColor, _MoonColor;
            float _TimeOfDay;
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings SkyVertex(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.ray = positionOS.xyz;
                return o;
            }
            float2 discUV(float3 ray, float3 axis, float diameter)
            {
                float3 up = abs(axis.y) > 0.999 ? float3(0,0,1) : float3(0,1,0);
                float3 side = normalize(cross(up,axis));
                return 0.5 + float2(dot(ray,side),dot(ray,cross(axis,side))) / max(0.01,diameter);
            }
            half4 SkyFragment(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float h = saturate(ray.y);
                float3 sky = lerp(_SkyLowerColor,_SkyMiddleColor,smoothstep(0,0.28,h));
                sky = lerp(sky,_SkyUpperColor,smoothstep(0.19,0.95,h));
                sky = lerp(sky,_FogColor,_FogInfluence * (1-smoothstep(0,0.085,h)));
                if (dot(_SkyUpperColor,_SkyUpperColor)+dot(_SkyLowerColor,_SkyLowerColor)<0.000001)
                    sky = lerp(unity_AmbientEquator.rgb,unity_AmbientSky.rgb,smoothstep(0,0.75,h));
                float night = 1-smoothstep(_StarFadeOutStart,_StarFadeOutEnd,_TimeOfDay)
                                +smoothstep(_StarFadeInStart,_StarFadeInEnd,_TimeOfDay);
                float3 cell = ray*175;
                float3 hash = frac(floor(cell)*float3(.1031,.11369,.13787));
                hash += dot(hash,hash.yzx+19.19);
                float seed = frac((hash.x+hash.y)*hash.z);
                float star = 1-smoothstep(.04,.31,length(frac(cell)-.5));
                sky += min(_StarShine.rgb*.06,1.0)*star*step(.987,seed)*night*smoothstep(.06,.42,h);
                float3 sun = -_SunDirection*rsqrt(max(1e-5,dot(_SunDirection,_SunDirection)));
                float3 moon = -_MoonDirection*rsqrt(max(1e-5,dot(_MoonDirection,_MoonDirection)));
                float ds = saturate(dot(ray,sun)), dm = saturate(dot(ray,moon));
                float2 s = discUV(ray,sun+float3(0,0,.00001),min(_SunSizeModifier,.076));
                float2 m = discUV(ray,moon+float3(0,0,.00001),_MoonSizeModifier);
                half4 st = SAMPLE_TEXTURE2D(_SunTexture,sampler_SunTexture,saturate(s));
                half4 mt = SAMPLE_TEXTURE2D(_MoonTexture,sampler_MoonTexture,saturate(m));
                float above = smoothstep(-.03,.04,ray.y);
                sky += above*(pow(ds,64)*float3(.44,.22,.055)+pow(ds,650)*float3(1.05,.68,.18)+
                              pow(dm,120)*min(_MoonShine.rgb*.009,0.12)*_MoonColor);
                sky = lerp(sky,mt.rgb*_MoonColor,above*mt.a*step(.96,dm)*step(length(m-.5),.5));
                sky = lerp(sky,max(st.rgb*min(_SunColor,1.25),float3(2.35,2.1,1.6)),above*st.a*step(.96,ds)*step(length(s-.5),.5));
                return half4(max(0,sky),1);
            }
            ENDHLSL
        }
    }
}

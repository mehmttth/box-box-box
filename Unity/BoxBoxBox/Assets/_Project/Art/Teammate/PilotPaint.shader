Shader "BBB/Pilot/Painted"
{
    Properties
    {
        [MainTexture] _BaseMap ("Paint sRGB",2D)="white"{}
        [MainColor] _BaseColor ("Surface",Color)=(1,1,1,1)
        _MaskMap ("Mask linear (R team, G smoothness)",2D)="black"{}
        _Pigment ("Pigment linear",2D)="gray"{}
        _TeamColor ("Team",Color)=(.21176,.68235,.25882,1)
        _TeamMix ("Team weight",Range(0,1))=0
        _UseAtlas ("Atlas",Float)=1
        _Smoothness ("Smoothness",Range(0,1))=.15
        _UnlitShare ("Paint share",Range(0,1))=.42
        _SpecStrength ("Highlight",Range(0,1))=.05
        _Grain ("Brush intensity",Range(0,.4))=0
        _Ink ("Edge ink",Range(0,1))=.60
        _Tiling ("Strokes per metre",Float)=2.4
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _TeamColor;
            float _TeamMix,_UseAtlas,_Smoothness,_UnlitShare,_SpecStrength,_Grain,_Ink,_Tiling;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        TEXTURE2D(_Pigment); SAMPLER(sampler_Pigment);
        struct Attributes { float4 pos:POSITION; float3 nor:NORMAL; float2 uv:TEXCOORD0; };
        struct Varyings {
            float4 clipPos:SV_POSITION;
            float3 world:TEXCOORD0;
            half3 nor:TEXCOORD1;
            float2 uv:TEXCOORD2;
            float3 obj:TEXCOORD3;
            half3 dir:TEXCOORD4;
            half fog:TEXCOORD5;
        };
        Varyings Vert(Attributes v)
        {
            Varyings o;
            o.world=TransformObjectToWorld(v.pos.xyz);
            o.clipPos=TransformWorldToHClip(o.world);
            o.nor=TransformObjectToWorldNormal(v.nor);
            o.uv=v.uv; o.obj=v.pos.xyz*_Tiling;
            o.dir=v.nor; o.fog=ComputeFogFactor(o.clipPos.z);
            return o;
        }
        half4 EmptyFrag(Varyings i):SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Name "Paint"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Paint
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half3 Ramp(half t)
            {
                half3 a=lerp(half3(.50,.50,.64),half3(.66,.65,.75),smoothstep(.15,.42,t));
                a=lerp(a,half3(.93,.91,.90),smoothstep(.42,.58,t));
                a=lerp(a,half3(1.03,1,.95),smoothstep(.58,.76,t));
                return lerp(a,half3(1.14,1.10,1),smoothstep(.76,.92,t));
            }
            half4 Paint(Varyings i):SV_Target
            {
                half3 col=_BaseColor.rgb;
                half gloss=_Smoothness;
                UNITY_BRANCH if (_UseAtlas>.5)
                {
                    half2 mask=SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,i.uv).rg;
                    col*=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                    col*=lerp(half3(1,1,1),_TeamColor.rgb/half3(.03689,.42327,.05448),mask.r*_TeamMix);
                    gloss=mask.g;
                }
                UNITY_BRANCH if (_Grain>.001)
                {
                    half3 w=i.dir*i.dir; w*=w; w/=max(w.x+w.y+w.z,.0001);
                    half3 stroke=SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,i.obj.zy).rgb*w.x
                        +SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,i.obj.xz).rgb*w.y
                        +SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,i.obj.xy).rgb*w.z;
                    col*=1+_Grain*dot(stroke-.5,half3(2.4,1.7,.63));
                }
                half3 n=normalize(i.nor);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 sc=TransformWorldToShadowCoord(i.world);
                #endif
                Light sun=GetMainLight(sc);
                half lit=saturate(sun.shadowAttenuation*sun.distanceAttenuation);
                half t=saturate(dot(n,sun.direction)*.5+.5);
                half3 bounce=clamp(SampleSH(n),half3(.08,.08,.1),half3(1,1,1));
                half3 key=Ramp(t)*lerp(half3(1,1,1),min(sun.color,half3(1.4,1.4,1.4)),.35);
                half3 shade=lerp(half3(.42,.42,.54)+bounce*.16,key,lit);
                col*=lerp(shade,half3(1,1,1),_UnlitShare);
                half spec=pow(saturate(dot(n,SafeNormalize(view+sun.direction))),lerp(12,96,gloss));
                col+=lit*_SpecStrength*gloss*smoothstep(.28,.85,spec)*smoothstep(.45,.75,t);
                half edge=(1-smoothstep(.012,.145,saturate(dot(view,n))))*_Ink;
                return half4(MixFog(lerp(col,half3(.009,.015,.011),edge),i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment EmptyFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Varyings ShadowVert(Attributes v)
            {
                Varyings o=Vert(v);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 dir=normalize(_LightPosition-o.world);
                #else
                    float3 dir=_LightDirection;
                #endif
                o.clipPos=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.world,o.nor,dir)));
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Varyings i):SV_Target {return i.clipPos.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Varyings i):SV_Target
            {
                float3 n=normalize(i.nor);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
}

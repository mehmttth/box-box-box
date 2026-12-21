// Ground decals for the environment (tyre marks, stains, floor wear).
// Unlit, alpha blended, no depth write. Darkening decals (black colour) blend
// as (1 - a) * dst, i.e. a multiply that stays correct in light and shadow.
// Alpha = texture alpha * vertex alpha * _Color.a, so one material and one
// draw call can carry marks of different strengths. Fades out with distance
// (_Fade.x..y metres) so far marks never shimmer or outline the horizon.
Shader "BBB/EnvDecal"
{
    Properties
    {
        _BaseMap ("Texture (alpha = mask)", 2D) = "white" {}
        _Color ("Color", Color) = (0, 0, 0, 1)
        _Fade ("Fade start/end (m)", Vector) = (60, 140, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                float4 _Fade;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; float dist : TEXCOORD1; };
            V vert (A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                float3 w = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(w);
                o.dist = distance(w, _WorldSpaceCameraPos);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.c = i.c;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 col = half4(_Color.rgb * t.rgb * i.c.rgb, t.a * i.c.a * _Color.a);
                col.a *= 1.0 - saturate((i.dist - _Fade.x) / max(1.0, _Fade.y - _Fade.x));
                return col;
            }
            ENDHLSL
        }
    }
}

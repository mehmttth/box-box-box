// Inverted hull outline for the targeted object. The hull is pushed out along
// a blend of the vertex normal and the direction from the mesh centre, so the
// hard edges of flat-shaded low-poly meshes do not crack open.
Shader "BBB/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.62, 0.22, 1)
        _Width ("Width (per metre of distance)", Float) = 0.0035
        _Center ("Mesh centre (object space)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float4 _Center;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                float3 radial = i.positionOS.xyz - _Center.xyz;
                float3 dirOS = normalize(normalize(radial + 1e-5) * 0.55 + normalize(i.normalOS) * 0.45);
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float3 dws = normalize(TransformObjectToWorldDir(dirOS));
                float dist = distance(ws, GetCameraPositionWS());
                ws += dws * _Width * clamp(dist, 0.3, 6.0);
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag (Varyings i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}

Shader "BBB/Circuit"
{
    Properties
    {
        _Sky ("Horizon", Color) = (0.52,0.83,0.93,1)
        _Tint ("Weather", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Sky;
                half4 _Tint;
            CBUFFER_END
            struct Input { float3 pointOS : POSITION; half4 tint : COLOR; };
            struct Output { float4 clipPos : SV_POSITION; half3 tint : TEXCOORD0; };
            Output vert(Input input)
            {
                Output o;
                o.clipPos=TransformObjectToHClip(input.pointOS);
                half3 rgb=input.tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb=SRGBToLinear(rgb);
                #endif
                o.tint=lerp(rgb*_Tint.rgb,_Sky.rgb,smoothstep(88.0,210.0,o.clipPos.w));
                return o;
            }
            half4 frag(Output input) : SV_Target { return half4(input.tint,1); }
            ENDHLSL
        }
    }
}

Shader "Game/Puzzle Cable Glow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (1, 0.72, 0.08, 1)
        _GlowWidth ("Glow Width", Float) = 0.012
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "CableGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha One
            ColorMask RGB
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _GlowWidth;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS) + output.normalWS * _GlowWidth;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normalWS),
                    GetWorldSpaceNormalizeViewDir(input.positionWS)));
                // Fade the edge of the shell and leave the centre of the cable clear.
                half opacity = smoothstep(0.03h, 0.37h, facing) * (1.0h - smoothstep(0.42h, 0.76h, facing));
                return half4(_GlowColor.rgb, opacity * _GlowColor.a * 0.65h);
            }
            ENDHLSL
        }
    }
}

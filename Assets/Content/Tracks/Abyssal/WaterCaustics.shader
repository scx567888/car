Shader "Coastline/Water Caustics"
{
    Properties { _Strength ("Strength", Range(0,1)) = .16 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        ZWrite Off
        Blend One One
        Offset -1, -1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz*.98;
                float t = _Time.y;
                float first = sin(p.x*1.4+p.y*.62+sin(p.y*1.2-t*.75)+t*.44);
                float second = sin(-p.x*.6+p.y*1.55+sin(p.x*.93+t*.68)-t*.30);
                half focus = pow(saturate(1-abs(first*.65+second*.59)),7);
                half patches = smoothstep(-.48,.74,sin(p.x*.25+p.y*.09)+cos(p.y*.20-t*.2)*.5);
                half fade = 1-smoothstep(17,102,length(input.world-GetCameraPositionWS()));
                return half4(half3(.30,.80,.83)*focus*patches*fade*_Strength,0);
            }
            ENDHLSL
        }
    }
}

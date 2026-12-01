Shader "Coastline/Pressure Glass"
{
    Properties { _Tint ("Tint", Color) = (0.14,0.52,0.60,0.2) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Front
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetCameraPositionWS() - input.world;
                float distanceFade = saturate(1 - length(view) / 210);
                half grazing = pow(1 - saturate(abs(dot(normalize(input.normal),normalize(view)))), 3);
                float2 p = input.world.xz;
                float wave = sin(dot(p,float2(.19,.28)) + sin(p.y*.32 - _Time.y*.8)) *
                             cos(dot(p,float2(.29,-.12)) + _Time.y*.75);
                half reflection = smoothstep(.48,.98,wave) * (.23 + .48*grazing);
                half join = 1-smoothstep(.005,.023,abs(frac(input.uv.y)-.5));
                half3 tint = lerp(_Tint.rgb, half3(.36,.78,.83), grazing*.65) + reflection*.4;
                return half4(tint, (_Tint.a*.32 + grazing*.21 + reflection*.34 + join*.085)*distanceFade);
            }
            ENDHLSL
        }
    }
}

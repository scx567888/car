Shader "Coastline/Orbital Road Wear"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-12" "RenderType"="Transparent" }
        ZWrite Off Offset -1,-1
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half fringe = smoothstep(0,.26,min(uv.x,1-uv.x));
                half ends = smoothstep(0,.15,min(uv.y,1-uv.y));
                half grit = frac(sin(dot(floor(uv*float2(52,192)),float2(17.31,26.87)))*2437.32);
                return half4(MixFog(input.color.rgb,input.fog), input.color.a*fringe*ends*(.46+.54*grit));
            }
            ENDHLSL
        }
    }
}

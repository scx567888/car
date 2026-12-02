Shader "Coastline/Orbital Rings"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 ringPosition : TEXCOORD1; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; o.ringPosition=v.positionOS.xyz; return o; }
            half4 Frag(Varyings i):SV_Target
            {
                float t=i.uv.x;
                float gaps=smoothstep(.012,.076,t)*(1.0-smoothstep(.87,.995,t))*(1.0-.85*exp(-pow((t-.65)*28.0,2)));
                float ripple=.64+.23*sin(t*94.0)+.09*sin(t*236.0);
                float lit=smoothstep(-.75,.1,dot(normalize(i.ringPosition), normalize(float3(-.9,0,.35))));
                return half4(lerp(float3(.13,.24,.34),float3(.52,.56,.61),saturate(t+.12*ripple))*(.35+.65*lit),gaps*ripple*.65);
            }
            ENDHLSL
        }
    }
}


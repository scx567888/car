Shader "Coastline/Alpine Watershed"
{
    Properties
    {
        _BaseMap ("Basin colors", 2D) = "white" {}
        _Rock ("Granite and scree", 2D) = "gray" {}
        _Soil ("Forest floor", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            TEXTURE2D(_Soil); SAMPLER(sampler_Soil);
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world=TransformObjectToWorld(input.positionOS.xyz);
                output.normal=TransformObjectToWorldNormal(input.normalOS);
                output.positionCS=TransformWorldToHClip(output.world);
                output.uv=input.uv;
                output.fog=ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half3 Granite(float3 position, float3 normal)
            {
                float3 weights=pow(abs(normal),4);
                weights/=max(.001,weights.x+weights.y+weights.z);
                return SAMPLE_TEXTURE2D(_Rock,sampler_Rock,position.zy).rgb*weights.x+
                       SAMPLE_TEXTURE2D(_Rock,sampler_Rock,position.xz).rgb*weights.y+
                       SAMPLE_TEXTURE2D(_Rock,sampler_Rock,position.xy).rgb*weights.z;
            }

            half4 Frag(Varyings input):SV_Target
            {
                float3 n=normalize(input.normal);
                float3 p=input.world;
                half3 landscape=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                half3 forest=SAMPLE_TEXTURE2D(_Soil,sampler_Soil,p.xz/62).rgb;
                half3 brokenGround=Granite(p/57,n);
                half seams=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,float2((p.x+.61*p.z)/360,p.y/81)).r;
                half rock=smoothstep(.22,.61,1-n.y+seams*.31)*smoothstep(40,152,p.y);
                half snow=smoothstep(515+seams*220,970,p.y)*smoothstep(.57,.91,n.y);
                half3 grassColor=landscape*(.63+1.08*forest.r);
                half3 stoneColor=lerp(landscape,float3(.195,.210,.211),.37)*(.66+1.12*brokenGround);
                half3 ice=float3(.58,.65,.72)*(.53+brokenGround.r*.47+seams*.27);
                half3 albedo=lerp(lerp(grassColor,stoneColor,rock),ice,snow*.76);
                Light key=GetMainLight();
                half3 lit=albedo*(SampleSH(n)+key.color*(.16+.66*saturate(dot(n,key.direction))));
                return half4(MixFog(lit,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}

Shader "Coastline/Weathered Shoulder"
{
    Properties
    {
        _Gravel ("Gravel", 2D) = "white" {}
        _Dirt ("Dirt", 2D) = "white" {}
        _AggregateNormal ("Aggregate normal", 2D) = "bump" {}
        _GravelTint ("Gravel tint", Color) = (.81,.79,.73,1)
        _DirtTint ("Dirt tint", Color) = (.87,.83,.66,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-23" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1,-1

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Gravel); SAMPLER(sampler_Gravel);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_AggregateNormal); SAMPLER(sampler_AggregateNormal);
            CBUFFER_START(UnityPerMaterial)
                half4 _GravelTint;
                half4 _DirtTint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 verge : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.verge = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f *= f * (3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),
                            lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 world = input.positionWS.xz;
                float widthNoise = Noise(world*.66) * .63 + Noise(world*2.87) * .37;
                half dirt = smoothstep(.30,.91,input.verge.x+(widthNoise-.5)*.46);
                half edge = 1-smoothstep(.82,1.0,input.verge.x+(widthNoise-.5)*.17);
                half tarmacEdge = smoothstep(0,.054,input.verge.x+(widthNoise-.5)*.054);
                float2 gravelUv = world*.72;
                half3 gravel = pow(SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,gravelUv).rgb,.76) * _GravelTint.rgb;
                half3 soil = SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,world*.27).rgb * _DirtTint.rgb;
                half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D(_AggregateNormal,sampler_AggregateNormal,gravelUv),.43);
                half3 normal = normalize(input.normalWS + half3(n.x,0,n.y)*(1-dirt*.67));

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = normal;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.vertexLighting = VertexLighting(input.positionWS,normal);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(gravel,soil,dirt) * (.88+widthNoise*.26);
                surface.metallic = 0;
                surface.smoothness = lerp(.20,.10,dirt);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(data,surface);
                return half4(MixFog(color.rgb,input.fog),saturate(edge*tarmacEdge));
            }
            ENDHLSL
        }
    }
}

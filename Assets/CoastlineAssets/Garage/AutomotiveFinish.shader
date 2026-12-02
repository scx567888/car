Shader "Coastline/Automotive Finish"
{
    Properties
    {
        _BaseColor ("Color", Color) = (.20,.04,.04,1)
        _BaseMap ("Base map", 2D) = "white" {}
        _PaintAtlas ("Recolorable baked paint atlas", Float) = 0
        _CustomPaint ("Custom paint selected", Float) = 0
        _Metallic ("Metallic", Range(0,1)) = .25
        _Smoothness ("Smoothness", Range(0,1)) = .72
        _Pearl ("Pearlescent interference", Range(0,1)) = 0
        _Coat ("Clear coat", Range(0,1)) = .9
        _Finish ("Finish type", Float) = 0
        _LampOutput ("Lamp brightness", Float) = 0
        _LampTint ("Optional emitter tint", Color) = (0, 0, 0, 0)
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #define _CLEARCOAT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic, _Smoothness, _Coat, _Pearl, _Finish, _LampOutput, _Cull, _PaintAtlas, _CustomPaint;
                half4 _LampTint;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half2 damage : TEXCOORD4;
                half fog : TEXCOORD5;
                half3 vertexLight : TEXCOORD6;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.local = input.positionOS.xyz;
                output.uv = TRANSFORM_TEX(input.uv,_BaseMap);
                // Unity supplies white when an imported mesh has no vertex-color stream.
                // The collision mesh writes its damage channels with zero alpha.
                output.damage = input.color.rg * (1-input.color.a);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.vertexLight = VertexLighting(output.world,output.normal);
                return output;
            }

            float Grain(float3 location)
            {
                float3 p = frac(location * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            half Grained(float3 local, float scale)
            {
                float3 p = local * scale;
                float spread = max(length(ddx(p)),length(ddy(p)));
                return lerp(Grain(floor(p)),.5,saturate(spread*.6));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normal);
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                half3 texel = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                half3 rgb = _BaseColor.rgb * texel;
                if (_PaintAtlas > .5 && _CustomPaint > .5)
                {
                    half paintMask = smoothstep(.008, .045, texel.r - max(texel.g, texel.b));
                    half shading = saturate(texel.r / .21);
                    rgb = lerp(texel, _BaseColor.rgb * shading, paintMask);
                }
                half fine = Grained(input.local,630);
                half broad = Grained(input.local,117);
                half3 emission = 0;
                half metal = _Metallic;
                half smoothness = _Smoothness;
                half coat = _Coat;

                if (_Finish < .5)
                {
                    half grit = .936 + fine * .145;
                    half grazing = pow(1-saturate(dot(n,view)),2);
                    rgb = rgb * grit + _Pearl * grazing * half3(.045,.065,.12);
                    smoothness = saturate(smoothness + (fine-.5)*.047);
                    half band = cos(input.local.y * 415 + sin(input.local.z*39 + input.local.x*53)*2.9)*.5+.5;
                    half abrasions = smoothstep(.21,.84,input.damage.x) * (.44 + pow(band,6)*.34 + broad*.22);
                    half bare = smoothstep(.50,.91,abrasions+broad*.12);
                    rgb = lerp(rgb,lerp(half3(.135,.131,.117),half3(.34,.35,.35),bare),abrasions);
                    smoothness = lerp(smoothness,.38,abrasions);
                    metal = lerp(metal,.48,bare);
                    coat *= 1-abrasions;
                    rgb *= 1-input.damage.y*.16;
                }
                else if (_Finish < 1.5)
                {
                    half machining = .88 + .23 * fine;
                    rgb *= machining;
                    smoothness *= .94 + broad*.10;
                }
                else if (_Finish < 2.5)
                {
                    rgb *= .82 + fine*.24+broad*.16;
                    smoothness *= .81+fine*.21;
                }
                else if (_Finish < 3.5)
                {
                    float2 cells=input.uv*float2(35,5);
                    half prism=pow(saturate((1-abs(frac(cells.x)-.5)*2)*(1-abs(frac(cells.y)-.5)*2)),.57);
                    half edging=1-.33*pow(1-saturate(dot(n,view)),2);
                    half3 emitter=lerp(rgb,_LampTint.rgb,_LampTint.a);
                    emission=emitter*(.36+.62*prism)*_LampOutput*(1-input.damage.y*.74);
                    rgb *= edging*(.72+prism*.31);
                }
                else
                {
                    half threads = sin(input.local.x*475+input.local.z*475)*sin(input.local.x*475-input.local.z*475);
                    rgb *= .84+threads*.12+fine*.11;
                    smoothness += threads*.047;
                }

                InputData light=(InputData)0;
                light.positionWS=input.world;
                light.normalWS=n;
                light.viewDirectionWS=view;
                light.shadowCoord=TransformWorldToShadowCoord(input.world);
                light.bakedGI=SampleSH(n);
                light.shadowMask=half4(1,1,1,1);
                light.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.positionCS);
                light.vertexLighting=input.vertexLight;
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=rgb;
                surface.metallic=metal;
                surface.smoothness=smoothness;
                surface.emission=emission;
                surface.occlusion=1;
                surface.alpha=1;
                surface.clearCoatMask=coat;
                surface.clearCoatSmoothness=.91;
                half4 result=UniversalFragmentPBR(light,surface);
                return half4(MixFog(result.rgb,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

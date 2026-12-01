Shader "Coastline/Orbital Planet"
{
    Properties { _LightDirection ("Direction to star", Vector) = (-0.62,0.68,0.37,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LightDirection;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 unitOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.11) * 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(Hash(i), Hash(i + float3(1,0,0)), Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)));
                float4 b = float4(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), Hash(i + float3(0,1,1)), Hash(i + 1));
                float4 c = lerp(a, b, f.z);
                return lerp(lerp(c.x,c.y,f.x), lerp(c.z,c.w,f.x), f.y);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.unitOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = normalize(i.unitOS);
                float3 n = normalize(i.normalWS);
                float3 light = normalize(_LightDirection.xyz);
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float detail = Noise(p * float3(10, 29, 10) + 8.0) * .62 + Noise(p * 51 + 2.0) * .38;
                float turbulence = Noise(p * float3(3, 7, 3) + 5.0);
                float latitude = p.y + (turbulence - .5) * .11 + (detail - .5) * .048;
                float belts = .57 + .25 * sin(latitude * 36.0 + turbulence * 2.0) +
                    .12 * sin(latitude * 93.0 + detail * 4.0);
                float3 color = lerp(float3(.055,.121,.225), float3(.39,.52,.59), saturate(belts + detail * .18));
                color = lerp(color, float3(.64,.51,.43), smoothstep(.63,.89,belts) * .41);
                float incidence = dot(n, light);
                float daylight = smoothstep(-.09,.14,incidence);
                float diffuse = pow(max(0.0,incidence), .67);
                float rim = pow(1.0 - saturate(dot(n,view)), 4.1);
                float3 surface = color * (.032 + diffuse * 1.20) +
                    rim * float3(.10,.36,.80) * (.045 + daylight * .57);
                return half4(surface,1);
            }
            ENDHLSL
        }
    }
}

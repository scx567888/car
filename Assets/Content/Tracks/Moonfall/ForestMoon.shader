Shader "Coastline/Forest Moon"
{
    Properties { _LightDirection ("Light direction", Vector)=(-.5,.65,.6,0) }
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
            struct A { float4 vertex:POSITION; float3 normal:NORMAL; };
            struct V { float4 screen:SV_POSITION; float3 normal:TEXCOORD0; float3 local:TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                o.screen=TransformObjectToHClip(v.vertex.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.local=v.vertex.xyz;
                return o;
            }
            float Hash(float3 p)
            {
                p=frac(p*.319+.17)*19.17;
                return frac((p.x+p.y)*p.z*(p.x+p.y+p.z));
            }
            float Noise(float3 p)
            {
                float3 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 a=float4(Hash(i),Hash(i+float3(1,0,0)),Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)));
                float4 b=float4(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),Hash(i+float3(0,1,1)),Hash(i+1));
                float4 c=lerp(a,b,f.z);
                return lerp(lerp(c.x,c.y,f.x),lerp(c.z,c.w,f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=normalize(i.local);
                float3 n=normalize(i.normal);
                float terrain=Noise(p*5.7+7.3)*.72+Noise(p*19+2.1)*.20+Noise(p*57)*.08;
                float basin=smoothstep(.31,.68,terrain);
                float day=.035+1.23*pow(saturate(dot(n,normalize(_LightDirection.xyz))),.59);
                float3 color=lerp(float3(.32,.37,.44),float3(.85,.89,.93),basin)*day;
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}

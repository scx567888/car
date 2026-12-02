Shader "Coastline/Cloud Volume"
{
    Properties
    {
        _Tint ("Cloud color", Color) = (.66,.73,.80,1)
        _Density ("Density", Range(.1,4)) = 1
        _Seed ("Variation", Float) = 1
        _OpacityLimit ("Maximum opacity", Range(.1,1)) = .94
        _RoadMist ("Road visibility", Range(0,1)) = 0
        _Flow ("Noise flow", Vector) = (.075,.014,.048,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+35" "RenderType"="Transparent" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Flow;
                float _Density, _Seed, _OpacityLimit, _RoadMist;
            CBUFFER_END

            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; };
            Varyings Vert(float4 vertex:POSITION)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(vertex.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Hash(float3 p)
            {
                p=frac(p*.31831+.17)*19.17;
                return frac((p.x+p.y)*p.z*(p.x+p.y+p.z));
            }

            float Noise(float3 p)
            {
                float3 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 a=float4(Hash(cell),Hash(cell+float3(1,0,0)),Hash(cell+float3(0,1,0)),Hash(cell+float3(1,1,0)));
                float4 b=float4(Hash(cell+float3(0,0,1)),Hash(cell+float3(1,0,1)),Hash(cell+float3(0,1,1)),Hash(cell+1));
                float4 v=lerp(a,b,f.z);
                return lerp(lerp(v.x,v.y,f.x),lerp(v.z,v.w,f.x),f.y);
            }

            float Field(float3 p, float3 flow)
            {
                float3 q=p*float3(6.3,4.1,6.3)+_Seed+flow;
                float core=Noise(q);
                float radius=1-length(p*2);
                float edge=saturate(radius*5)*smoothstep(0,.34,radius+(core-.5)*.44);
                float billows=core*.66+Noise(q*2.1+11)*.25+Noise(q*4.4-flow*.4)*.09;
                return edge*smoothstep(.31,.72,billows+edge*.11);
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 camera=GetCameraPositionWS();
                float3 direction=normalize(i.positionWS-camera);
                float3 origin=TransformWorldToObject(camera);
                float3 ray=TransformWorldToObjectDir(direction,false);
                float a=dot(ray,ray), b=dot(origin,ray);
                float discriminant=b*b-a*(dot(origin,origin)-.25);
                if(discriminant<=0) discard;
                float root=sqrt(discriminant);
                float nearT=max(0,(-b-root)/a);
                float farT=(-b+root)/a;
                float2 uv=i.positionCS.xy/_ScaledScreenParams.xy;
                float depth=SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool hasDepth=depth>.00001;
                #else
                    bool hasDepth=depth<.99999;
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                if(hasDepth)
                {
                    float3 surface=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                    farT=min(farT,dot(surface-camera,direction));
                }
                if(farT<=nearT) discard;

                const int steps=16;
                float march=(farT-nearT)/steps;
                float t=nearT+march*.5;
                float3 flow=_Time.y*_Flow.xyz;
                float4 sum=0;
                [loop] for(int k=0;k<steps;k++,t+=march)
                {
                    float3 p=origin+t*ray;
                    float d=Field(p,flow);
                    if(d<.005) continue;
                    // Thin the near part of a road crossing while keeping its outer billows visible.
                    float density=lerp(1,lerp(.18,1,smoothstep(20,132,t)),_RoadMist);
                    float alpha=1-exp(-d*march*_Density*density*.042);
                    float shadow=Field(p+float3(-.062,.12,.023),flow);
                    float glow=saturate(.54+(d-shadow)*1.6+p.y*.52);
                    float3 light=_Tint.rgb*lerp(float3(.32,.40,.56),float3(1.10,1.10,1.07),glow);
                    sum.rgb+=(1-sum.a)*alpha*light;
                    sum.a+=(1-sum.a)*alpha;
                    if(sum.a>=_OpacityLimit) break;
                }
                return sum*min(1,_OpacityLimit/max(sum.a,.0001));
            }
            ENDHLSL
        }
    }
}

Shader "Coastline/Cloud Volume"
{
    Properties
    {
        _Tint ("Cloud color", Color) = (.66,.73,.80,1)
        _Density ("Density", Range(.1,4)) = 1
        _Seed ("Variation", Float) = 1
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
                float _Density, _Seed;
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

            float Field(float3 p)
            {
                float edge=saturate((1-length(p*2))*3.2);
                float3 q=p*float3(6.3,4.1,6.3)+_Seed;
                float billows=Noise(q)*.63+Noise(q*2.1+11)*.25+Noise(q*4.4)*.12;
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

                const int steps=28;
                float march=(farT-nearT)/steps;
                float t=nearT+march*.5;
                float4 sum=0;
                [loop] for(int k=0;k<steps;k++,t+=march)
                {
                    float3 p=origin+t*ray;
                    float d=Field(p);
                    if(d<.005) continue;
                    float alpha=1-exp(-d*march*_Density*.085);
                    float shadow=Field(p+float3(-.085,.14,.03));
                    float glow=saturate(.54+(d-shadow)*1.6+p.y*.52);
                    float3 light=_Tint.rgb*lerp(float3(.32,.40,.56),float3(1.10,1.10,1.07),glow);
                    sum.rgb+=(1-sum.a)*alpha*light;
                    sum.a+=(1-sum.a)*alpha;
                    if(sum.a>.988) break;
                }
                return sum;
            }
            ENDHLSL
        }
    }
}

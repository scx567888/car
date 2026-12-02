Shader "Coastline/Alpine Lake"
{
    Properties
    {
        _Deep ("Deep water", Color) = (.065,.163,.206,1)
        _Shallow ("Shallow water", Color) = (.22,.36,.29,1)
        _Sky ("Sky reflection", Color) = (.48,.59,.66,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+4" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Sky;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 depth : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float depth : TEXCOORD1;
                float fog : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world=TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS=TransformWorldToHClip(output.world);
                output.depth=input.depth.x;
                output.fog=ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float2 Ripple(float2 position, float2 heading, float frequency, float speed, float amplitude)
            {
                float phase=dot(position,heading)*frequency+_Time.y*speed;
                // Attenuate waves whose projected wavelength is smaller than a pixel.
                return heading*cos(phase)*amplitude*(1-smoothstep(.9,3.1,fwidth(phase)));
            }

            half4 Frag(Varyings input):SV_Target
            {
                float2 p=input.world.xz;
                float wind=.64+.23*sin(dot(p,float2(.012,-.007))+_Time.y*.16)
                    +.13*cos(dot(p,float2(.005,.016))-_Time.y*.21);
                const float2 flowA=float2(.014,.017), flowB=float2(-.023,.009);
                float2 warped=p+float2(sin(dot(p,flowA)),cos(dot(p,flowB)))*20;
                float2 gradient=Ripple(warped,float2(.89,.46),.182,1.13,.024)*wind;
                gradient+=Ripple(warped,float2(-.32,.95),.221,.81,.028);
                gradient+=Ripple(p,float2(.66,-.75),.417,1.46,.022)*wind;
                gradient+=Ripple(p,float2(.19,.98),.701,1.91,.008);
                float3 n=normalize(float3(-gradient.x,1,-gradient.y));
                float3 view=GetWorldSpaceNormalizeViewDir(input.world);
                Light key=GetMainLight();
                float fresnel=.055+.62*pow(1-saturate(dot(n,view)),4.1);
                half3 absorption=lerp(_Shallow.rgb,_Deep.rgb,smoothstep(.35,23,input.depth));
                half3 sky=_Sky.rgb*(.91+.09*wind);
                half specular=pow(saturate(dot(n,SafeNormalize(view+key.direction))),88)*.16;
                half shore=(1-smoothstep(0,.9,input.depth))*(.09+.06*wind);
                half3 color=lerp(absorption,sky,fresnel)+key.color*specular+shore*half3(.26,.32,.33);
                return half4(MixFog(color,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}

Shader "Coastline/Water Shaft"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Cull Back
        ZWrite Off
        Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; float height : TEXCOORD2; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(normalOS);
                output.height = positionOS.y;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 toCamera = GetCameraPositionWS()-input.world;
                half density = pow(saturate(dot(normalize(toCamera), normalize(input.normal))),2);
                half fade = smoothstep(0,.46,input.height)*(1-smoothstep(.92,1,input.height))*
                    (1-smoothstep(48,108,length(toCamera)));
                half flutter = .58+.32*sin(_Time.y*.53+input.world.x*.04+input.world.z*.09);
                return half4(half3(.066,.22,.24)*density*fade*flutter,0);
            }
            ENDHLSL
        }
    }
}

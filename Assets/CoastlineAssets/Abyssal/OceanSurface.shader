Shader "Coastline/Ocean Surface Below"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AbyssalWater.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetCameraPositionWS() - input.world;
                float2 p = input.world.xz;
                float t = _Time.y;
                float front = sin(p.x*.71 + p.y*.32 + sin(p.y*.63-t*.7) + t*.71);
                float back = sin(p.y*.94 - p.x*.38 + sin(p.x*.59+t*.83) - t*.51);
                float ripple = pow(saturate(1-abs(front*.71+back*.62)),5);
                float waves = sin(p.x*.22 + p.y*.31 + t*.5)*cos(p.y*.43-p.x*.22-t*.23);
                float fresnel = smoothstep(.08,.67,abs(normalize(view).y));
                float brightness = (.28+ripple*.68)*(.68+waves*.29);
                half3 water = lerp(half3(.037,.28,.39),half3(.12,.56,.65),fresnel*.54+brightness*.46);
                water += half3(.20,.60,.49)*pow(ripple,3)*fresnel*.24;
                return half4(lerp(water,AbyssalHorizon(-normalize(view),t),smoothstep(61,126,length(view))),1);
            }
            ENDHLSL
        }
    }
}

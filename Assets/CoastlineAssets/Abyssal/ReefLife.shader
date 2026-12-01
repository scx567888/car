Shader "Coastline/Reef Life"
{
    Properties
    {
        _Swim ("Tail motion", Vector) = (0.12,4.5,3,0)
        _Water ("Water color", Color) = (.02,.15,.23,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Swim;
                half4 _Water;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half3 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float phase = dot(TransformObjectToWorld(float3(0,0,0)),float3(.19,.13,.28));
                float z = input.positionOS.z;
                float x = input.positionOS.x;
                input.positionOS.x += pow(saturate(-z-.05),2) * sin(_Time.y*_Swim.y + z*_Swim.z + phase)*_Swim.x;
                input.positionOS.y += pow(saturate(abs(x)),1.5) * sin(_Time.y*_Swim.y - abs(x)*2.8 + phase)*_Swim.w;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color.rgb;
                return output;
            }
            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(input.normal) * IS_FRONT_VFACE(facing,1,-1);
                float3 view = GetCameraPositionWS()-input.world;
                half light = saturate(dot(n,half3(-.38,.88,.28)))*.62 + .52;
                half edge = pow(1-saturate(abs(dot(n,normalize(view)))),3);
                half shimmer = sin(dot(input.world,float3(.46,.23,.58))+sin(input.world.x*.4+_Time.y*.72))*.5+.5;
                half3 color = input.color*light*(.82+shimmer*.20)+half3(.035,.17,.20)*edge;
                return half4(lerp(color,_Water.rgb,1-exp(-length(view)*.011)),1);
            }
            ENDHLSL
        }
    }
}

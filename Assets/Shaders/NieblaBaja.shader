// Bancos de niebla pegados al suelo. Toman el color de la niebla y la luz ambiente,
// así de noche quedan apagados y de día se aclaran
Shader "Faunita/Niebla baja"
{
    Properties
    {
        _MainTex ("Imagen", 2D) = "white" {}
        _Light ("Cuánto aclara", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Light;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                half3 light = unity_FogColor.rgb * 0.9 + SampleSH(float3(0, 1, 0)) * 0.5;
                color.rgb *= light * _Light;
                // al acercarse se disuelve, para no cortar la vista
                color.a *= saturate((distance(input.positionWS, _WorldSpaceCameraPos) - 3.0) / 14.0);
                return half4(MixFog(color.rgb, input.fog), color.a);
            }
            ENDHLSL
        }
    }
}

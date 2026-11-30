// Lo que flota en el bosque (luciérnagas y hojas): una imagen teñida por cada partícula,
// con niebla. Con _Additive suma luz; sin él se dibuja encima como una cosa sólida
Shader "Faunita/Mota del bosque"
{
    Properties
    {
        _MainTex ("Imagen", 2D) = "white" {}
        _Glow ("Brillo", Range(0, 8)) = 1
        [Toggle] _Additive ("Suma luz", Float) = 0
        [HideInInspector] _DstBlend ("Mezcla", Float) = 10
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha [_DstBlend]
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Glow;
                float _Additive;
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
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                color.rgb *= _Glow;

                // La luz se atenúa en la niebla sin llegar a perderse; lo sólido toma su color
                if (_Additive > 0.5)
                    color.a *= lerp(0.45, 1.0, ComputeFogIntensity(input.fog));
                else
                    color.rgb = MixFog(color.rgb, input.fog);

                return color;
            }
            ENDHLSL
        }
    }
}

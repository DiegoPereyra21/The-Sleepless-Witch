// Una imagen que se comporta como humo: remolinos hacia todos lados la deforman y la atraviesan,
// se forma y se disipa por manchas según _Reveal y se abre desde el centro según _Spread
Shader "Faunita/Humo de calavera"
{
    Properties
    {
        [PerRendererData] _MainTex ("Imagen", 2D) = "white" {}
        _Reveal ("Formada", Range(0, 1)) = 1
        _Spread ("Dispersa", Range(0, 1)) = 0
        _Smoke ("Cuánto se deshace en humo", Range(0, 1)) = 0.6
        _Margin ("Aire alrededor para dispersarse", Range(1, 3)) = 1.8
        _Warp ("Cuánto se deforma", Range(0, 0.2)) = 0.05
        _Speed ("Velocidad del humo", Range(0, 3)) = 0.6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Reveal;
                float _Spread;
                float _Margin;
                float _Smoke;
                float _Warp;
                float _Speed;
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
                half4 color : COLOR;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), t.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), t.x), t.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.57 + Noise(p * 2.03 + 17.1) * 0.29 + Noise(p * 4.11 + 9.7) * 0.14;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            // Muestra la imagen con el color pesado por su opacidad, para promediar sin halos
            half4 Take(float2 uv)
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                color.rgb *= color.a;
                return color;
            }

            // Ruido que viaja desde el centro hacia afuera. Cruza dos fases para no estirarse sin fin
            float Outward(float2 p, float2 away, float time, float travel)
            {
                float first = frac(time);
                float second = frac(time + 0.5);
                return lerp(Fbm(p - away * (first * travel)), Fbm(p - away * (second * travel) + 7.3),
                            abs(1.0 - 2.0 * first));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // El rectángulo es más grande que la imagen para que el humo tenga adónde abrirse
                float2 uv = (input.uv - 0.5) * _Margin + 0.5;
                float2 center = float2(0.5, 0.55);
                float2 fromCenter = uv - center;
                float2 away = fromCenter / max(length(fromCenter), 0.001);
                float time = _Time.y * _Speed;
                // Abajo siempre es humo; _Smoke decide cuánto lo es también la cara
                float lower = smoothstep(0.65, 0.2, uv.y);

                // Remolinos hacia todos lados: uno grande que dobla la forma y otro fino que la deshilacha
                float2 flow = float2(Outward(uv * 4.5, away, time, 1.6),
                                     Outward(uv * 4.5 + 5.2, away, time + 0.17, 1.6)) - 0.5;
                float2 curl = float2(Outward(uv * 11.0 + 11.0, away, time * 1.4, 2.6),
                                     Outward(uv * 11.0 + 3.0, away, time * 1.4 + 0.29, 2.6)) - 0.5;

                // Al dispersarse cada hebra sale a su propia distancia del centro
                float reach = Fbm(away * 3.0 + fromCenter * 5.0 + 2.7);
                float2 point_ = center + fromCenter / (1.0 + _Spread * (0.1 + 1.3 * reach));
                point_ += (flow + curl * 0.45 * _Smoke) * _Warp
                    * (lerp(0.08, 0.8, _Smoke) + lower + _Spread * 2.5);

                // Los bordes se difuminan, más donde es más humo
                float blur = _Smoke * (0.006 + 0.022 * lower) + _Spread * 0.025;
                half4 color = Take(point_) * 2.0
                    + Take(point_ + float2(blur, blur * 0.4)) + Take(point_ - float2(blur, blur * 0.4))
                    + Take(point_ + float2(-blur * 0.4, blur)) + Take(point_ - float2(-blur * 0.4, blur));
                color /= 6.0;
                color.rgb /= max(color.a, 0.001);

                // Vetas que la atraviesan y la dejan translúcida; lo claro de la cara aguanta más
                float veil = smoothstep(0.25, 0.75, Outward(uv * 6.0 + flow * 1.5, away, time * 1.2, 2.2));
                float light = dot(color.rgb, float3(0.3, 0.59, 0.11));
                color.a *= lerp(1.0, saturate(0.3 + 0.6 * veil + 0.5 * light), _Smoke);

                // Se forma y se disipa por manchas
                float patch_ = Fbm(uv * 6.0 + flow * 2.0 + 3.1);
                color.a *= smoothstep(patch_ - 0.25, patch_ + 0.25, _Reveal * 1.5 - 0.25);

                float drift = Outward(uv * 7.0 + 1.9, away, time * 1.5, 2.4);
                color.a *= lerp(1.0, saturate(0.35 + 1.3 * drift), lower);

                return color * input.color;
            }
            ENDHLSL
        }
    }
}

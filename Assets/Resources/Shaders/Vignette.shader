// Viñeta de pantalla completa. Cada estilo es una combinación de estos valores (ver VignetteStyle).
Shader "Hidden/ScreenVignette"
{
    Properties
    {
        _EdgeColor ("Color del borde", Color) = (0, 0, 0, 1)
        _MistColor ("Color de la bruma", Color) = (0, 0, 0, 1)
        _GlowColor ("Color de las motas", Color) = (1, 0.85, 0.5, 1)
        _Strength ("Intensidad", Range(0, 1.5)) = 1
        _Opacity ("Opacidad en las esquinas", Range(0, 1)) = 0.8
        _Inner ("Donde empieza", Range(0, 1.5)) = 0.55
        _Outer ("Donde termina", Range(0.5, 2)) = 1.4
        _Wobble ("Irregularidad del borde", Range(0, 1)) = 0
        _NoiseScale ("Tamaño de la bruma", Range(0.5, 12)) = 3
        _Drift ("Movimiento", Range(0, 1)) = 0
        _Flicker ("Parpadeo", Range(0, 0.2)) = 0
        _Sparkles ("Motas", Range(0, 2)) = 0
        _Leaves ("Hojas", Range(0, 1)) = 0
        _Halo ("Resplandor", Range(0, 0.3)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            // Color premultiplicado: oscurece el borde y a la vez deja sumar la luz de las motas
            Blend One OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _MistColor;
                float4 _GlowColor;
                float _Strength;
                float _Opacity;
                float _Inner;
                float _Outer;
                float _Wobble;
                float _NoiseScale;
                float _Drift;
                float _Flicker;
                float _Sparkles;
                float _Leaves;
                float _Halo;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                output.uv = GetFullScreenTriangleTexCoord(vertexID);
                return output;
            }

            float Random(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float bottom = lerp(Random(cell), Random(cell + float2(1, 0)), f.x);
                float top = lerp(Random(cell + float2(0, 1)), Random(cell + float2(1, 1)), f.x);
                return lerp(bottom, top, f.y);
            }

            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.57
                     + ValueNoise(p * 2.03 + 17.1) * 0.29
                     + ValueNoise(p * 4.01 + 43.7) * 0.14;
            }

            // Puntitos de luz que flotan y titilan, solo sobre la parte oscurecida
            float Motes(float2 p, float time)
            {
                float2 grid = p * 11.0;
                float2 cell = floor(grid);
                float seed = Random(cell);
                if (seed < 0.72) return 0.0;

                float2 center = float2(Random(cell + 3.1), Random(cell + 7.7)) * 0.5 + 0.25;
                center += 0.18 * float2(sin(time * 0.5 + seed * 40.0), cos(time * 0.37 + seed * 71.0));

                float distanceToCenter = length(frac(grid) - center);
                float glow = smoothstep(0.2, 0.0, distanceToCenter);
                float twinkle = saturate(sin(time * (0.8 + seed) + seed * 90.0) * 0.5 + 0.5);
                return glow * glow * twinkle * twinkle;
            }

            // Una capa de hojas en punta sembradas en grilla; crecen hacia los bordes de la pantalla
            float LeafLayer(float2 p, float2 aspect, float cells, float start, float time)
            {
                float2 grid = p * cells;
                float2 cell = floor(grid);
                float coverage = 0.0;
                float pixel = cells / _ScreenParams.y;

                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 id = cell + float2(x, y);
                        float seed = Random(id + cells);
                        float2 center = id + float2(Random(id + 1.7), Random(id + 9.2));

                        float2 screen = center / cells / aspect * 2.0;
                        float radius = length(screen) + (seed - 0.5) * 0.28;
                        float size = smoothstep(start, start + 0.3, radius);
                        if (size <= 0.3) continue;

                        float angle = seed * 6.2831 + sin(time * 0.8 + seed * 30.0) * 0.12;
                        float s, c;
                        sincos(angle, s, c);
                        float2 local = grid - center;
                        local = float2(c * local.x + s * local.y, c * local.y - s * local.x);

                        // Dos arcos que se cruzan en las puntas
                        float length01 = (0.75 + 0.35 * Random(id + 5.5)) * size;
                        float along = saturate(1.0 - (local.x * local.x) / (length01 * length01));
                        float halfWidth = length01 * 0.46 * along;
                        float leaf = smoothstep(-pixel, pixel * 1.5, halfWidth - abs(local.y));
                        leaf *= step(abs(local.x), length01);
                        // Nervadura central
                        leaf *= 1.0 - 0.3 * smoothstep(pixel * 2.0, 0.0, abs(local.y)) * step(abs(local.x), length01 * 0.7);

                        coverage = max(coverage, leaf);
                    }
                }

                return coverage;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv - 0.5;
                float2 aspect = float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float2 p = centered * aspect;
                float time = _Time.y;

                // 1 en el medio de cada lado, 1.41 en las esquinas, con la forma de la pantalla
                float radius = length(centered * 2.0);

                float2 flow = float2(time, -time * 0.6) * _Drift;
                float noise = Fbm(p * _NoiseScale + flow);
                radius += (noise - 0.5) * _Wobble;
                radius += (ValueNoise(float2(time * 3.0, 0.5)) - 0.5) * _Flicker;

                // Hasta 1 gradúa la opacidad; lo que pasa de 1 cierra el borde hacia el centro y lo oscurece más
                float amount = min(_Strength, 1.0);
                float extra = max(_Strength - 1.0, 0.0);

                float mask = smoothstep(_Inner - extra * 0.4, _Outer - extra * 0.4, radius);
                float alpha = mask * lerp(_Opacity, 1.0, saturate(extra * 2.0));

                float mist = saturate((Fbm(p * _NoiseScale * 1.7 - flow * 1.4) - 0.35) * 2.2);
                float3 color = lerp(_EdgeColor.rgb, _MistColor.rgb, mist * (1.0 - mask * 0.7));
                float3 premultiplied = color * alpha;

                premultiplied *= amount;
                alpha *= amount;

                if (_Leaves > 0.0)
                {
                    // Con poca intensidad las hojas se retiran hacia las esquinas en vez de volverse transparentes
                    // y pasado 1 avanzan un poco hacia el centro
                    float retreat = (1.0 - amount) * 0.3 - extra * 0.2;
                    float visibility = _Leaves * saturate(amount * 1.4);

                    // Atrás hojas más claras y chicas, adelante las grandes y oscuras
                    float back = LeafLayer(p, aspect, 18.0, 1.1 + retreat, time) * 0.8 * visibility;
                    premultiplied = premultiplied * (1.0 - back) + _MistColor.rgb * back;
                    alpha = alpha * (1.0 - back) + back;

                    float front = LeafLayer(p + 0.37, aspect, 12.0, 1.22 + retreat, time) * 0.94 * visibility;
                    premultiplied = premultiplied * (1.0 - front) + _EdgeColor.rgb * front;
                    alpha = alpha * (1.0 - front) + front;
                }

                // Luz que se suma en la franja donde empieza a oscurecer
                premultiplied += _GlowColor.rgb * mask * (1.0 - mask) * _Halo * amount;

                if (_Sparkles > 0.0)
                    premultiplied += _GlowColor.rgb * Motes(p, time) * smoothstep(0.15, 0.75, mask) * _Sparkles * amount;

                // Un grano mínimo para que el degradado no se vea en franjas
                alpha = saturate(alpha + (Random(input.positionCS.xy) - 0.5) / 255.0 * step(0.001, alpha));

                return float4(premultiplied, alpha);
            }
            ENDHLSL
        }
    }
}

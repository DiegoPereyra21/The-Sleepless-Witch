// Agua de las lagunas y charcos. La profundidad viene pintada en los vértices (rojo: 0 orilla,
// 1 hondo), así no necesita la textura de profundidad, que en web está apagada
Shader "Faunita/Agua de laguna"
{
    Properties
    {
        _Shallow ("Color en la orilla", Color) = (0.33, 0.66, 0.62, 1)
        _Deep ("Color en lo hondo", Color) = (0.07, 0.22, 0.33, 1)
        _Sky ("Reflejo del cielo", Color) = (0.45, 0.40, 0.62, 1)
        _Foam ("Espuma", Color) = (0.82, 0.93, 0.88, 1)
        _FoamAmount ("Cantidad de espuma", Range(0, 1)) = 0.7
        _Glow ("Brillo propio", Range(0, 1)) = 0.12
        _Waves ("Altura de las ondas", Range(0, 0.4)) = 0.07
        _Speed ("Velocidad", Range(0, 3)) = 0.8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _Sky;
                half4 _Foam;
                float _FoamAmount;
                float _Glow;
                float _Waves;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
                half4 color : COLOR;
            };

            // ruido suave para que los reflejos no queden en cuadrícula
            float Hash(float2 cell)
            {
                float3 q = frac(float3(cell.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _Speed;
                world.y += (sin(world.x * 0.42 + t * 1.3) + sin(world.z * 0.57 - t)) * 0.5 * _Waves * input.color.r;
                output.positionWS = world;
                output.positionCS = TransformWorldToHClip(world);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float t = _Time.y * _Speed;
                float depth = saturate(input.color.r);

                // ondas suaves cruzadas
                float2 slope;
                slope.x = cos(p.x * 0.9 + p.z * 0.35 + t * 1.6) * 0.06 + cos(p.x * 0.31 - p.z * 0.74 - t * 1.1) * 0.05;
                slope.y = cos(p.z * 1.05 - p.x * 0.28 + t * 1.2) * 0.06 + cos(p.z * 0.43 + p.x * 0.66 - t * 0.9) * 0.05;
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));

                Light sun = GetMainLight();
                half3 light = SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction));

                half3 base = lerp(_Shallow.rgb, _Deep.rgb, smoothstep(0.0, 0.85, depth));
                half3 color = base * (light + _Glow);

                float3 view = normalize(GetWorldSpaceViewDir(p));
                float fresnel = pow(1.0 - saturate(dot(normal, view)), 4.0);
                color = lerp(color, _Sky.rgb * (light * 0.6 + _Glow * 2.0), saturate(fresnel * 0.85));

                // reflejos que titilan
                float glint = Noise(p.xz * float2(0.55, 1.5) + float2(t * 0.5, -t * 0.35))
                    * Noise(p.xz * float2(0.8, 1.1) - float2(t * 0.4, t * 0.25) + 19.0);
                color += _Foam.rgb * smoothstep(0.55, 0.8, glint) * 0.3 * (light + _Glow);

                // borde de espuma y un anillo que se acerca a la orilla
                float wobble = sin(p.x * 1.1 + p.z * 0.8 + t * 1.7) * 0.025 + sin(p.z * 1.9 - p.x * 0.6 - t) * 0.018;
                float edge = 1.0 - smoothstep(0.035, 0.085, depth + wobble);
                float band = smoothstep(0.03, 0.0, abs(depth + wobble - 0.17 - sin(t * 0.8) * 0.035)) * 0.45;
                float foam = saturate(edge + band) * _FoamAmount;
                color = lerp(color, _Foam.rgb * (light + _Glow), foam);

                float alpha = saturate(lerp(0.55, 0.93, smoothstep(0.0, 0.7, depth)) + foam * 0.3 + fresnel * 0.3);
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}

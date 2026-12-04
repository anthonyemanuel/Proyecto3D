Shader "SneakyRecycling/AguaAcidaToxica"
{
    Properties
    {
        _DeepColor ("Color Profundo Ácido", Color) = (0.04, 0.22, 0.08, 1.0)
        _MidColor ("Color Ácido Vivo", Color) = (0.20, 0.88, 0.18, 1.0)
        _BrightColor ("Color Burbuja / Brillo Tóxico", Color) = (0.82, 1.00, 0.24, 1.0)
        _WaveSpeed ("Velocidad Ondas", Float) = 0.65
        _WaveHeight ("Altura Oleaje", Float) = 0.025
        _Opacity ("Opacidad", Range(0.5, 1.0)) = 0.94
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ToxicAcidSurfacePass"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _MidColor;
                float4 _BrightColor;
                float _WaveSpeed;
                float _WaveHeight;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Celular Voronoi suave para venas cáusticas químicas
            float CausticCells(float2 p, float t)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float minDist = 8.0;

                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float h = Hash21(n + g);
                        float2 o = 0.5 + 0.42 * sin(t * (0.9 + h * 0.7) + 6.2831 * float2(h, frac(h * 17.3)));
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        minDist = min(minDist, d);
                    }
                }
                return sqrt(minDist);
            }

            // Burbujas circulares animadas que crecen y revientan en la superficie ácida
            float AcidBubbles(float2 worldXZ, float t)
            {
                float2 p = worldXZ * 0.95;
                float2 id = floor(p);
                float2 gv = frac(p) - 0.5;

                float h = Hash21(id);
                float life = frac(t * (0.38 + h * 0.35) + h * 7.13);
                float2 centerOffset = (float2(frac(h * 13.7), frac(h * 29.3)) - 0.5) * 0.52;
                float dist = length(gv - centerOffset);

                float maxRadius = 0.08 + frac(h * 41.1) * 0.14;
                float radius = lerp(0.015, maxRadius, pow(life, 0.65));

                // Anillo brillante + leve brillo interior antes de reventar
                float ring = exp(-pow((dist - radius) / 0.022, 2.0));
                float core = smoothstep(radius, radius * 0.2, dist) * (1.0 - life) * 0.45;
                float fade = smoothstep(0.0, 0.12, life) * (1.0 - smoothstep(0.80, 1.0, life));

                return (ring * 1.15 + core) * fade;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 wp = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;

                // Oleaje químico suave en espacio mundo (sin costuras entre sectores)
                float wave = sin(wp.x * 1.15 + t * 2.1) * cos(wp.z * 1.05 - t * 1.7) * _WaveHeight;
                wave += sin((wp.x + wp.z) * 2.1 - t * 3.0) * (_WaveHeight * 0.45);
                wp.y += wave;

                output.worldPos = wp;
                output.positionCS = TransformWorldToHClip(wp);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 xz = input.worldPos.xz;

                // 1. Distorsión orgánica lenta para flujo viscoso
                float2 warp = float2(
                    Noise2D(xz * 0.35 + float2(t * 0.35, -t * 0.25)),
                    Noise2D(xz * 0.35 + float2(-t * 0.28, t * 0.32) + 11.4)
                ) - 0.5;

                // 2. Dos capas de cáusticas celulares cruzadas
                float c1 = CausticCells(xz * 0.58 + warp * 0.85 + float2(t * 0.18, t * 0.10), t * 1.3);
                float c2 = CausticCells(xz * 0.92 - warp * 0.65 + float2(-t * 0.14, t * 0.22), t * 1.7);

                float veins1 = smoothstep(0.42, 0.82, c1);
                float veins2 = smoothstep(0.48, 0.86, c2);
                float caustic = saturate(veins1 * 0.65 + veins2 * 0.55);

                // 3. Manchas tóxicas profundas que respiran bajo la superficie
                float swirl = Noise2D(xz * 0.24 + warp * 1.4 + float2(t * 0.12, -t * 0.08));
                float pulse = 0.88 + 0.12 * sin(t * 2.4 + swirl * 6.28);

                // 4. Burbujas en dos escalas distintas
                float b1 = AcidBubbles(xz, t * 1.25);
                float b2 = AcidBubbles(xz * 1.65 + float2(5.7, -3.1), t * 1.65);
                float bubbles = saturate(b1 + b2 * 0.75);

                // 5. Mezcla cromática ácida (verde profundo -> verde tóxico -> brillo lima-amarillo HDR)
                float3 col = lerp(_DeepColor.rgb, _MidColor.rgb, saturate(swirl * 0.55 + caustic * 0.65));
                col = lerp(col, _BrightColor.rgb * 1.35, saturate(pow(caustic, 2.2) * 0.75 + bubbles * 0.95));
                col *= pulse;

                // Ligero brillo de borde en zonas muy agitadas
                float foam = smoothstep(0.76, 0.95, caustic) * 0.35;
                col += _BrightColor.rgb * foam;

                // Integración con niebla de la escena
                float alpha = saturate(_Opacity + bubbles * 0.06);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}

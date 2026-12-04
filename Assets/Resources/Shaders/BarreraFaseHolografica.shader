Shader "SneakyRecycling/BarreraFaseHolografica"
{
    Properties
    {
        _BaseColor ("Color Principal", Color) = (0.18, 0.86, 0.96, 1.0)
        _AccentColor ("Color Acento / Núcleo", Color) = (0.95, 0.80, 0.42, 1.0)
        _LockedFlashColor ("Color Rechazo", Color) = (1.0, 0.36, 0.24, 1.0)
        _WallSize ("Tamaño Muro (Ancho, Alto, _, _)", Vector) = (6.4, 5.5, 0, 0)
        _HexScale ("Densidad Hexágonos (por metro)", Float) = 2.35
        _PlayerPos ("Posición Jugador", Vector) = (0, 0, 0, 0)
        _RevealRadius ("Radio Aparición (m)", Float) = 10.5
        _FullRevealRadius ("Radio Máxima Visibilidad (m)", Float) = 2.6
        _MaxOpacity ("Opacidad Máxima", Range(0.0, 1.0)) = 0.88
        _RippleOrigin ("Origen Onda Impacto", Vector) = (0, 0, 0, 0)
        _RippleTime ("Progreso Onda Impacto", Range(0.0, 1.5)) = 1.5
        _Dissolve ("Disolución Desbloqueo", Range(0.0, 1.0)) = 0.0
        _UnlockGlow ("Destello Desbloqueo", Range(0.0, 2.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HolographicBarrierPass"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _AccentColor;
                float4 _LockedFlashColor;
                float4 _WallSize;
                float _HexScale;
                float4 _PlayerPos;
                float _RevealRadius;
                float _FullRevealRadius;
                float _MaxOpacity;
                float4 _RippleOrigin;
                float _RippleTime;
                float _Dissolve;
                float _UnlockGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.worldPos);
                output.uv = input.uv;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Distancia hexagonal regular: devuelve xy = offset al centro de celda, z = distancia al borde (0 en centro, 0.5 en arista), w = hash de celda
            float4 HexCoords(float2 p)
            {
                float2 r = float2(1.0, 1.7320508);
                float2 h = r * 0.5;

                float2 a = p - r * floor(p / r) - h;
                float2 b = (p - h) - r * floor((p - h) / r) - h;

                float2 gv = (dot(a, a) < dot(b, b)) ? a : b;
                float2 id = p - gv;

                float2 absGv = abs(gv);
                float edgeDist = max(dot(absGv, normalize(r)), absGv.x);
                float cellHash = Hash21(floor(id * 2.0 + 0.5));
                return float4(gv.x, gv.y, edgeDist, cellHash);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y;
                float2 uv = input.uv;
                float2 metricPos = uv * _WallSize.xy;

                // 1. Malla hexagonal perfecta en espacio métrico (nunca se estira)
                float4 hex = HexCoords(metricPos * _HexScale);
                float edgeDist = hex.z;      // 0 en centro -> 0.5 en borde
                float cellRand = hex.w;      // fase pseudoaleatoria por hexágono [0..1]

                // Borde nítido + relleno suave + micro-hex interior
                float hexBorder = smoothstep(0.415, 0.485, edgeDist);
                float hexInnerLine = smoothstep(0.32, 0.345, edgeDist) * (1.0 - smoothstep(0.345, 0.37, edgeDist));
                float hexFill = 1.0 - smoothstep(0.44, 0.495, edgeDist);

                // 2. Proximidad 3D estilo Slime Rancher:
                // Invisible de lejos -> emerge en onda celular orgánica al acercarse el jugador
                float distPlayer = length(input.worldPos - _PlayerPos.xyz);
                float proxRaw = 1.0 - smoothstep(_FullRevealRadius, _RevealRadius, distPlayer);
                float proxSmooth = proxRaw * proxRaw * (3.0 - 2.0 * proxRaw);

                // Aparición escalonada hexágono por hexágono según su fase (transición Slime Rancher)
                float stagger = cellRand * 0.46;
                float cellAppear = smoothstep(stagger, stagger + 0.32, proxSmooth * 1.38);

                // Borde frontal brillante justo en los hexágonos que están apareciendo ahora mismo
                float appearEdgeGlow = smoothstep(0.02, 0.45, cellAppear) * (1.0 - smoothstep(0.55, 0.98, cellAppear));

                // Durante el desbloqueo forzamos visibilidad para que la disolución se luzca incluso de lejos
                float dissolveActive = saturate(_Dissolve * 4.0 + _UnlockGlow);
                float visibility = max(cellAppear, dissolveActive);

                // Descarte temprano si estamos lejos y la barrera está inactiva
                if (visibility <= 0.002)
                {
                    discard;
                }

                // 3. Animaciones internas del campo de energía
                float cellPulse = 0.5 + 0.5 * sin(time * (1.8 + cellRand * 2.4) + cellRand * 12.566);
                float sweepY = sin(metricPos.y * 2.6 - time * 2.4) * 0.5 + 0.5;
                float scanline = 0.5 + 0.5 * sin(metricPos.y * 26.0 - time * 7.5);
                float energyWave = pow(sweepY, 3.0) * 0.55 + scanline * 0.12;

                // Marco perimetral elegante (borde inferior, superior y laterales con caída suave)
                float distEdgeX = min(uv.x, 1.0 - uv.x) * _WallSize.x;
                float distEdgeY = min(uv.y, 1.0 - uv.y) * _WallSize.y;
                float frameGlow = (1.0 - smoothstep(0.0, 0.28, distEdgeX)) + (1.0 - smoothstep(0.0, 0.24, distEdgeY));
                frameGlow = saturate(frameGlow);

                // Desvanecimiento suave en el extremo superior para integrarse con la arquitectura del museo
                float topSoftFade = 1.0 - smoothstep(0.84, 1.0, uv.y);

                // 4. Núcleo reactivo frente al jugador (brilla más justo delante de donde te acercas)
                float hotspot = exp(-distPlayer * distPlayer * 0.14) * proxSmooth;

                // 5. Onda expansiva de rechazo al intentar atravesar la barrera sellada
                float rippleMask = 0.0;
                if (_RippleTime < 1.25)
                {
                    float distRipple = length(input.worldPos - _RippleOrigin.xyz);
                    float ringRadius = _RippleTime * 5.8;
                    float ring = exp(-pow((distRipple - ringRadius) / 0.42, 2.0));
                    float ringFade = saturate(1.0 - _RippleTime / 1.25);
                    rippleMask = ring * ringFade;
                }

                // 6. Disolución radial por hexágonos al desbloquear la fase
                float dissolveKeep = 1.0;
                float dissolveBurn = 0.0;
                if (_Dissolve > 0.001)
                {
                    float radialCenter = length((uv - float2(0.5, 0.42)) * float2(1.15, 1.0));
                    float hexOrder = saturate(radialCenter * 0.55 + cellRand * 0.45);
                    float cutoff = _Dissolve * 1.32;
                    dissolveKeep = smoothstep(cutoff - 0.14, cutoff + 0.02, hexOrder);
                    dissolveBurn = smoothstep(cutoff - 0.24, cutoff - 0.06, hexOrder) * (1.0 - dissolveKeep);
                }

                // 7. Composición de color HDR y transparencia
                float3 mainCol = _BaseColor.rgb;
                float3 accentCol = _AccentColor.rgb;
                float3 col = lerp(mainCol * 0.65, mainCol * 1.35, hexBorder);
                col += accentCol * (hexInnerLine * 0.55 + frameGlow * 0.60 + appearEdgeGlow * 1.15);
                col += mainCol * (hexFill * cellPulse * 0.28 + energyWave * 0.45);
                col += lerp(mainCol, accentCol, 0.55) * (hotspot * 0.95);
                col = lerp(col, _LockedFlashColor.rgb * 1.75, saturate(rippleMask * 0.92));
                col += lerp(accentCol, float3(1.0, 1.0, 1.0), 0.55) * (dissolveBurn * 2.4 + _UnlockGlow * 0.85);

                // Alpha equilibrado: translúcido elegante en el relleno, nítido y luminoso en aristas y marco
                float baseAlpha = hexFill * (0.14 + cellPulse * 0.12 + energyWave * 0.14)
                                + hexBorder * (0.58 + cellPulse * 0.24)
                                + hexInnerLine * 0.24
                                + frameGlow * 0.52
                                + appearEdgeGlow * 0.45
                                + hotspot * 0.28
                                + rippleMask * 0.62
                                + dissolveBurn * 0.85;

                float finalAlpha = saturate(baseAlpha) * visibility * dissolveKeep * topSoftFade * _MaxOpacity;
                finalAlpha = saturate(finalAlpha + dissolveBurn * 0.85 * topSoftFade);

                if (finalAlpha <= 0.003)
                {
                    discard;
                }

                return half4(col, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}

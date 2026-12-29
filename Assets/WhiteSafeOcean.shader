Shader "Custom/URP_WhiteSafeOcean"
{
    Properties
    {
        _FPS ("Кадров в секунду (FPS анимации)", Float) = 5.0
        _WaveScale ("Масштаб волн", Float) = 0.012
        _WaveHeight ("Высота волн", Float) = 100.0
        _WaveSpeed ("Скорость волн", Float) = 5.0
        _GridScale ("Масштаб ряби/бликов", Float) = 0.06
        _LineThreshold ("Порог черных линий (больше = белее)", Range(0.5, 0.99)) = 0.83
        _FadeStart ("Начало растворения вдали (метры)", Float) = 4000.0
        _FadeEnd ("Полная белизна на горизонте (метры)", Float) = 5000.0
    }
    SubShader
    {
        Tags 
        { 
            "RenderType" = "Opaque" 
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline" 
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings 
            { 
                float4 positionCS : SV_POSITION; 
                float3 worldPos : TEXCOORD0;
                float waveFactor : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float _FPS;
                float _WaveScale;
                float _WaveHeight;
                float _WaveSpeed;
                float _GridScale;
                float _LineThreshold;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float GetSteppedTime()
            {
                return floor(_Time.y * _FPS) / max(1.0, _FPS);
            }

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                float t = GetSteppedTime() * _WaveSpeed;

                float w1 = noise2D(worldPos.xz * _WaveScale + float2(t, t * 0.7));
                float w2 = noise2D(worldPos.xz * (_WaveScale * 1.8) - float2(t * 0.5, t));
                float wave = (w1 + w2) * 0.5;

                float dist = distance(worldPos.xz, _WorldSpaceCameraPos.xz);
                float edgeMask = 1.0 - smoothstep(_FadeStart, _FadeEnd, dist);

                worldPos.y += (wave - 0.5) * _WaveHeight * edgeMask;

                OUT.worldPos = worldPos;
                OUT.waveFactor = wave;
                OUT.positionCS = TransformWorldToHClip(worldPos);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float t = GetSteppedTime() * _WaveSpeed;

                float ripple = noise2D(IN.worldPos.xz * _GridScale + float2(t * 1.5, -t));
                float pattern = IN.waveFactor * 0.6 + ripple * 0.5;

                float dist = distance(IN.worldPos.xz, _WorldSpaceCameraPos.xz);
                float distanceFade = 1.0 - smoothstep(_FadeStart, _FadeEnd, dist);

                float lines = step(_LineThreshold, pattern * distanceFade);
                
                // Инвертируем: белый океан (1) с черными гребнями (0)
                float finalColor = 1.0 - lines;

                return half4(finalColor, finalColor, finalColor, 1.0);
            }
            ENDHLSL
        }
    }
}


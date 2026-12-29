Shader "Custom/URP_NightmareNoiseSky"
{
    Properties
    {
        _FPS ("Кадров в секунду (FPS анимации)", Float) = 5.0
        _NoiseScale ("Размер частиц (меньше = крупнее)", Float) = 90.0
        _Density ("Плотность наверху", Range(0.001, 0.2)) = 0.025
        _BottomEdge ("Нижняя граница (ниже 0 = ниже горизонта)", Range(-1.0, 0.5)) = -0.05
        _TopEdge ("Высота полной плотности", Range(0.0, 1.0)) = 0.75
        _FadeCurve ("Плавность перехода", Range(0.5, 5.0)) = 2.8
    }
    SubShader
    {
        Tags 
        { 
            "Queue" = "Background" 
            "RenderType" = "Background" 
            "PreviewType" = "Skybox" 
            "RenderPipeline" = "UniversalPipeline" 
        }
        Cull Off 
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes 
            { 
                float4 positionOS : POSITION; 
            };

            struct Varyings 
            { 
                float4 positionCS : SV_POSITION; 
                float3 dir : TEXCOORD0; 
            };

            CBUFFER_START(UnityPerMaterial)
                float _FPS;
                float _NoiseScale;
                float _Density;
                float _BottomEdge;
                float _TopEdge;
                float _FadeCurve;
            CBUFFER_END

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                
                // Разбиваем небо на крупные ячейки
                float3 grid = floor(d * _NoiseScale);
                
                // Точно такой же дискретный таймер, как в шейдере океана
                float timeStep = floor(_Time.y * max(1.0, _FPS));
                float grain = hash(grid + timeStep * 0.13);
                
                // Градиент затухания к горизонту
                float heightMask = saturate((d.y - _BottomEdge) / max(0.001, _TopEdge - _BottomEdge));
                heightMask = pow(heightMask, _FadeCurve);
                
                float localDensity = _Density * heightMask;
                float finalColor = step(1.0 - localDensity, grain);
                
                return half4(finalColor, finalColor, finalColor, 1.0);
            }
            ENDHLSL
        }
    }
}


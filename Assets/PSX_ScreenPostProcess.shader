Shader "Custom/PSX_ScreenPostProcess"
{
    Properties
    {
        _Resolution ("Ретро разрешение сетки (X, Y)", Vector) = (320, 240, 0, 0)
        _ColorSteps ("Глубина цвета (меньше = грубее, PS1 = 32)", Float) = 16.0
        _DitherSpread ("Сила дизеринга (шахматной сетки)", Range(0.0, 2.0)) = 0.65
        _ScanlineIntensity ("Полосы ЭЛТ-монитора (Scanlines)", Range(0.0, 0.5)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off

        Pass
        {
            Name "PSXPostProcess"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Resolution;
            float _ColorSteps;
            float _DitherSpread;
            float _ScanlineIntensity;

            float GetBayer4x4(int2 pos)
            {
                const float bayer[16] = {
                     0.0/16.0,  8.0/16.0,  2.0/16.0, 10.0/16.0,
                    12.0/16.0,  4.0/16.0, 14.0/16.0,  6.0/16.0,
                     3.0/16.0, 11.0/16.0,  1.0/16.0,  9.0/16.0,
                    15.0/16.0,  7.0/16.0, 13.0/16.0,  5.0/16.0
                };
                int x = abs(pos.x) % 4;
                int y = abs(pos.y) % 4;
                return bayer[y * 4 + x] - 0.5;
            }

            half4 frag (Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                
                // Жесткая пикселизация UV под заданное ретро-разрешение
                float2 retroUV = floor(uv * _Resolution.xy) / _Resolution.xy;
                half4 col = SAMPLE_TEXTURE2D(_BlitTexture, sampler_PointClamp, retroUV);

                // Координаты крупного ретро-пикселя для шахматной сетки
                int2 pixelPos = int2(uv * _Resolution.xy);

                // Дизеринг Байера + урезание глубины цвета
                float dither = GetBayer4x4(pixelPos) * (_DitherSpread / max(1.0, _ColorSteps));
                col.rgb = floor((col.rgb + dither) * _ColorSteps + 0.5) / _ColorSteps;

                // Полосы старого телевизора привязаны к ретро-строкам
                float scanline = sin(uv.y * _Resolution.y * 3.14159) * _ScanlineIntensity;
                col.rgb -= scanline;

                return saturate(col);
            }
            ENDHLSL
        }
    }
}


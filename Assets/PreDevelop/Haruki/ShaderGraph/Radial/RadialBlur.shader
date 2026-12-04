Shader "PostProcess/RadialBlurAdvanced"
{
    Properties
    {
        [Header(Blur Settings)]
        _BlurCenter ("Blur Center", Vector) = (0.5, 0.5, 0, 0)
        _BlurStrength ("Total Strength", Range(0, 1.0)) = 0.15
        _SampleCount ("Sample Count", Range(4, 64)) = 16
        
        [Header(Mask Settings)]
        _MaskRadius ("Mask Radius (Clear Area)", Range(0, 1.0)) = 0.2
        _MaskContrast ("Mask Contrast", Range(0.1, 10.0)) = 2.5
        
        [Header(Dither Settings)]
        _DitherStrength ("Dither Strength", Range(0, 1.0)) = 1.0
    }
    SubShader
    {
        Tags 
        { 
            "RenderType" = "Opaque" 
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100
        ZWrite Off 
        Cull Off 
        ZTest Always

        Pass
        {
            Name "RadialBlurAdvancedPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // --- 定数定義 ---
            #define RANDOM_SEED_VECTOR float2(12.9898, 78.233)
            #define RANDOM_MULTIPLIER 43758.5453
            #define DITHER_CENTER_OFFSET 0.5
            #define MIN_SAMPLE_COUNT 1
            #define MAX_BLUR_PULL_DISTANCE 0.55
            #define DIR_EPSILON 0.0001

            // --- マテリアルプロパティ ---
            CBUFFER_START(UnityPerMaterial)
                float2 _BlurCenter;
                float _BlurStrength;
                int _SampleCount;
                float _MaskRadius;
                float _MaskContrast;
                float _DitherStrength;
            CBUFFER_END

            /// <summary>
            /// ディザリング用のピクセルごとの疑似乱数を生成します。
            /// </summary>
            float GenerateRandom(float2 screenPos)
            {
                return frac(sin(dot(screenPos, RANDOM_SEED_VECTOR)) * RANDOM_MULTIPLIER);
            }

            /// <summary>
            /// アスペクト比を補正した中心からの距離マスクを計算します。
            /// </summary>
            float CalculateRadialMask(float2 direction)
            {
                // 画面のアスペクト比を補正してマスク形状を真円に保つ
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 aspectCorrectedDir = direction * float2(aspect, 1.0);
                float distanceFromCenter = length(aspectCorrectedDir);

                // _MaskRadius以下は0（ブラーなし）、それ以上は_MaskContrastに応じてグラデーションさせる
                return saturate((distanceFromCenter - _MaskRadius) * _MaskContrast);
            }

            /// <summary>
            /// 起点が画面端に寄った際にブラーが過剰に伸びすぎないよう制限した引っ張りベクトルを計算します。
            /// </summary>
            float2 CalculateClampedPullVector(float2 dirToCenter)
            {
                float rawDistance = length(dirToCenter);
                if (rawDistance <= DIR_EPSILON)
                {
                    return float2(0.0, 0.0);
                }

                float2 normalizedDir = dirToCenter / rawDistance;
                // 画面中央基準の最大距離を超えないようにクランプし、画面端で強度が暴走するのを防ぐ
                float clampedDistance = min(rawDistance, MAX_BLUR_PULL_DISTANCE);
                return normalizedDir * clampedDistance;
            }

            /// <summary>
            /// フラグメントシェーダーのメイン処理。
            /// </summary>
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                
                float2 uv = input.texcoord;
                float2 dirToCenter = uv - _BlurCenter;

                // 1. 画面端マスクと最終的なブラー強度の計算
                float radialMask = CalculateRadialMask(dirToCenter);
                float finalBlurStrength = _BlurStrength * radialMask;

                // 2. 端で強度が強くなりすぎないように距離を制限したサンプリング方向ベクトルを計算
                float2 pullVector = CalculateClampedPullVector(dirToCenter);

                // 3. ディザリング（サンプリング位置のジッター）の計算
                float randomValue = GenerateRandom(input.positionCS.xy);
                float ditherOffset = (randomValue - DITHER_CENTER_OFFSET) * _DitherStrength;

                // 4. 指定サンプル数での放射状サンプリング処理
                half4 accumulatedColor = half4(0, 0, 0, 0);
                int validSampleCount = max(MIN_SAMPLE_COUNT, _SampleCount);
                float invSampleCount = 1.0 / (float)validSampleCount;

                for (int i = 0; i < validSampleCount; i++)
                {
                    // ディザオフセットを加えてサンプリングの偏りを散らす
                    float sampleRatio = ((float)i + ditherOffset) * invSampleCount;
                    
                    // 発生源（中心）へ向かってUVを引っ張る
                    float2 sampleUV = uv - pullVector * (finalBlurStrength * sampleRatio);
                    
                    accumulatedColor += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUV);
                }

                // サンプル数で割って平均色を出力
                return accumulatedColor * invSampleCount;
            }
            ENDHLSL
        }
    }
}
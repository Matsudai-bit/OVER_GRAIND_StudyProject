Shader "Custom/URP/GroundFogVolume"
{
    Properties
    {
        [Header(Colors)]
        _BottomColor ("Bottom Color (Dense)", Color) = (0.72, 0.78, 0.84, 1.0)
        _TopColor ("Top Color (Light)", Color) = (0.92, 0.95, 0.98, 1.0)
        _ScatterColor ("Light Scatter Tint", Color) = (1.0, 0.97, 0.9, 1.0)
        _ScatterStrength ("Light Scatter Strength", Range(0.0, 1.5)) = 0.28

        [Header(Density and Shape)]
        _DensityMultiplier ("Density Multiplier", Range(0.05, 5.0)) = 0.85
        _HeightFalloff ("Height Falloff", Range(0.2, 5.0)) = 1.65
        _DepthSoftness ("Depth Edge Softness", Range(0.05, 3.0)) = 0.45
        _AreaEdgeFade ("Area Outer Edge Fade (m)", Range(0.1, 40.0)) = 12.0

        [Header(Dynamic Flow Response)]
        _PileUpHeightBoost ("Pile-Up Height Boost", Range(0.0, 1.5)) = 0.55
        _FlowHeightBoost ("Flow Speed Height Boost", Range(0.0, 0.25)) = 0.06
        _FlowNoiseWarp ("Flow Noise Warp", Range(0.0, 0.6)) = 0.18

        [Header(Procedural Noise)]
        _NoiseScale ("Noise Scale", Range(0.02, 1.5)) = 0.18
        _NoiseStrength ("Noise Contrast", Range(0.0, 1.0)) = 0.55
        _TopNoiseDistortion ("Top Surface Undulation", Range(0.0, 1.0)) = 0.38
        _NoiseScrollSpeed ("Noise Scroll Speed (XYZ)", Vector) = (0.2, 0.04, 0.1, 0.0)

        [Header(Raymarching Quality)]
        _StepCount ("Raymarch Steps", Range(6, 32)) = 14
        _MaxMarchDistance ("Max Detailed Distance (m)", Range(5.0, 80.0)) = 28.0
        _FarDensityFactor ("Far Tail Density Factor", Range(0.0, 1.0)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GroundFogRaymarch"
            Tags { "LightMode" = "UniversalForward" }

            // カメラが霧ボックス内部に入っても描画されるように裏面を描画
            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            // マテリアルプロパティ（SRP Batcher 互換）
            CBUFFER_START(UnityPerMaterial)
                half4 _BottomColor;
                half4 _TopColor;
                half4 _ScatterColor;
                float _ScatterStrength;
                float _DensityMultiplier;
                float _HeightFalloff;
                float _DepthSoftness;
                float _AreaEdgeFade;
                float _PileUpHeightBoost;
                float _FlowHeightBoost;
                float _FlowNoiseWarp;
                float _NoiseScale;
                float _NoiseStrength;
                float _TopNoiseDistortion;
                float4 _NoiseScrollSpeed;
                float _StepCount;
                float _MaxMarchDistance;
                float _FarDensityFactor;
            CBUFFER_END

            // コントローラーから MaterialPropertyBlock 経由で渡される流体シミュレーション結果
            TEXTURE2D(_FogDensityTex);
            SAMPLER(sampler_FogDensityTex);
            TEXTURE2D(_FogVelocityTex);
            SAMPLER(sampler_FogVelocityTex);
            TEXTURE2D(_FogObstacleTex);
            SAMPLER(sampler_FogObstacleTex);

            float4 _SimOrigin;
            float _SimSize;
            float _SimTime;
            float4 _AmbientWind;
            float _AmbientDensityScale;
            float _AmbientDensityContrast;
            float4 _FogBoundsMin;
            float4 _FogBoundsMax;

            // =========================================================================
            // 軽量プロシージャル関数群
            // =========================================================================

            float InterleavedGradientNoise(float2 pixelPos)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixelPos, magic.xy)));
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Compute Shader と同じ空間濃淡計算（遠景200mまでシームレスに繋ぐ）
            float SampleAmbientTargetDensity(float2 worldXZ)
            {
                float2 drift = _AmbientWind.xy * (_SimTime * 0.25);
                float2 p = (worldXZ - drift) * _AmbientDensityScale;

                float n1 = ValueNoise2D(p);
                float n2 = ValueNoise2D(p * 2.17 + float2(13.4, -7.8) + _SimTime * 0.03);
                float fbm = n1 * 0.68 + n2 * 0.32;

                float minD = max(0.15, 1.0 - _AmbientDensityContrast);
                float maxD = 1.0 + _AmbientDensityContrast;
                return lerp(minD, maxD, fbm);
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0.0, 0.0, 0.0));
                float n100 = Hash31(i + float3(1.0, 0.0, 0.0));
                float n010 = Hash31(i + float3(0.0, 1.0, 0.0));
                float n110 = Hash31(i + float3(1.0, 1.0, 0.0));
                float n001 = Hash31(i + float3(0.0, 0.0, 1.0));
                float n101 = Hash31(i + float3(1.0, 0.0, 1.0));
                float n011 = Hash31(i + float3(0.0, 1.0, 1.0));
                float n111 = Hash31(i + float3(1.0, 1.0, 1.0));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            // 流体速度でワープさせた 2オクターブ軽量 3D FBM ノイズ
            float SampleFogNoise(float3 worldPos, float2 simVelocity, float flowSpeed)
            {
                float3 warpedPos = worldPos;
                warpedPos.xz -= simVelocity * _FlowNoiseWarp;
                warpedPos.y -= min(flowSpeed, 8.0) * _FlowNoiseWarp * 0.2;

                float3 p = warpedPos * _NoiseScale - _NoiseScrollSpeed.xyz * _Time.y;
                float n1 = ValueNoise3D(p);
                float n2 = ValueNoise3D(p * 2.13 + float3(7.1, 3.7, 11.3));
                return n1 * 0.67 + n2 * 0.33;
            }

            // オブジェクト空間単位ボックス（-0.5 〜 +0.5）との Ray-Box 交差判定
            bool IntersectUnitBox(float3 rayOriginOS, float3 rayDirOS, out float tNear, out float tFar)
            {
                float3 safeDir = abs(rayDirOS) < 1e-6 ? (rayDirOS >= 0.0 ? 1e-6 : -1e-6) : rayDirOS;
                float3 invDir = 1.0 / safeDir;

                float3 t0 = (-0.5 - rayOriginOS) * invDir;
                float3 t1 = ( 0.5 - rayOriginOS) * invDir;

                float3 tMin = min(t0, t1);
                float3 tMax = max(t0, t1);

                tNear = max(max(tMin.x, tMin.y), tMin.z);
                tFar = min(min(tMax.x, tMax.y), tMax.z);

                return tFar > max(tNear, 0.0);
            }

            // ワールド座標での流体密度と流体速度を取得（範囲外は空間濃淡と環境風へ滑らかに接続）
            void SampleSimulationState(float2 worldXZ, out float outDensity, out float2 outVelocity)
            {
                float ambientDensity = SampleAmbientTargetDensity(worldXZ);

                if (_SimSize <= 0.001)
                {
                    outDensity = ambientDensity;
                    outVelocity = _AmbientWind.xy;
                    return;
                }

                float2 simUV = (worldXZ - _SimOrigin.xy) / _SimSize;
                if (simUV.x <= 0.0 || simUV.x >= 1.0 || simUV.y <= 0.0 || simUV.y >= 1.0)
                {
                    outDensity = ambientDensity;
                    outVelocity = _AmbientWind.xy;
                    return;
                }

                float simDensity = SAMPLE_TEXTURE2D_LOD(_FogDensityTex, sampler_FogDensityTex, simUV, 0).r;
                float2 simVelocity = SAMPLE_TEXTURE2D_LOD(_FogVelocityTex, sampler_FogVelocityTex, simUV, 0).rg;

                // 追従グリッド端で遠景ベース霧と滑らかにブレンドして境界を完全に消す
                float2 edgeDist = min(simUV, 1.0 - simUV);
                float edgeMask = smoothstep(0.0, 0.14, min(edgeDist.x, edgeDist.y));

                outDensity = lerp(ambientDensity, simDensity, edgeMask);
                outVelocity = lerp(_AmbientWind.xy, simVelocity, edgeMask);
            }

            // 霧エリア全体（最大200m等）の外縁フェードを算出
            float SampleAreaEdgeFade(float2 worldXZ)
            {
                float distMinX = worldXZ.x - _FogBoundsMin.x;
                float distMaxX = _FogBoundsMax.x - worldXZ.x;
                float distMinZ = worldXZ.y - _FogBoundsMin.z;
                float distMaxZ = _FogBoundsMax.z - worldXZ.y;

                float minEdgeDist = min(min(distMinX, distMaxX), min(distMinZ, distMaxZ));
                return saturate(minEdgeDist / max(_AreaEdgeFade, 0.001));
            }

            // 任意ワールド点での霧密度・高さ比率・流れの強さを算出
            float EvaluateFogDensity(float3 worldPos, out float heightRatio, out float flowHighlight)
            {
                float fogHeight = max(_FogBoundsMax.y - _FogBoundsMin.y, 0.01);
                heightRatio = saturate((worldPos.y - _FogBoundsMin.y) / fogHeight);
                flowHighlight = 0.0;

                // 1. 流体シミュレーションの密度と速度
                float simDensity;
                float2 simVelocity;
                SampleSimulationState(worldPos.xz, simDensity, simVelocity);
                if (simDensity <= 0.001)
                {
                    return 0.0;
                }

                // 2. 霧エリア外縁の水平フェード
                float areaFade = SampleAreaEdgeFade(worldPos.xz);
                if (areaFade <= 0.001)
                {
                    return 0.0;
                }

                // 3. 押し寄せ（密度超過）と流れ速度に応じた「霧の巻き上がり（高さ上昇）」
                float flowSpeed = length(simVelocity);
                float pileUp = max(simDensity - 1.0, 0.0);
                float heightBoost = saturate(pileUp * _PileUpHeightBoost + flowSpeed * _FlowHeightBoost);
                flowHighlight = saturate(flowSpeed * 0.08 + pileUp * 0.35);

                // 4. 流れに引きずられる 3D ノイズで立体感と上面のうねりを生成
                float noise = SampleFogNoise(worldPos, simVelocity, flowSpeed);
                float effectiveHeight = heightRatio / (1.0 + heightBoost);
                float dynamicUndulation = _TopNoiseDistortion * (1.0 + flowHighlight * 0.5);
                float distortedHeight = saturate(effectiveHeight + (noise - 0.5) * dynamicUndulation);
                float heightProfile = pow(1.0 - distortedHeight, _HeightFalloff);

                // ボックス上面付近で綺麗にフェードし、巻き上がり時に箱の上面で切り口が出ないようにする
                float topCapFade = smoothstep(1.0, 0.8, heightRatio);

                // 5. 最終密度を合成
                float noiseMod = lerp(1.0, saturate(noise * 1.45), _NoiseStrength);
                return simDensity * areaFade * heightProfile * topCapFade * noiseMod * _DensityMultiplier;
            }

            // =========================================================================
            // 頂点・フラグメントシェーダー
            // =========================================================================

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 rayOriginWS = _WorldSpaceCameraPos;
                float3 rayDirWS = normalize(input.positionWS - rayOriginWS);

                // 非正規化のオブジェクト空間方向により t がワールド距離（メートル）と一致
                float3 rayOriginOS = TransformWorldToObject(rayOriginWS);
                float3 rayDirOS = TransformWorldToObjectDir(rayDirWS, false);

                float tNear;
                float tFar;
                if (!IntersectUnitBox(rayOriginOS, rayDirOS, tNear, tFar))
                {
                    discard;
                }

                float startDist = max(tNear, 0.0);

                // シーン深度を取得しレイ方向のワールド距離へ変換
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float3 camForwardWS = -UNITY_MATRIX_V[2].xyz;
                float cosAngle = max(dot(rayDirWS, camForwardWS), 0.0001);
                float sceneRayDist = sceneEyeDepth / cosAngle;

                float endDist = min(tFar, sceneRayDist);
                float totalMarchLength = endDist - startDist;

                if (totalMarchLength <= 0.001)
                {
                    discard;
                }

                float detailedLength = min(totalMarchLength, _MaxMarchDistance);
                float farTailLength = max(totalMarchLength - _MaxMarchDistance, 0.0);

                int stepCount = max((int)_StepCount, 4);
                float stepSize = detailedLength / (float)stepCount;

                // ピクセルごとのジッターでステップ由来の縞模様を除去
                float jitter = InterleavedGradientNoise(input.positionCS.xy);
                float currentDist = startDist + stepSize * jitter;

                // 影なしの超軽量フォワードスキャッタリング
                Light mainLight = GetMainLight();
                float sunDot = saturate(dot(rayDirWS, mainLight.direction));
                half3 scatterTerm = _ScatterColor.rgb * mainLight.color * (pow(sunDot, 4.0) * _ScatterStrength);

                float transmittance = 1.0;
                half3 accumColor = half3(0.0, 0.0, 0.0);

                // レイマーチングループ
                [loop]
                for (int i = 0; i < stepCount; i++)
                {
                    if (currentDist >= endDist)
                    {
                        break;
                    }

                    float3 samplePosWS = rayOriginWS + rayDirWS * currentDist;
                    float heightRatio;
                    float flowHighlight;
                    float density = EvaluateFogDensity(samplePosWS, heightRatio, flowHighlight);

                    // 地面やオブジェクトとの接触境界を滑らかにフェード
                    float depthFade = saturate((sceneRayDist - currentDist) / max(_DepthSoftness, 0.01));
                    density *= depthFade;

                    if (density > 0.0005)
                    {
                        float stepExtinction = density * stepSize;
                        float stepTrans = exp(-stepExtinction);

                        // 高さ＋巻き上がり量に応じたグラデーションと散乱色
                        float colorBlend = saturate(heightRatio + flowHighlight * 0.25);
                        half3 fogColor = lerp(_BottomColor.rgb, _TopColor.rgb, colorBlend)
                            + scatterTerm * (0.35 + 0.65 * colorBlend);

                        accumColor += fogColor * (transmittance * (1.0 - stepTrans));
                        transmittance *= stepTrans;

                        if (transmittance < 0.02)
                        {
                            transmittance = 0.0;
                            break;
                        }
                    }

                    currentDist += stepSize;
                }

                // 200m 遠景向け：詳細マーチング距離より奥の区間を解析的に滑らか補完
                if (farTailLength > 0.01 && transmittance > 0.02)
                {
                    float3 tailPosWS = rayOriginWS + rayDirWS * (startDist + detailedLength + farTailLength * 0.5);
                    float tailHeightRatio;
                    float tailFlowHighlight;
                    float tailDensity = EvaluateFogDensity(tailPosWS, tailHeightRatio, tailFlowHighlight) * _FarDensityFactor;
                    float tailTrans = exp(-tailDensity * farTailLength);

                    half3 tailColor = lerp(_BottomColor.rgb, _TopColor.rgb, tailHeightRatio) + scatterTerm * 0.5;
                    accumColor += tailColor * (transmittance * (1.0 - tailTrans));
                    transmittance *= tailTrans;
                }

                float finalAlpha = saturate(1.0 - transmittance);
                if (finalAlpha <= 0.002)
                {
                    discard;
                }

                return half4(accumColor / max(finalAlpha, 0.0001), finalAlpha);
            }
            ENDHLSL
        }
    }
}
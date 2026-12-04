using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

/// <summary>
/// ラジアルブラーを適用するためのScriptableRendererFeature。
/// </summary>
public class RadialBlurFeature : ScriptableRendererFeature
{
    /// <summary>
    /// ラジアルブラーの描画処理を実行するRenderPass。
    /// </summary>
    private class RadialBlurPass : ScriptableRenderPass
    {
        // --- 定数定義 ---

        /// <summary>一時テクスチャの名前</summary>
        private const string TEMP_TEXTURE_NAME = "RadialBlur_Temp";
        /// <summary>ブラー適用パスの名前</summary>
        private const string APPLY_PASS_NAME = "RadialBlur_Apply";
        /// <summary>書き戻しパスの名前</summary>
        private const string COPY_BACK_PASS_NAME = "RadialBlur_CopyBack";
        /// <summary>使用するシェーダーのパスインデックス</summary>
        private const int SHADER_PASS_INDEX = 0;

        /// <summary>画面中央のUV座標値</summary>
        private const float SCREEN_CENTER_COORD = 0.5f;
        /// <summary>画面領域の最小UV値</summary>
        private const float MIN_SCREEN_UV = 0.0f;
        /// <summary>画面領域の最大UV値</summary>
        private const float MAX_SCREEN_UV = 1.0f;
        /// <summary>減衰開始と終了の最小間隔（ゼロ除算防止用）</summary>
        private const float MIN_ATTENUATION_RANGE = 0.001f;
        /// <summary>描画を実行する最小の有効ブラー強度</summary>
        private const float MIN_ACTIVE_BLUR_STRENGTH = 0.0001f;

        /// <summary>Blit処理時のスケールとバイアス</summary>
        private static readonly Vector4 BLIT_SCALE_BIAS = new Vector4(1f, 1f, 0f, 0f);

        // --- シェーダープロパティID ---

        /// <summary>_BlurStrengthのプロパティID</summary>
        private static readonly int PROP_BLUR_STRENGTH = Shader.PropertyToID("_BlurStrength");
        /// <summary>_SampleCountのプロパティID</summary>
        private static readonly int PROP_SAMPLE_COUNT = Shader.PropertyToID("_SampleCount");
        /// <summary>_MaskRadiusのプロパティID</summary>
        private static readonly int PROP_MASK_RADIUS = Shader.PropertyToID("_MaskRadius");
        /// <summary>_MaskContrastのプロパティID</summary>
        private static readonly int PROP_MASK_CONTRAST = Shader.PropertyToID("_MaskContrast");
        /// <summary>_DitherStrengthのプロパティID</summary>
        private static readonly int PROP_DITHER_STRENGTH = Shader.PropertyToID("_DitherStrength");
        /// <summary>_BlurCenterのプロパティID</summary>
        private static readonly int PROP_BLUR_CENTER = Shader.PropertyToID("_BlurCenter");

        // --- メンバー変数 ---

        /// <summary>ブラー描画用のマテリアル</summary>
        private Material m_blurMaterial;

        /// <summary>
        /// RenderGraphのパス間で受け渡すデータクラス。
        /// </summary>
        private class PassData
        {
            /// <summary>入力元テクスチャハンドル</summary>
            public TextureHandle m_sourceTexture;
            /// <summary>描画に使用するマテリアル</summary>
            public Material m_material;
        }

        /// <summary>
        /// コンストラクタ。パスを初期化します。
        /// </summary>
        /// <param name="material">ラジアルブラー用のマテリアル。</param>
        public RadialBlurPass(Material material)
        {
            m_blurMaterial = material;

            // ポストプロセス時にカメラの映像を取得できるようにする設定
            requiresIntermediateTexture = true;
        }

        /// <summary>
        /// RenderGraphに描画パスを記録します。
        /// </summary>
        /// <param name="renderGraph">現在のRenderGraph。</param>
        /// <param name="frameData">フレーム単位のコンテキストデータ。</param>
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (m_blurMaterial == null)
            {
                return;
            }

            // Volumeの取得と有効判定
            RadialBlurVolume volume = VolumeManager.instance.stack.GetComponent<RadialBlurVolume>();
            if (volume == null || !volume.IsActive())
            {
                return;
            }

            // カメラデータとリソースデータの取得
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            TextureHandle sourceTexture = resourceData.activeColorTexture;
            if (!sourceTexture.IsValid())
            {
                return;
            }

            // Volumeの値と減衰計算をマテリアルに反映（減衰により強度が0になった場合は描画をスキップ）
            if (!TryUpdateMaterialParameters(volume, cameraData.camera))
            {
                return;
            }

            // 作業用の一時テクスチャを作成
            TextureHandle tempTexture = CreateTempTexture(renderGraph, cameraData);

            // 1回目の描画：カメラ映像にブラーをかけて一時テクスチャへ出力
            RecordApplyBlurPass(renderGraph, sourceTexture, tempTexture);

            // 2回目の描画：一時テクスチャからカメラ映像へ書き戻す
            RecordCopyBackPass(renderGraph, tempTexture, sourceTexture);
        }

        /// <summary>
        /// Volumeの設定値および各種減衰を計算してマテリアルに反映します。
        /// </summary>
        /// <param name="volume">ラジアルブラーのVolumeコンポーネント。</param>
        /// <param name="camera">現在描画中のカメラ。</param>
        /// <returns>
        /// true：有効なブラー強度が計算され、描画可能です。
        /// false：減衰によってブラー強度が0になったかカメラ背面のため、描画をスキップします。
        /// </returns>
        private bool TryUpdateMaterialParameters(RadialBlurVolume volume, Camera camera)
        {
            // ブラーの中心UV座標と減衰後の最終ブラー強度を計算
            if (!TryCalculateBlurParameters(volume, camera, out Vector2 centerUV, out float effectiveBlurStrength))
            {
                return false;
            }

            // 減衰後の強度がほぼ0であれば描画しない
            if (effectiveBlurStrength <= MIN_ACTIVE_BLUR_STRENGTH)
            {
                return false;
            }

            // 各パラメータをマテリアルにセット
            m_blurMaterial.SetFloat(PROP_BLUR_STRENGTH, effectiveBlurStrength);
            m_blurMaterial.SetInt(PROP_SAMPLE_COUNT, volume.sampleCount.value);
            m_blurMaterial.SetFloat(PROP_MASK_RADIUS, volume.maskRadius.value);
            m_blurMaterial.SetFloat(PROP_MASK_CONTRAST, volume.maskContrast.value);
            m_blurMaterial.SetFloat(PROP_DITHER_STRENGTH, volume.ditherStrength.value);
            m_blurMaterial.SetVector(PROP_BLUR_CENTER, centerUV);

            return true;
        }

        /// <summary>
        /// ブラーの中心UV座標と、画面端減衰・カメラ距離減衰を適用したブラー強度を計算します。
        /// </summary>
        /// <param name="volume">ラジアルブラーのVolumeコンポーネント。</param>
        /// <param name="camera">現在描画中のカメラ。</param>
        /// <param name="centerUV">計算された中心のUV座標。</param>
        /// <param name="effectiveBlurStrength">減衰適用後のブラー強度。</param>
        /// <returns>
        /// true：計算に成功しました。
        /// false：対象がカメラ背面にあるか減衰しきっているため描画不要です。
        /// </returns>
        private bool TryCalculateBlurParameters(RadialBlurVolume volume, Camera camera, out Vector2 centerUV, out float effectiveBlurStrength)
        {
            float baseStrength = volume.blurStrength.value;
            Transform targetTransform = RadialBlurVolume.GetTargetTransform();

            // オブジェクト追従を使用しない場合、または対象が未設定の場合は従来の2D UV座標を使用
            if (!volume.useTargetObject.value || targetTransform == null || camera == null)
            {
                centerUV = volume.blurCenter.value;
                effectiveBlurStrength = baseStrength;
                return true;
            }

            // 発生源オブジェクトのワールド座標をビューポート座標に変換
            Vector3 targetWorldPos = targetTransform.position;
            Vector3 viewportPos = camera.WorldToViewportPoint(targetWorldPos);

            // カメラの背面に回った場合は描画しない（そこに至る前に画面外減衰で滑らかに0になる）
            if (viewportPos.z <= 0f)
            {
                centerUV = Vector2.zero;
                effectiveBlurStrength = 0f;
                return false;
            }

            // 1. 画面端〜画面外への移動に伴う減衰率を計算
            float edgeAttenuation = CalculateScreenEdgeAttenuation(volume, viewportPos);
            if (edgeAttenuation <= 0f)
            {
                centerUV = Vector2.zero;
                effectiveBlurStrength = 0f;
                return false;
            }

            // 2. カメラとの距離に応じた減衰率を計算（オンの場合のみ）
            float distanceAttenuation = CalculateCameraDistanceAttenuation(volume, camera.transform.position, targetWorldPos);
            if (distanceAttenuation <= 0f)
            {
                centerUV = Vector2.zero;
                effectiveBlurStrength = 0f;
                return false;
            }

            // 3. 起点が画面端から外へ行き過ぎないようにマージン内でクランプ
            float margin = volume.maxCenterEdgeMargin.value;
            float clampedX = Mathf.Clamp(viewportPos.x, MIN_SCREEN_UV - margin, MAX_SCREEN_UV + margin);
            float clampedY = Mathf.Clamp(viewportPos.y, MIN_SCREEN_UV - margin, MAX_SCREEN_UV + margin);

            centerUV = new Vector2(clampedX, clampedY);
            effectiveBlurStrength = baseStrength * edgeAttenuation * distanceAttenuation;
            return true;
        }

        /// <summary>
        /// 画面中心から画面端・画面外への位置に応じた減衰率（0.0 ～ 1.0）を計算します。
        /// </summary>
        /// <param name="volume">ラジアルブラーのVolumeコンポーネント。</param>
        /// <param name="viewportPos">発生源のビューポート座標。</param>
        /// <returns>画面端・画面外の減衰率（1.0で減衰なし、0.0で完全に消滅）。</returns>
        private float CalculateScreenEdgeAttenuation(RadialBlurVolume volume, Vector3 viewportPos)
        {
            // 画面中央(0.5, 0.5)からの距離を計算（0.0が中央、0.5が画面端、0.5より大きいと画面外）
            float offsetX = Mathf.Abs(viewportPos.x - SCREEN_CENTER_COORD);
            float offsetY = Mathf.Abs(viewportPos.y - SCREEN_CENTER_COORD);
            float maxAxisOffset = Mathf.Max(offsetX, offsetY);

            float startOffset = volume.edgeAttenuationStart.value;
            float endOffset = Mathf.Max(startOffset + MIN_ATTENUATION_RANGE, volume.edgeAttenuationEnd.value);

            // 減衰開始位置より内側なら減衰なし
            if (maxAxisOffset <= startOffset)
            {
                return 1.0f;
            }

            // 減衰終了位置より外側なら完全に0
            if (maxAxisOffset >= endOffset)
            {
                return 0.0f;
            }

            // 画面端から画面外にかけてSmoothStepで滑らかに減衰させる
            float normalizedRatio = Mathf.InverseLerp(startOffset, endOffset, maxAxisOffset);
            return 1.0f - Mathf.SmoothStep(0.0f, 1.0f, normalizedRatio);
        }

        /// <summary>
        /// カメラと発生源オブジェクトの距離に応じた減衰率（0.0 ～ 1.0）を計算します。
        /// </summary>
        /// <param name="volume">ラジアルブラーのVolumeコンポーネント。</param>
        /// <param name="cameraPos">カメラのワールド座標。</param>
        /// <param name="targetPos">発生源オブジェクトのワールド座標。</param>
        /// <returns>距離減衰率（1.0で減衰なし、0.0で完全に消滅）。</returns>
        private float CalculateCameraDistanceAttenuation(RadialBlurVolume volume, Vector3 cameraPos, Vector3 targetPos)
        {
            // カメラ距離減衰がオフの場合は減衰させない
            if (!volume.enableCameraDistanceAttenuation.value)
            {
                return 1.0f;
            }

            float distance = Vector3.Distance(cameraPos, targetPos);
            float startDistance = volume.attenuationStartDistance.value;
            float maxDistance = Mathf.Max(startDistance + MIN_ATTENUATION_RANGE, volume.attenuationMaxDistance.value);

            if (distance <= startDistance)
            {
                return 1.0f;
            }

            if (distance >= maxDistance)
            {
                return 0.0f;
            }

            // 距離に応じて滑らかに減衰させる
            float normalizedRatio = Mathf.InverseLerp(startDistance, maxDistance, distance);
            return 1.0f - Mathf.SmoothStep(0.0f, 1.0f, normalizedRatio);
        }

        /// <summary>
        /// ブラー処理用の一時テクスチャを作成します。
        /// </summary>
        /// <param name="renderGraph">現在のRenderGraph。</param>
        /// <param name="cameraData">カメラデータ。</param>
        /// <returns>作成された一時テクスチャのハンドル。</returns>
        private TextureHandle CreateTempTexture(RenderGraph renderGraph, UniversalCameraData cameraData)
        {
            RenderTextureDescriptor descriptor = cameraData.cameraTargetDescriptor;
            descriptor.depthBufferBits = 0; // カラー情報のみ扱うため深度バッファは不要

            return UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, TEMP_TEXTURE_NAME, false);
        }

        /// <summary>
        /// カメラ映像にブラーを適用して一時テクスチャに書き込むパスを記録します。
        /// </summary>
        /// <param name="renderGraph">現在のRenderGraph。</param>
        /// <param name="sourceTexture">入力元のカメラ映像テクスチャ。</param>
        /// <param name="tempTexture">出力先の一時テクスチャ。</param>
        private void RecordApplyBlurPass(RenderGraph renderGraph, TextureHandle sourceTexture, TextureHandle tempTexture)
        {
            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(APPLY_PASS_NAME, out PassData passData))
            {
                passData.m_sourceTexture = sourceTexture;
                passData.m_material = m_blurMaterial;

                builder.UseTexture(sourceTexture, AccessFlags.Read);
                builder.SetRenderAttachment(tempTexture, 0);

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    Blitter.BlitTexture(context.cmd, data.m_sourceTexture, BLIT_SCALE_BIAS, data.m_material, SHADER_PASS_INDEX);
                });
            }
        }

        /// <summary>
        /// 一時テクスチャの内容をカメラのカラーターゲットへ書き戻すパスを記録します。
        /// </summary>
        /// <param name="renderGraph">現在のRenderGraph。</param>
        /// <param name="tempTexture">入力元の一時テクスチャ。</param>
        /// <param name="destinationTexture">出力先のカメラ映像テクスチャ。</param>
        private void RecordCopyBackPass(RenderGraph renderGraph, TextureHandle tempTexture, TextureHandle destinationTexture)
        {
            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(COPY_BACK_PASS_NAME, out PassData passData))
            {
                passData.m_sourceTexture = tempTexture;

                builder.UseTexture(tempTexture, AccessFlags.Read);
                builder.SetRenderAttachment(destinationTexture, 0);

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    Blitter.BlitTexture(context.cmd, data.m_sourceTexture, BLIT_SCALE_BIAS, 0.0f, false);
                });
            }
        }

        /// <summary>
        /// 旧レンダリングパイプライン互換用の実行メソッド（RenderGraph環境では使用されません）。
        /// </summary>
        /// <param name="context">レンダーコンテキスト。</param>
        /// <param name="renderingData">レンダリングデータ。</param>
        [Obsolete("This rendering path is for compatibility mode only. Use Render Graph API instead.")]
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
        }
    }

    // --- Inspector設定項目（既存のシリアライズ維持のため変数名は固定） ---

    /// <summary>ラジアルブラーに使用するマテリアル</summary>
    [Tooltip("PostProcess/RadialBlurAdvancedシェーダーが設定されたマテリアルを指定します。")]
    [SerializeField] private Material material;

    /// <summary>パスを実行するタイミング</summary>
    [Tooltip("ポストプロセスを適用するレンダリングイベントのタイミングを指定します。")]
    [SerializeField] private RenderPassEvent renderEvent = RenderPassEvent.BeforeRenderingPostProcessing;

    // --- メンバー変数 ---

    /// <summary>生成されたカスタムレンダーパス</summary>
    private RadialBlurPass m_customPass;

    /// <summary>
    /// Featureの初期化時に呼び出され、RenderPassを生成します。
    /// </summary>
    public override void Create()
    {
        m_customPass = new RadialBlurPass(material);
        m_customPass.renderPassEvent = renderEvent;
    }

    /// <summary>
    /// フレームごとに呼び出され、条件を満たしている場合にRenderPassをキューに追加します。
    /// </summary>
    /// <param name="renderer">現在のScriptableRenderer。</param>
    /// <param name="renderingData">レンダリングデータ。</param>
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null || m_customPass == null)
        {
            return;
        }

        RadialBlurVolume volume = VolumeManager.instance.stack.GetComponent<RadialBlurVolume>();
        if (volume != null && volume.IsActive())
        {
            renderer.EnqueuePass(m_customPass);
        }
    }
}
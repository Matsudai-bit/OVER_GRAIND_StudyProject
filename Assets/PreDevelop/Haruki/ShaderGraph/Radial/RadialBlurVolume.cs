using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// ラジアルブラーのVolumeコンポーネント。
/// </summary>
[Serializable]
[VolumeComponentMenu("Custom/Radial Blur")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public class RadialBlurVolume : VolumeComponent, IPostProcessComponent
{
    // --- 定数定義 ---

    /// <summary>ブラー強度のデフォルト値</summary>
    private const float DEFAULT_BLUR_STRENGTH = 0f;
    /// <summary>ブラー強度の最小値</summary>
    private const float MIN_BLUR_STRENGTH = 0f;
    /// <summary>ブラー強度の最大値</summary>
    private const float MAX_BLUR_STRENGTH = 1f;

    /// <summary>サンプル数のデフォルト値</summary>
    private const int DEFAULT_SAMPLE_COUNT = 16;
    /// <summary>サンプル数の最小値</summary>
    private const int MIN_SAMPLE_COUNT = 4;
    /// <summary>サンプル数の最大値</summary>
    private const int MAX_SAMPLE_COUNT = 64;

    /// <summary>マスク半径のデフォルト値</summary>
    private const float DEFAULT_MASK_RADIUS = 0.2f;
    /// <summary>マスク半径の最小値</summary>
    private const float MIN_MASK_RADIUS = 0f;
    /// <summary>マスク半径の最大値</summary>
    private const float MAX_MASK_RADIUS = 1f;

    /// <summary>マスクコントラストのデフォルト値</summary>
    private const float DEFAULT_MASK_CONTRAST = 2.5f;
    /// <summary>マスクコントラストの最小値</summary>
    private const float MIN_MASK_CONTRAST = 0.1f;
    /// <summary>マスクコントラストの最大値</summary>
    private const float MAX_MASK_CONTRAST = 10f;

    /// <summary>ディザ強度のデフォルト値</summary>
    private const float DEFAULT_DITHER_STRENGTH = 1.0f;
    /// <summary>ディザ強度の最小値</summary>
    private const float MIN_DITHER_STRENGTH = 0f;
    /// <summary>ディザ強度の最大値</summary>
    private const float MAX_DITHER_STRENGTH = 1f;

    /// <summary>画面端の減衰開始位置のデフォルト値（0.0が中央、0.5が画面端）</summary>
    private const float DEFAULT_EDGE_ATTENUATION_START = 0.35f;
    /// <summary>画面端の減衰開始位置の最小値</summary>
    private const float MIN_EDGE_ATTENUATION_START = 0f;
    /// <summary>画面端の減衰開始位置の最大値</summary>
    private const float MAX_EDGE_ATTENUATION_START = 1f;

    /// <summary>画面外の減衰終了位置のデフォルト値（0.5以上が画面外）</summary>
    private const float DEFAULT_EDGE_ATTENUATION_END = 0.75f;
    /// <summary>画面外の減衰終了位置の最小値</summary>
    private const float MIN_EDGE_ATTENUATION_END = 0.1f;
    /// <summary>画面外の減衰終了位置の最大値</summary>
    private const float MAX_EDGE_ATTENUATION_END = 2f;

    /// <summary>起点が画面端からはみ出せる最大マージンのデフォルト値</summary>
    private const float DEFAULT_MAX_CENTER_EDGE_MARGIN = 0.05f;
    /// <summary>起点が画面端からはみ出せる最大マージンの最小値</summary>
    private const float MIN_MAX_CENTER_EDGE_MARGIN = 0f;
    /// <summary>起点が画面端からはみ出せる最大マージンの最大値</summary>
    private const float MAX_MAX_CENTER_EDGE_MARGIN = 0.5f;

    /// <summary>カメラ距離減衰の開始距離のデフォルト値</summary>
    private const float DEFAULT_ATTENUATION_START_DISTANCE = 5f;
    /// <summary>カメラ距離減衰の最大距離のデフォルト値</summary>
    private const float DEFAULT_ATTENUATION_MAX_DISTANCE = 30f;
    /// <summary>距離パラメータの最小値</summary>
    private const float MIN_DISTANCE_VALUE = 0f;

    /// <summary>ブラー中心UVのデフォルト値（画面中央）</summary>
    private static readonly Vector2 DEFAULT_BLUR_CENTER = new Vector2(0.5f, 0.5f);

    // --- 静的メンバー変数（シーン上の追従対象オブジェクト保持用） ---

    /// <summary>現在ブラーの発生源として追従しているシーン上のTransform</summary>
    private static Transform m_sTargetTransform;

    // --- 既存のVolumeパラメータ（シリアライズ維持のため変数名は変更しない） ---

    /// <summary>ブラーの強度</summary>
    [Header("Blur Settings")]
    [Tooltip("ブラーの強度を設定します。")]
    public ClampedFloatParameter blurStrength = new ClampedFloatParameter(DEFAULT_BLUR_STRENGTH, MIN_BLUR_STRENGTH, MAX_BLUR_STRENGTH);

    /// <summary>ブラーのサンプリング回数</summary>
    [Tooltip("サンプリング回数を設定します。値が大きいほど滑らかになります。")]
    public ClampedIntParameter sampleCount = new ClampedIntParameter(DEFAULT_SAMPLE_COUNT, MIN_SAMPLE_COUNT, MAX_SAMPLE_COUNT);

    /// <summary>ブラーがかからない中央のマスク半径</summary>
    [Header("Mask Settings")]
    [Tooltip("中心付近のブラーがかからない領域の半径を設定します。")]
    public ClampedFloatParameter maskRadius = new ClampedFloatParameter(DEFAULT_MASK_RADIUS, MIN_MASK_RADIUS, MAX_MASK_RADIUS);

    /// <summary>マスク境界のコントラスト</summary>
    [Tooltip("マスク境界のグラデーションの強さを設定します。")]
    public ClampedFloatParameter maskContrast = new ClampedFloatParameter(DEFAULT_MASK_CONTRAST, MIN_MASK_CONTRAST, MAX_MASK_CONTRAST);

    /// <summary>ディザリングの強度</summary>
    [Header("Dither Settings")]
    [Tooltip("サンプリングの偏りを散らすディザリングの強度を設定します。")]
    public ClampedFloatParameter ditherStrength = new ClampedFloatParameter(DEFAULT_DITHER_STRENGTH, MIN_DITHER_STRENGTH, MAX_DITHER_STRENGTH);

    /// <summary>ブラーの中心座標（UV空間: 0.0 ～ 1.0）</summary>
    [Tooltip("画面上のブラーの中心位置（UV座標）を設定します。")]
    public Vector2Parameter blurCenter = new Vector2Parameter(DEFAULT_BLUR_CENTER);

    // --- 新規追加パラメータ（オブジェクト追従・画面端減衰・カメラ距離減衰） ---

    /// <summary>シーン上の発生源オブジェクトを追従するかどうか</summary>
    [Header("Target Object Tracking")]
    [Tooltip("有効にすると、RadialBlurTargetControllerで指定されたシーン上のオブジェクトの位置を起点にします。")]
    public BoolParameter useTargetObject = new BoolParameter(false);

    /// <summary>画面中心から端に向かって減衰を開始する位置（0.0=画面中央、0.5=画面端）</summary>
    [Header("Screen Edge Attenuation")]
    [Tooltip("画面端へ向かう際に減衰を開始する位置（0.0が画面中央、0.5が画面端）。")]
    public ClampedFloatParameter edgeAttenuationStart = new ClampedFloatParameter(DEFAULT_EDGE_ATTENUATION_START, MIN_EDGE_ATTENUATION_START, MAX_EDGE_ATTENUATION_START);

    /// <summary>画面外に出てブラーが完全に0になる位置（0.5以上が画面外）</summary>
    [Tooltip("画面外へ出た際にブラー強度が完全に0になる位置（0.5が画面端、それ以上が画面外）。")]
    public ClampedFloatParameter edgeAttenuationEnd = new ClampedFloatParameter(DEFAULT_EDGE_ATTENUATION_END, MIN_EDGE_ATTENUATION_END, MAX_EDGE_ATTENUATION_END);

    /// <summary>起点が画面端から外へ行き過ぎないように制限するマージン</summary>
    [Tooltip("発生源が画面外に出た際、ブラーの起点UVが画面端からどれだけ外へ移動できるかの上限値。小さくするほど端での過剰な引っ張りを防ぎます。")]
    public ClampedFloatParameter maxCenterEdgeMargin = new ClampedFloatParameter(DEFAULT_MAX_CENTER_EDGE_MARGIN, MIN_MAX_CENTER_EDGE_MARGIN, MAX_MAX_CENTER_EDGE_MARGIN);

    /// <summary>カメラと発生源オブジェクトの距離による減衰を有効にするかどうか</summary>
    [Header("Camera Distance Attenuation")]
    [Tooltip("発生源オブジェクトを追従する際、カメラからの距離に応じたブラー減衰のオン・オフを切り替えます。")]
    public BoolParameter enableCameraDistanceAttenuation = new BoolParameter(false);

    /// <summary>カメラ距離減衰が開始される距離</summary>
    [Tooltip("この距離より離れるとブラーが減衰し始めます。")]
    public MinFloatParameter attenuationStartDistance = new MinFloatParameter(DEFAULT_ATTENUATION_START_DISTANCE, MIN_DISTANCE_VALUE);

    /// <summary>カメラ距離減衰によってブラーが完全に0になる最大距離</summary>
    [Tooltip("カメラからの距離がこの値に達するとブラー強度が0になります。")]
    public MinFloatParameter attenuationMaxDistance = new MinFloatParameter(DEFAULT_ATTENUATION_MAX_DISTANCE, MIN_DISTANCE_VALUE);

    // --- 発生源オブジェクト管理メソッド ---

    /// <summary>
    /// ブラーの発生源となるシーン上のTransformを設定します。
    /// </summary>
    /// <param name="targetTransform">発生源にするオブジェクトのTransform。</param>
    public static void SetTargetTransform(Transform targetTransform)
    {
        m_sTargetTransform = targetTransform;
    }

    /// <summary>
    /// 現在設定されている発生源オブジェクトのTransformを取得します。
    /// </summary>
    /// <returns>発生源オブジェクトのTransform。未設定の場合はnull。</returns>
    public static Transform GetTargetTransform()
    {
        return m_sTargetTransform;
    }

    // --- IPostProcessComponent 実装 ---

    /// <summary>
    /// エフェクトが有効かどうかを判定します。
    /// </summary>
    /// <returns>
    /// true：ブラー強度が0より大きく、エフェクトが有効です。
    /// false：ブラー強度が0以下で、エフェクトが無効です。
    /// </returns>
    public bool IsActive()
    {
        return blurStrength.value > 0f;
    }

    /// <summary>
    /// タイルベースのレンダリングと互換性があるかを判定します。
    /// </summary>
    /// <returns>
    /// true：互換性があります。
    /// false：互換性がありません。
    /// </returns>
    public bool IsTileCompatible()
    {
        return false;
    }
}
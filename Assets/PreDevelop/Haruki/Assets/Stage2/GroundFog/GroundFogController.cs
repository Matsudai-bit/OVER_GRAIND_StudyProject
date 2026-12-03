using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// <summary>
/// 地面に滞留する霧の2D流体シミュレーションと描画パラメータを統括するコントローラーです。
/// 霧を描画するキューブ（Boxメッシュ）を持つオブジェクトにアタッチして使用します。
/// </summary>
[RequireComponent(typeof(MeshRenderer))]
public class GroundFogController : MonoBehaviour
{
    // Compute Shader のスレッドグループサイズ
    private const int THREAD_GROUP_SIZE = 8;

    // 1フレームあたりの最大計算デルタタイム（低FPS時の発散防止）
    private const float MAX_DELTA_TIME = 0.033f;

    // インタラクターの最大同時処理数
    private const int MAX_INTERACTOR_COUNT = 128;

    // 1フレームに同時処理できる吹き飛ばしイベントの最大数
    private const int MAX_BLAST_COUNT = 16;

    // 構造体サイズ（ComputeBuffer 用、16バイトアライメント）
    private const int INTERACTOR_STRUCT_STRIDE = 64;
    private const int BLAST_STRUCT_STRIDE = 32;

    // 流体シミュレーション用構造体（HLSL とメモリ配置を完全一致させる）
    [StructLayout(LayoutKind.Sequential)]
    private struct FogInteractorData
    {
        public Vector2 positionXZ;
        public Vector2 prevPositionXZ;
        public Vector2 velocityXZ;
        public Vector2 halfExtents;
        public Vector2 rightAxisXZ;
        public float stirStrength;
        public float obstacleMask;
        public float speedFactor;
        public float submersion;
        public int shapeType;
        public float pushOutStrength;
    }

    // 吹き飛ばしイベント用構造体（HLSL とメモリ配置を完全一致させる）
    [StructLayout(LayoutKind.Sequential)]
    private struct FogBlastData
    {
        public Vector2 positionXZ;
        public float radius;
        public float strength;
        public float densityClear;
        public float padding0;
        public float padding1;
        public float padding2;
    }

    // シーン内の全インタラクターを保持する静的リスト
    private static readonly List<GroundFogInteractor> m_registeredInteractors = new List<GroundFogInteractor>();

    // 現在アクティブなコントローラー参照
    private static GroundFogController m_activeInstance;

    // シェーダープロパティ ID キャッシュ
    private static readonly int PROP_FOG_DENSITY_TEX = Shader.PropertyToID("_FogDensityTex");
    private static readonly int PROP_FOG_VELOCITY_TEX = Shader.PropertyToID("_FogVelocityTex");
    private static readonly int PROP_FOG_OBSTACLE_TEX = Shader.PropertyToID("_FogObstacleTex");
    private static readonly int PROP_SIM_ORIGIN = Shader.PropertyToID("_SimOrigin");
    private static readonly int PROP_SIM_SIZE = Shader.PropertyToID("_SimSize");
    private static readonly int PROP_SIM_TIME = Shader.PropertyToID("_SimTime");
    private static readonly int PROP_AMBIENT_WIND = Shader.PropertyToID("_AmbientWind");
    private static readonly int PROP_AMBIENT_DENSITY_SCALE = Shader.PropertyToID("_AmbientDensityScale");
    private static readonly int PROP_AMBIENT_DENSITY_CONTRAST = Shader.PropertyToID("_AmbientDensityContrast");
    private static readonly int PROP_FOG_BOUNDS_MIN = Shader.PropertyToID("_FogBoundsMin");
    private static readonly int PROP_FOG_BOUNDS_MAX = Shader.PropertyToID("_FogBoundsMax");

    /// <summary>
    /// 流体シミュレーションを実行する Compute Shader。
    /// </summary>
    [Header("シミュレーション設定")]
    [SerializeField]
    private ComputeShader m_simulationShader;

    /// <summary>
    /// 流体シミュレーションのグリッド解像度（低いほど軽量：128〜256推奨）。
    /// </summary>
    [SerializeField]
    [Range(64, 512)]
    private int m_simulationResolution = 256;

    /// <summary>
    /// 流体シミュレーションを適用するワールド空間の1辺サイズ（メートル）。
    /// </summary>
    [SerializeField]
    [Range(10.0f, 120.0f)]
    private float m_simulationAreaSize = 40.0f;

    /// <summary>
    /// シミュレーション領域を追従させる対象（プレイヤーやカメラ推奨。未設定時は固定）。
    /// </summary>
    [SerializeField]
    private Transform m_followTarget;

    /// <summary>
    /// 圧力計算のヤコビ反復回数（10〜16程度で軽量かつ十分な流れになります）。
    /// </summary>
    [SerializeField]
    [Range(4, 32)]
    private int m_pressureIterations = 12;

    /// <summary>
    /// 速度の減衰係数（大きいほど動きが早く収まります）。
    /// </summary>
    [Header("霧の物理挙動")]
    [SerializeField]
    [Range(0.1f, 5.0f)]
    private float m_velocityDissipation = 1.1f;

    /// <summary>
    /// かき分けや吹き飛ばし後、元の滞留状態へ戻る速さ。
    /// </summary>
    [SerializeField]
    [Range(0.05f, 3.0f)]
    private float m_densityRecoveryRate = 0.32f;

    /// <summary>
    /// 霧密度のわずかな自然拡散係数（境界を柔らかく馴染ませます）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 2.0f)]
    private float m_densityDiffusion = 0.45f;

    /// <summary>
    /// 渦の巻き込み強さ（大きいほどかき分け時にくるくる巻きます）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 10.0f)]
    private float m_vorticityStrength = 3.0f;

    /// <summary>
    /// かき分け時の基準影響範囲（メートル）。移動速度に応じてここから自動拡大します。
    /// </summary>
    [SerializeField]
    [Range(0.1f, 2.5f)]
    private float m_stirEdgeSoftness = 0.65f;

    /// <summary>
    /// 霧全体に与えるわずかな環境風（XZ 方向、m/s）。
    /// </summary>
    [Header("静止時の自然な動き・密度ムラ")]
    [SerializeField]
    private Vector2 m_ambientWind = new Vector2(0.22f, 0.08f);

    /// <summary>
    /// 触れていない際の自然なゆらぎ（対流カールノイズ）の空間スケール。
    /// </summary>
    [SerializeField]
    [Range(0.02f, 0.5f)]
    private float m_ambientTurbulenceScale = 0.09f;

    /// <summary>
    /// 触れていない際の自然なゆらぎ（対流カールノイズ）の強さ（m/s）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 3.0f)]
    private float m_ambientTurbulenceStrength = 0.75f;

    /// <summary>
    /// 霧の濃い溜まり・薄い切れ間の空間スケール（小さいほど大きなムラになります）。
    /// </summary>
    [SerializeField]
    [Range(0.01f, 0.3f)]
    private float m_ambientDensityScale = 0.06f;

    /// <summary>
    /// 霧の自然な濃淡コントラスト（0で均一、大きいほど濃い場所と薄い場所の差が明確）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 0.85f)]
    private float m_ambientDensityContrast = 0.45f;

    // 描画用レンダラーおよびプロパティブロック
    private MeshRenderer m_meshRenderer;
    private MaterialPropertyBlock m_propertyBlock;

    // 流体シミュレーション用テクスチャ群
    private RenderTexture m_velocityRead;
    private RenderTexture m_velocityWrite;
    private RenderTexture m_densityRead;
    private RenderTexture m_densityWrite;
    private RenderTexture m_divergenceTex;
    private RenderTexture m_pressureRead;
    private RenderTexture m_pressureWrite;
    private RenderTexture m_vorticityTex;
    private RenderTexture m_obstacleTex;

    // インタラクターおよび吹き飛ばし送信用バッファ
    private ComputeBuffer m_interactorBuffer;
    private ComputeBuffer m_blastBuffer;

    // 再利用用CPU側配列（GC発生防止）
    private FogInteractorData[] m_interactorArray;
    private FogBlastData[] m_blastArray;
    private int m_pendingBlastCount;

    // Compute Shader カーネル ID キャッシュ
    private int m_kernelInit;
    private int m_kernelShift;
    private int m_kernelForces;
    private int m_kernelAdvectVel;
    private int m_kernelVorticity;
    private int m_kernelApplyVorticity;
    private int m_kernelDivergence;
    private int m_kernelPressure;
    private int m_kernelSubtractGrad;
    private int m_kernelAdvectDensity;

    // 現在のシミュレーション領域状態
    private Vector2Int m_currentGridCoord;
    private Vector2 m_simOriginXZ;
    private float m_cellSize;
    private float m_simulationTime;
    private bool m_isInitialized;

    /// <summary>
    /// 現在アクティブな GroundFogController インスタンスを取得します。
    /// </summary>
    public static GroundFogController ActiveInstance => m_activeInstance;

    /// <summary>
    /// シミュレーション追従ターゲットを取得または設定します。
    /// </summary>
    public Transform FollowTarget
    {
        get => m_followTarget;
        set => m_followTarget = value;
    }

    /// <summary>
    /// Domain Reload 無効環境向けに静的変数を初期化します。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        m_registeredInteractors.Clear();
        m_activeInstance = null;
    }

    /// <summary>
    /// インタラクターをシミュレーション対象として登録します。
    /// </summary>
    /// <param name="interactor">登録するインタラクター。</param>
    public static void RegisterInteractor(GroundFogInteractor interactor)
    {
        if (interactor == null)
        {
            return;
        }

        if (!m_registeredInteractors.Contains(interactor))
        {
            m_registeredInteractors.Add(interactor);
        }
    }

    /// <summary>
    /// インタラクターをシミュレーション対象から解除します。
    /// </summary>
    /// <param name="interactor">解除するインタラクター。</param>
    public static void UnregisterInteractor(GroundFogInteractor interactor)
    {
        if (interactor == null)
        {
            return;
        }

        m_registeredInteractors.Remove(interactor);
    }

    private void Awake()
    {
        m_meshRenderer = GetComponent<MeshRenderer>();
        m_propertyBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        m_activeInstance = this;
        InitializeSimulation();
    }

    private void OnDisable()
    {
        if (m_activeInstance == this)
        {
            m_activeInstance = null;
        }

        ReleaseResources();
    }

    private void Update()
    {
        if (!m_isInitialized)
        {
            return;
        }

        float dt = Mathf.Min(Time.deltaTime, MAX_DELTA_TIME);
        if (dt <= 0.0f)
        {
            return;
        }

        m_simulationTime += dt;

        // 1. 追従ターゲットに合わせてシミュレーション領域をセル単位でシフト
        UpdateFollowGridShift();

        // 2. インタラクターの運動・ジャンプ検知およびバッファ転送（ここでジャンプ衝撃波も積まれる）
        int activeInteractorCount = CollectInteractorData(dt);
        int activeBlastCount = UploadBlastData();

        // 3. 2D流体シミュレーションを実行
        ExecuteFluidSimulation(dt, activeInteractorCount, activeBlastCount);

        // 4. 描画マテリアルへ結果を反映
        UpdateMaterialProperties();
    }

    /// <summary>
    /// 指定位置から周囲へ霧を吹き飛ばす衝撃波を発生させます。
    /// </summary>
    /// <param name="worldPosition">吹き飛ばしの中心ワールド座標。</param>
    /// <param name="radius">影響半径（メートル）。</param>
    /// <param name="strength">放射状に押し出す速度の強さ（m/s）。</param>
    /// <param name="densityClear">中心付近の霧密度を直接消す割合（0〜1）。</param>
    public void TriggerBlast(Vector3 worldPosition, float radius, float strength, float densityClear = 0.85f)
    {
        if (!m_isInitialized || m_pendingBlastCount >= MAX_BLAST_COUNT)
        {
            return;
        }

        m_blastArray[m_pendingBlastCount] = new FogBlastData
        {
            positionXZ = new Vector2(worldPosition.x, worldPosition.z),
            radius = Mathf.Max(radius, 0.1f),
            strength = strength,
            densityClear = Mathf.Clamp01(densityClear)
        };

        m_pendingBlastCount++;
    }

    /// <summary>
    /// 霧の状態を自然な濃淡を持った初期滞留状態へリセットします。
    /// </summary>
    public void ResetFogSimulation()
    {
        if (!m_isInitialized)
        {
            return;
        }

        int groups = GetDispatchGroupCount();
        ApplyCommonSimulationUniforms(0.016f);

        m_simulationShader.SetTexture(m_kernelInit, "_VelocityWrite", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelInit, "_DensityWrite", m_densityRead);
        m_simulationShader.SetTexture(m_kernelInit, "_PressureWrite", m_pressureRead);
        m_simulationShader.SetTexture(m_kernelInit, "_ObstacleWrite", m_obstacleTex);
        m_simulationShader.Dispatch(m_kernelInit, groups, groups, 1);
    }

    /// <summary>
    /// Compute Shader・テクスチャ・バッファ等のリソースを初期化します。
    /// </summary>
    private void InitializeSimulation()
    {
        ReleaseResources();

        if (m_simulationShader == null)
        {
            Debug.LogError("[GroundFogController] Compute Shader が設定されていません。", this);
            return;
        }

        // カーネル ID を取得
        m_kernelInit = m_simulationShader.FindKernel("CS_Initialize");
        m_kernelShift = m_simulationShader.FindKernel("CS_ShiftGrid");
        m_kernelForces = m_simulationShader.FindKernel("CS_UpdateObstaclesAndForces");
        m_kernelAdvectVel = m_simulationShader.FindKernel("CS_AdvectVelocity");
        m_kernelVorticity = m_simulationShader.FindKernel("CS_ComputeVorticity");
        m_kernelApplyVorticity = m_simulationShader.FindKernel("CS_ApplyVorticity");
        m_kernelDivergence = m_simulationShader.FindKernel("CS_ComputeDivergence");
        m_kernelPressure = m_simulationShader.FindKernel("CS_JacobiPressure");
        m_kernelSubtractGrad = m_simulationShader.FindKernel("CS_SubtractGradient");
        m_kernelAdvectDensity = m_simulationShader.FindKernel("CS_AdvectDensity");

        // テクスチャ生成
        m_velocityRead = CreateSimulationTexture(GraphicsFormat.R16G16_SFloat);
        m_velocityWrite = CreateSimulationTexture(GraphicsFormat.R16G16_SFloat);
        m_densityRead = CreateSimulationTexture(GraphicsFormat.R16_SFloat);
        m_densityWrite = CreateSimulationTexture(GraphicsFormat.R16_SFloat);
        m_divergenceTex = CreateSimulationTexture(GraphicsFormat.R16_SFloat);
        m_pressureRead = CreateSimulationTexture(GraphicsFormat.R16_SFloat);
        m_pressureWrite = CreateSimulationTexture(GraphicsFormat.R16_SFloat);
        m_vorticityTex = CreateSimulationTexture(GraphicsFormat.R16_SFloat);
        m_obstacleTex = CreateSimulationTexture(GraphicsFormat.R16_SFloat);

        // GPU送信用バッファとCPU再利用配列を確保
        m_interactorArray = new FogInteractorData[MAX_INTERACTOR_COUNT];
        m_blastArray = new FogBlastData[MAX_BLAST_COUNT];
        m_interactorBuffer = new ComputeBuffer(MAX_INTERACTOR_COUNT, INTERACTOR_STRUCT_STRIDE);
        m_blastBuffer = new ComputeBuffer(MAX_BLAST_COUNT, BLAST_STRUCT_STRIDE);
        m_pendingBlastCount = 0;

        // 初期グリッド原点とセルサイズを算出
        m_cellSize = m_simulationAreaSize / m_simulationResolution;
        Vector2 targetCenterXZ = GetTargetCenterXZ();
        m_currentGridCoord = CalculateGridCoord(targetCenterXZ);
        m_simOriginXZ = CalculateOriginFromGridCoord(m_currentGridCoord);
        m_simulationTime = 0.0f;

        m_isInitialized = true;

        ResetFogSimulation();
        UpdateMaterialProperties();
    }

    /// <summary>
    /// 追従ターゲットの移動量に応じてグリッドをセル単位でシフトします。
    /// </summary>
    private void UpdateFollowGridShift()
    {
        Vector2 targetCenterXZ = GetTargetCenterXZ();
        Vector2Int newGridCoord = CalculateGridCoord(targetCenterXZ);
        Vector2Int cellShift = newGridCoord - m_currentGridCoord;

        if (cellShift == Vector2Int.zero)
        {
            return;
        }

        m_currentGridCoord = newGridCoord;
        m_simOriginXZ = CalculateOriginFromGridCoord(m_currentGridCoord);

        int groups = GetDispatchGroupCount();
        ApplyCommonSimulationUniforms(0.016f);
        m_simulationShader.SetInts("_CellShift", cellShift.x, cellShift.y);

        m_simulationShader.SetTexture(m_kernelShift, "_VelocityRead", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelShift, "_VelocityWrite", m_velocityWrite);
        m_simulationShader.SetTexture(m_kernelShift, "_DensityRead", m_densityRead);
        m_simulationShader.SetTexture(m_kernelShift, "_DensityWrite", m_densityWrite);
        m_simulationShader.SetTexture(m_kernelShift, "_PressureRead", m_pressureRead);
        m_simulationShader.SetTexture(m_kernelShift, "_PressureWrite", m_pressureWrite);
        m_simulationShader.Dispatch(m_kernelShift, groups, groups, 1);

        SwapTextures(ref m_velocityRead, ref m_velocityWrite);
        SwapTextures(ref m_densityRead, ref m_densityWrite);
        SwapTextures(ref m_pressureRead, ref m_pressureWrite);
    }

    /// <summary>
    /// シミュレーション範囲内にあるインタラクターを収集してバッファへ書き込みます。
    /// </summary>
    /// <param name="deltaTime">フレーム経過時間（秒）。</param>
    /// <returns>有効なインタラクター数。</returns>
    private int CollectInteractorData(float deltaTime)
    {
        Bounds fogBounds = m_meshRenderer.bounds;
        float fogMinY = fogBounds.min.y;
        float fogMaxY = fogBounds.max.y;

        float margin = m_stirEdgeSoftness * 2.5f + 2.5f;
        float simMinX = m_simOriginXZ.x - margin;
        float simMaxX = m_simOriginXZ.x + m_simulationAreaSize + margin;
        float simMinZ = m_simOriginXZ.y - margin;
        float simMaxZ = m_simOriginXZ.y + m_simulationAreaSize + margin;

        int activeCount = 0;

        for (int i = 0; i < m_registeredInteractors.Count; i++)
        {
            GroundFogInteractor interactor = m_registeredInteractors[i];
            if (interactor == null || !interactor.isActiveAndEnabled)
            {
                continue;
            }

            // 移動速度およびジャンプ離陸・着地を毎フレーム更新
            interactor.UpdateMotion(deltaTime, fogMinY, fogMaxY, this);

            if (activeCount >= MAX_INTERACTOR_COUNT)
            {
                continue;
            }

            interactor.GetSimulationShape(
                out Vector2 centerXZ,
                out Vector2 halfExtents,
                out Vector2 rightAxisXZ,
                out GroundFogShapeType shapeType,
                out float minY,
                out float maxY);

            // 霧の高さとの浸かり具合を算出（完全に上空や地下ならスキップ）
            float submersion = interactor.CalculateSubmersion(minY, maxY, fogMinY, fogMaxY);
            if (submersion <= 0.001f)
            {
                continue;
            }

            // シミュレーションXZ範囲外ならスキップ
            float maxExtent = Mathf.Max(halfExtents.x, halfExtents.y);
            if (centerXZ.x + maxExtent < simMinX || centerXZ.x - maxExtent > simMaxX ||
                centerXZ.y + maxExtent < simMinZ || centerXZ.y - maxExtent > simMaxZ)
            {
                continue;
            }

            bool canStir = interactor.CanStirFog();
            bool canBlock = interactor.CanBlockFog(submersion);

            m_interactorArray[activeCount] = new FogInteractorData
            {
                positionXZ = centerXZ,
                prevPositionXZ = interactor.PreviousPositionXZ,
                velocityXZ = canStir ? interactor.CurrentVelocityXZ : Vector2.zero,
                halfExtents = halfExtents,
                rightAxisXZ = rightAxisXZ,
                stirStrength = canStir ? interactor.StirStrength : 0.0f,
                obstacleMask = canBlock ? 1.0f : 0.0f,
                speedFactor = canStir ? interactor.CurrentSpeedFactor : 0.0f,
                submersion = submersion,
                shapeType = (int)shapeType,
                pushOutStrength = canStir ? interactor.PushOutStrength : 0.0f
            };

            activeCount++;
        }

        if (activeCount > 0)
        {
            m_interactorBuffer.SetData(m_interactorArray, 0, 0, activeCount);
        }

        return activeCount;
    }

    /// <summary>
    /// 溜まっている吹き飛ばしイベントをバッファへ転送してリセットします。
    /// </summary>
    /// <returns>今回処理する吹き飛ばしイベント数。</returns>
    private int UploadBlastData()
    {
        int count = m_pendingBlastCount;
        if (count > 0)
        {
            m_blastBuffer.SetData(m_blastArray, 0, 0, count);
            m_pendingBlastCount = 0;
        }

        return count;
    }

    /// <summary>
    /// Compute Shader の共通ユニフォーム変数をまとめて設定します。
    /// </summary>
    private void ApplyCommonSimulationUniforms(float deltaTime)
    {
        m_simulationShader.SetInt("_Resolution", m_simulationResolution);
        m_simulationShader.SetFloat("_DeltaTime", deltaTime);
        m_simulationShader.SetFloat("_SimTime", m_simulationTime);
        m_simulationShader.SetFloat("_CellSize", m_cellSize);
        m_simulationShader.SetVector("_SimOrigin", new Vector4(m_simOriginXZ.x, m_simOriginXZ.y, 0.0f, 0.0f));
        m_simulationShader.SetFloat("_VelocityDissipation", m_velocityDissipation);
        m_simulationShader.SetFloat("_DensityRecoveryRate", m_densityRecoveryRate);
        m_simulationShader.SetFloat("_DensityDiffusion", m_densityDiffusion);
        m_simulationShader.SetFloat("_VorticityStrength", m_vorticityStrength);
        m_simulationShader.SetVector("_AmbientWind", new Vector4(m_ambientWind.x, m_ambientWind.y, 0.0f, 0.0f));
        m_simulationShader.SetFloat("_AmbientTurbulenceScale", m_ambientTurbulenceScale);
        m_simulationShader.SetFloat("_AmbientTurbulenceStrength", m_ambientTurbulenceStrength);
        m_simulationShader.SetFloat("_AmbientDensityScale", m_ambientDensityScale);
        m_simulationShader.SetFloat("_AmbientDensityContrast", m_ambientDensityContrast);
        m_simulationShader.SetFloat("_StirSoftness", m_stirEdgeSoftness);
    }

    /// <summary>
    /// 2D流体シミュレーションの各パスを順番に実行します。
    /// </summary>
    /// <param name="deltaTime">計算用デルタタイム（秒）。</param>
    /// <param name="interactorCount">インタラクター数。</param>
    /// <param name="blastCount">吹き飛ばしイベント数。</param>
    private void ExecuteFluidSimulation(float deltaTime, int interactorCount, int blastCount)
    {
        int groups = GetDispatchGroupCount();

        ApplyCommonSimulationUniforms(deltaTime);
        m_simulationShader.SetInt("_InteractorCount", interactorCount);
        m_simulationShader.SetInt("_BlastCount", blastCount);

        // パス1：遮蔽マスク生成・かき分け外力・吹き飛ばし・静止時カール対流の適用
        m_simulationShader.SetBuffer(m_kernelForces, "_Interactors", m_interactorBuffer);
        m_simulationShader.SetBuffer(m_kernelForces, "_Blasts", m_blastBuffer);
        m_simulationShader.SetTexture(m_kernelForces, "_VelocityRead", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelForces, "_VelocityWrite", m_velocityWrite);
        m_simulationShader.SetTexture(m_kernelForces, "_DensityRead", m_densityRead);
        m_simulationShader.SetTexture(m_kernelForces, "_DensityWrite", m_densityWrite);
        m_simulationShader.SetTexture(m_kernelForces, "_ObstacleWrite", m_obstacleTex);
        m_simulationShader.Dispatch(m_kernelForces, groups, groups, 1);

        SwapTextures(ref m_velocityRead, ref m_velocityWrite);
        SwapTextures(ref m_densityRead, ref m_densityWrite);

        // パス2：渦度閉じ込め（かき分け時の渦を維持）
        if (m_vorticityStrength > 0.001f)
        {
            m_simulationShader.SetTexture(m_kernelVorticity, "_VelocityRead", m_velocityRead);
            m_simulationShader.SetTexture(m_kernelVorticity, "_ObstacleRead", m_obstacleTex);
            m_simulationShader.SetTexture(m_kernelVorticity, "_VorticityWrite", m_vorticityTex);
            m_simulationShader.Dispatch(m_kernelVorticity, groups, groups, 1);

            m_simulationShader.SetTexture(m_kernelApplyVorticity, "_VelocityRead", m_velocityRead);
            m_simulationShader.SetTexture(m_kernelApplyVorticity, "_VorticityRead", m_vorticityTex);
            m_simulationShader.SetTexture(m_kernelApplyVorticity, "_ObstacleRead", m_obstacleTex);
            m_simulationShader.SetTexture(m_kernelApplyVorticity, "_VelocityWrite", m_velocityWrite);
            m_simulationShader.Dispatch(m_kernelApplyVorticity, groups, groups, 1);

            SwapTextures(ref m_velocityRead, ref m_velocityWrite);
        }

        // パス3：速度場の移流と減衰
        m_simulationShader.SetTexture(m_kernelAdvectVel, "_VelocityRead", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelAdvectVel, "_ObstacleRead", m_obstacleTex);
        m_simulationShader.SetTexture(m_kernelAdvectVel, "_VelocityWrite", m_velocityWrite);
        m_simulationShader.Dispatch(m_kernelAdvectVel, groups, groups, 1);

        SwapTextures(ref m_velocityRead, ref m_velocityWrite);

        // パス4：発散の計算（遮蔽物境界条件を考慮）
        m_simulationShader.SetTexture(m_kernelDivergence, "_VelocityRead", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelDivergence, "_ObstacleRead", m_obstacleTex);
        m_simulationShader.SetTexture(m_kernelDivergence, "_DivergenceWrite", m_divergenceTex);
        m_simulationShader.Dispatch(m_kernelDivergence, groups, groups, 1);

        // パス5：ヤコビ反復による圧力計算
        for (int i = 0; i < m_pressureIterations; i++)
        {
            m_simulationShader.SetTexture(m_kernelPressure, "_PressureRead", m_pressureRead);
            m_simulationShader.SetTexture(m_kernelPressure, "_DivergenceRead", m_divergenceTex);
            m_simulationShader.SetTexture(m_kernelPressure, "_ObstacleRead", m_obstacleTex);
            m_simulationShader.SetTexture(m_kernelPressure, "_PressureWrite", m_pressureWrite);
            m_simulationShader.Dispatch(m_kernelPressure, groups, groups, 1);

            SwapTextures(ref m_pressureRead, ref m_pressureWrite);
        }

        // パス6：圧力勾配を減算して非圧縮性速度場を得る
        m_simulationShader.SetTexture(m_kernelSubtractGrad, "_VelocityRead", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelSubtractGrad, "_PressureRead", m_pressureRead);
        m_simulationShader.SetTexture(m_kernelSubtractGrad, "_ObstacleRead", m_obstacleTex);
        m_simulationShader.SetTexture(m_kernelSubtractGrad, "_VelocityWrite", m_velocityWrite);
        m_simulationShader.Dispatch(m_kernelSubtractGrad, groups, groups, 1);

        SwapTextures(ref m_velocityRead, ref m_velocityWrite);

        // パス7：霧密度の移流・微小拡散・空間濃淡への自然復元
        m_simulationShader.SetTexture(m_kernelAdvectDensity, "_VelocityRead", m_velocityRead);
        m_simulationShader.SetTexture(m_kernelAdvectDensity, "_DensityRead", m_densityRead);
        m_simulationShader.SetTexture(m_kernelAdvectDensity, "_ObstacleRead", m_obstacleTex);
        m_simulationShader.SetTexture(m_kernelAdvectDensity, "_DensityWrite", m_densityWrite);
        m_simulationShader.Dispatch(m_kernelAdvectDensity, groups, groups, 1);

        SwapTextures(ref m_densityRead, ref m_densityWrite);
    }

    /// <summary>
    /// 描画用マテリアルプロパティブロックへ最新テクスチャと座標・空間ムラ情報を渡します。
    /// </summary>
    private void UpdateMaterialProperties()
    {
        if (m_meshRenderer == null)
        {
            return;
        }

        Bounds fogBounds = m_meshRenderer.bounds;

        m_meshRenderer.GetPropertyBlock(m_propertyBlock);
        m_propertyBlock.SetTexture(PROP_FOG_DENSITY_TEX, m_densityRead);
        m_propertyBlock.SetTexture(PROP_FOG_VELOCITY_TEX, m_velocityRead);
        m_propertyBlock.SetTexture(PROP_FOG_OBSTACLE_TEX, m_obstacleTex);
        m_propertyBlock.SetVector(PROP_SIM_ORIGIN, new Vector4(m_simOriginXZ.x, m_simOriginXZ.y, 0.0f, 0.0f));
        m_propertyBlock.SetFloat(PROP_SIM_SIZE, m_simulationAreaSize);
        m_propertyBlock.SetFloat(PROP_SIM_TIME, m_simulationTime);
        m_propertyBlock.SetVector(PROP_AMBIENT_WIND, new Vector4(m_ambientWind.x, m_ambientWind.y, 0.0f, 0.0f));
        m_propertyBlock.SetFloat(PROP_AMBIENT_DENSITY_SCALE, m_ambientDensityScale);
        m_propertyBlock.SetFloat(PROP_AMBIENT_DENSITY_CONTRAST, m_ambientDensityContrast);
        m_propertyBlock.SetVector(PROP_FOG_BOUNDS_MIN, fogBounds.min);
        m_propertyBlock.SetVector(PROP_FOG_BOUNDS_MAX, fogBounds.max);
        m_meshRenderer.SetPropertyBlock(m_propertyBlock);
    }

    /// <summary>
    /// シミュレーション用 RenderTexture を生成します。
    /// </summary>
    private RenderTexture CreateSimulationTexture(GraphicsFormat format)
    {
        RenderTextureDescriptor desc = new RenderTextureDescriptor(
            m_simulationResolution,
            m_simulationResolution,
            format,
            0);

        desc.enableRandomWrite = true;
        desc.msaaSamples = 1;
        desc.useMipMap = false;

        RenderTexture rt = new RenderTexture(desc);
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.Create();
        return rt;
    }

    /// <summary>
    /// 追従対象（未設定時は自身）のXZ中心座標を取得します。
    /// </summary>
    private Vector2 GetTargetCenterXZ()
    {
        Vector3 pos = m_followTarget != null ? m_followTarget.position : transform.position;
        return new Vector2(pos.x, pos.z);
    }

    /// <summary>
    /// 中心座標からスナップされたグリッド左下セル座標を算出します。
    /// </summary>
    private Vector2Int CalculateGridCoord(Vector2 centerXZ)
    {
        float halfSize = m_simulationAreaSize * 0.5f;
        int gridX = Mathf.FloorToInt((centerXZ.x - halfSize) / m_cellSize);
        int gridZ = Mathf.FloorToInt((centerXZ.y - halfSize) / m_cellSize);
        return new Vector2Int(gridX, gridZ);
    }

    /// <summary>
    /// グリッドセル座標からワールド空間のシミュレーション原点を算出します。
    /// </summary>
    private Vector2 CalculateOriginFromGridCoord(Vector2Int gridCoord)
    {
        return new Vector2(gridCoord.x * m_cellSize, gridCoord.y * m_cellSize);
    }

    /// <summary>
    /// Compute Shader のディスパッチグループ数を取得します。
    /// </summary>
    private int GetDispatchGroupCount()
    {
        return Mathf.CeilToInt(m_simulationResolution / (float)THREAD_GROUP_SIZE);
    }

    /// <summary>
    /// 2つの RenderTexture 参照を入れ替えます。
    /// </summary>
    private void SwapTextures(ref RenderTexture a, ref RenderTexture b)
    {
        RenderTexture temp = a;
        a = b;
        b = temp;
    }

    /// <summary>
    /// 確保した全ての GPU リソースを解放します。
    /// </summary>
    private void ReleaseResources()
    {
        ReleaseRenderTexture(ref m_velocityRead);
        ReleaseRenderTexture(ref m_velocityWrite);
        ReleaseRenderTexture(ref m_densityRead);
        ReleaseRenderTexture(ref m_densityWrite);
        ReleaseRenderTexture(ref m_divergenceTex);
        ReleaseRenderTexture(ref m_pressureRead);
        ReleaseRenderTexture(ref m_pressureWrite);
        ReleaseRenderTexture(ref m_vorticityTex);
        ReleaseRenderTexture(ref m_obstacleTex);

        if (m_interactorBuffer != null)
        {
            m_interactorBuffer.Release();
            m_interactorBuffer = null;
        }

        if (m_blastBuffer != null)
        {
            m_blastBuffer.Release();
            m_blastBuffer = null;
        }

        m_isInitialized = false;
    }

    /// <summary>
    /// 単一の RenderTexture を安全に解放します。
    /// </summary>
    private void ReleaseRenderTexture(ref RenderTexture rt)
    {
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
            rt = null;
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 霧の描画範囲（水色）
        Gizmos.color = new Color(0.2f, 0.8f, 1.0f, 0.35f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);

        // 流体シミュレーション範囲（黄色）
        Gizmos.matrix = Matrix4x4.identity;
        Gizmos.color = new Color(1.0f, 0.9f, 0.2f, 0.8f);
        Vector3 simCenter = m_followTarget != null ? m_followTarget.position : transform.position;
        simCenter.y = transform.position.y;
        Gizmos.DrawWireCube(simCenter, new Vector3(m_simulationAreaSize, transform.lossyScale.y, m_simulationAreaSize));
    }
}
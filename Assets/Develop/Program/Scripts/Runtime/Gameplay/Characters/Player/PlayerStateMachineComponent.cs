using ControllerRumbleSystem;
using System.Collections;
using UnityEngine;

/// <summary>
/// プレイヤーのステートマシンを管理します。
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerStateMachineComponent : MonoBehaviour
{
    [SerializeField, Header("攻撃通常コントローラ <- 振動テスト！！！")]
    public ControllerRumblePreset m_normalAttackControllerRumblePreset;
    [SerializeField, Header("攻撃ヒットコントローラ <- 振動テスト！！！")]
    public ControllerRumblePreset m_normalAttackHitControllerRumblePreset;
    [SerializeField, Header("Parameter Asset")]
    private PlayerStateMachineParameterAsset m_parameterAsset;

    [SerializeField, Header("レールジャンプ")]
    private PlayerRailJumpParameterAsset m_railJumpParameterAsset;

    // 既存のシーンで保存された設定を、アセット未設定時の互換値として保持します。
    [SerializeField, HideInInspector]
    private PlayerRailJumpParameters m_railJumpParameters = new PlayerRailJumpParameters();

    private System.Action m_pendingRailStateChange;
    private float m_nextRailTransferTime;

    /// <summary>レールジャンプ専用の調整値を取得します。</summary>
    public PlayerRailJumpParameters RailJumpParameters =>
        m_railJumpParameterAsset != null ? m_railJumpParameterAsset.Parameters :
            m_railJumpParameters ?? (m_railJumpParameters = new PlayerRailJumpParameters());

    /// <summary>ステージ2のレール飛び移り設定を取得します。</summary>
    public PlayerRailTransferParameters RailTransferParameters =>
        m_railJumpParameterAsset != null ? m_railJumpParameterAsset.TransferParameters : null;

    /// <summary>レール関連の状態変更を、次の物理更新の先頭で実行します。</summary>
    /// <typeparam name="TState">切り替え先の状態。</typeparam>
    /// <param name="args">状態の生成に渡す引数。</param>
    public void RequestRailStateChange<TState>(params object[] args)
        where TState : StateBase<PlayerStateMachineComponent>
    {
        if (!m_isInitialized || m_pendingRailStateChange != null) return;
        StateBase<PlayerStateMachineComponent> sourceState = m_stateMachine.GetNowState();
        m_pendingRailStateChange = () =>
        {
            // 被弾などで状態が変わっていた場合、古いジャンプや着地の予約を破棄します。
            if (m_stateMachine.GetNowState() != sourceState) return;
            // 入力予約後の衝突で滑走が終わっていたら、追加のジャンプ初速を与えません。
            if (typeof(TState) == typeof(PlayerRailJumpingState) && !m_splineGrindController.IsGrinding) return;
            m_stateMachine.ChangeState<TState>(args);
            m_stateMachine.Update(0.0f);
        };
    }

    // ============================================================
    // 参照
    // ============================================================
    private PlayerStatusProvider m_statusProvider;
    // プレイヤー入力
    private PlayerInputReader m_inputReader;

    // プレイヤー監視機能
    private PlayerMonitor m_monitor;

    // プレイヤー移動機能
    private PlayerMotor m_motor;

    // プレイヤーアニメーション表示機能
    private PlayerAnimationPresenter m_animationPresenter;

    // プレイヤー攻撃機能
    private PlayerAttackController m_attackController;

    // スプライングラインド機能
    private SplineGrindController m_splineGrindController;

    // ParameterModel上の共有データ。UIがなくても更新します。
    private VGaugePlaceModel m_vGaugePlaceModel;
    private SpeedPlaceModel m_speedPlaceModel;

    /// <summary>Vゲージの値を管理するモデルを取得します。</summary>
    public VGaugePlaceModel VGaugePlaceModel => m_vGaugePlaceModel;

    /// <summary>Current boost rank based on charge or remaining gauge.</summary>
    public PlayerBoostRank CurrentBoostRank =>
        m_vGaugePlaceModel != null ? m_vGaugePlaceModel.CurrentBoostRank : PlayerBoostRank.NONE;

    /// <summary>毎フレーム更新する速度モデルを取得します。</summary>
    public SpeedPlaceModel SpeedPlaceModel => m_speedPlaceModel;

    public PlayerStatusProvider StatusProvider => m_statusProvider;

    // プレイヤーカメラ機能
    private PlayerCamera m_playerCamera;

    // 見た目のモデルオブジェクト
    // （トップ階層とは独立して見た目の向きだけを制御したい場合に使用）
    private Transform m_modelTransform;

    // 通常移動パラメータ
    private PlayerMovementParameterAsset
        m_movementParameterAsset;

    // Vブースト移動パラメータ
    private PlayerVBoostMovementParameterAsset
        m_vBoostMovementParameterAsset;

    // ブーストチャージパラメータ
    private PlayerBoostChargingParameterAsset
        m_boostChargingParameterAsset;

    // プレイヤー用ステートマシン
    private StateMachine<PlayerStateMachineComponent>
        m_stateMachine;

    // プレイヤーのHP
    private Health m_health;

    // プレイヤー死亡通知イベント
    private PlayerDiedEvent m_playerDiedEvent;

    // 同一死亡中のイベント多重発火を防止する
    private bool m_hasRaisedPlayerDiedEvent;

    // 初期化されているか
    private bool m_isInitialized;

    // GameObject / Componentの破棄処理中か
    private bool m_isDestroying;

    private EffectEmitter m_effectEmitter;

    // Playerのシーケンス音声を再生・停止するController
    private AnimationAudioSequentialController
        m_audioSequentialController;

    // PlayerAudioActionIDとAudioSequentialAssetの対応表
    private PlayerAudioSequentialTableAsset
        m_audioSequentialTableAsset;

    // --------------------------------------------------------
    // Attack Hit Audio
    // --------------------------------------------------------

    // 多段攻撃でヒットSEが過密にならないよう制限する最小再生間隔
    [SerializeField, Header("Attack Hit Audio"), Min(0.0f)]
    [Tooltip(
        "HIT_ACTIVEのOneShotを再生できる最小間隔[秒]。"
        + "0で命中通知ごとに再生します。")]
    private float m_attackHitAudioInterval = 0.05f;

    // 最後にHIT_ACTIVEを再生した時刻
    private float m_lastAttackHitAudioTime =
        float.NegativeInfinity;

    /// <summary>
    /// エフェクト発生機能を取得します。
    /// </summary>
    public EffectEmitter EffectEmitter =>
        m_effectEmitter;

    /// <summary>
    /// Player用のシーケンス音声Controllerを取得します。
    /// 各StateはOwner経由でこのControllerへアクセスできます。
    /// </summary>
    public AnimationAudioSequentialController
        AudioSequentialController =>
            m_audioSequentialController;

    /// <summary>
    /// Player用のシーケンス音声対応表を取得します。
    /// </summary>
    public PlayerAudioSequentialTableAsset
        AudioSequentialTableAsset =>
            m_audioSequentialTableAsset;

    /// <summary>
    /// ActionIDに対応するシーケンス音声データを取得します。
    /// </summary>
    /// <param name="actionID">Playerの行動ID。</param>
    /// <param name="audioSequentialAsset">
    /// 対応するシーケンス音声データ。
    /// </param>
    /// <returns>
    /// true：対応するデータがあります。
    /// false：対応表またはデータがありません。
    /// </returns>
    public bool TryGetAudioSequentialAsset(
        PlayerAudioActionID actionID,
        out AudioSequentialAsset audioSequentialAsset)
    {
        audioSequentialAsset = null;

        if (m_audioSequentialTableAsset == null)
        {
            return false;
        }

        return m_audioSequentialTableAsset
            .TryGetAudioSequentialAsset(
                actionID,
                out audioSequentialAsset);
    }

    /// <summary>
    /// ActionIDに対応する単発再生用音声データを取得します。
    /// </summary>
    /// <param name="actionID">Playerの行動ID。</param>
    /// <param name="audioOneShotAsset">
    /// 対応する単発再生用音声データ。
    /// </param>
    /// <returns>
    /// true：対応するデータがあります。
    /// false：対応表またはデータがありません。
    /// </returns>
    public bool TryGetAudioOneShotAsset(
        PlayerAudioActionID actionID,
        out AudioOneShotAsset audioOneShotAsset)
    {
        audioOneShotAsset = null;

        if (m_audioSequentialTableAsset == null)
        {
            return false;
        }

        return m_audioSequentialTableAsset
            .TryGetAudioOneShotAsset(
                actionID,
                out audioOneShotAsset);
    }

    public Health Health => m_health;


    /// <summary>
    /// プレイヤー入力を取得します。
    /// </summary>
    public PlayerInputReader InputReader =>
        m_inputReader;

    /// <summary>
    /// プレイヤー監視機能を取得します。
    /// </summary>
    public PlayerMonitor Monitor =>
        m_monitor;

    /// <summary>
    /// プレイヤー移動機能を取得します。
    /// </summary>
    public PlayerMotor Motor =>
        m_motor;

    /// <summary>
    /// プレイヤー攻撃機能を取得します。
    /// </summary>
    public PlayerAttackController AttackController =>
        m_attackController;

    /// <summary>
    /// プレイヤーアニメーション表示機能を取得します。
    /// </summary>
    public PlayerAnimationPresenter AnimationPresenter =>
        m_animationPresenter;

    /// <summary>
    /// スプライングラインド機能を取得します。
    /// </summary>
    public SplineGrindController GrindController =>
        m_splineGrindController;


    /// <summary>
    /// プレイヤーカメラ機能を取得します。
    /// </summary>
    public PlayerCamera PlayerCamera =>
        m_playerCamera;

    /// <summary>
    /// 見た目のモデルオブジェクトを取得します。
    /// 未設定の場合はnullを返すことがあります。
    /// </summary>
    public Transform ModelTransform =>
        m_modelTransform;

    /// <summary>
    /// 通常移動パラメータを取得します。
    /// </summary>
    public PlayerMovementParameterAsset MovementParameterAsset =>
        m_movementParameterAsset;

    /// <summary>
    /// Vブースト移動パラメータを取得します。
    /// </summary>
    public PlayerVBoostMovementParameterAsset
        VBoostMovementParameterAsset =>
            m_vBoostMovementParameterAsset;

    /// <summary>
    /// ブーストチャージパラメータを取得します。
    /// </summary>
    public PlayerBoostChargingParameterAsset
        BoostChargingParameterAsset =>
            m_boostChargingParameterAsset;

    /// <summary>
    /// 初期化されているかを取得します。
    /// </summary>
    public bool IsInitialized =>
        m_isInitialized;


    // ============================================================
    // 速度表示オーバーライド
    // ============================================================

    // 速度UIへ表示する値を、実際の物理速度の代わりに上書きする値
    // （nullの場合は通常通りMotor.HorizontalSpeedを表示する）
    // 例：攻撃中に物理速度が実際の状況と異なる場合でも、
    // 　　攻撃継続リソースとしての速度を見た目上は減衰表示させたい場合に使用
    // 表示上書きの値はSpeedPlaceModelで保持します。

    /// <summary>
    /// 速度UIへ表示する値を上書き設定します。
    /// PlayerAttackingStateなど、実際の物理速度とは別の値を
    /// 見た目上の速度として表示したいStateが使用します。
    /// </summary>
    /// <param name="displaySpeed">表示する速度値。</param>
    public void SetSpeedDisplayOverride(float displaySpeed)
    {
        m_speedPlaceModel.SetSpeedDisplayOverride(displaySpeed);
    }

    /// <summary>
    /// 速度UIの表示オーバーライドを解除し、
    /// 通常通り実際の物理速度を表示する状態に戻します。
    /// </summary>
    public void ClearSpeedDisplayOverride()
    {
        m_speedPlaceModel.ClearSpeedDisplayOverride();
    }


    // ============================================================
    // Vブースト関連
    // ============================================================

    // チャージ解除時点でのゲージ量（0～1）
    /// <summary>チャージ終了時の割合をモデル経由で取得・設定します。</summary>
    public float CarriedBoostGaugeRate
    {
        get => m_vGaugePlaceModel.CarriedBoostGaugeRate;
        set => m_vGaugePlaceModel.CarriedBoostGaugeRate = value;
    }

    // ------------------------------------------------------------
    // チャージ終了時のダッシュ方向
    // ------------------------------------------------------------

    // チャージ終了時にプレイヤーが向いていた方向。
    // VRunningStateのBOOST_DASH中はこの方向に固定して移動します。
    private Vector3 m_boostDashDirection;

    /// <summary>
    /// チャージ終了時に確定したVブーストダッシュ方向を取得・設定します。
    /// </summary>
    public Vector3 BoostDashDirection
    {
        get => m_boostDashDirection;
        set
        {
            Vector3 direction = value;
            direction.y = 0.0f;

            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            m_boostDashDirection =
                direction.normalized;
        }
    }

    // ------------------------------------------------------------
    // 中断・ゲージ関連
    // ------------------------------------------------------------

    // Vブースト中断時点／進行中の残りゲージ量（0～1）
    // PlayerVRunningStateが開始・参照・更新し、
    // 中断中（Idling/Jumping中）もこの本体側で消費し続けます
    /// <summary>中断中も維持するブースト残量をモデル経由で取得・設定します。</summary>
    public float SuspendedBoostGaugeRate
    {
        get => m_vGaugePlaceModel.SuspendedBoostGaugeRate;
        set => m_vGaugePlaceModel.SuspendedBoostGaugeRate = value;
    }

    // Vブーストが中断中か
    // （trueの間、移動入力・接地などの条件が揃えばVRunningへ復帰する）
    private bool m_isBoostSuspended;

    public bool IsBoostSuspended
    {
        get => m_isBoostSuspended;
        set => m_isBoostSuspended = value;
    }

    // ゲージを1秒あたりどれだけ消費するか
    // （VRunningState開始時に設定される）
    // 消費レートと残量の計算はVGaugePlaceModelが管理します。

    /// <summary>
    /// ゲージの1秒あたりの消費レートを設定します。
    /// PlayerVRunningStateがブースト開始時に呼び出します。
    /// </summary>
    public void SetBoostGaugeDepletionRate(float ratePerSecond)
    {
        m_vGaugePlaceModel.SetBoostGaugeDepletionRate(ratePerSecond);
    }


    // ============================================================
    // 初期化
    // ============================================================

    /// <summary>
    /// プレイヤー用ステートマシンを初期化します。
    /// </summary>
    public void Initialize(
        PlayerInputReader inputReader,
        PlayerMonitor monitor,
        PlayerMotor motor,
        PlayerAnimationPresenter animationPresenter,
        PlayerAttackController attackController,
        SplineGrindController splineGrindController,
        PlayerMovementParameterAsset movementParameterAsset,
        PlayerVBoostMovementParameterAsset
            vBoostMovementParameterAsset,
        PlayerBoostChargingParameterAsset
            boostChargingParameterAsset,
        PlayerCamera playerCamera,
        Transform modelTransform,
        VGaugePlaceModel vGaugePlaceModel,
        SpeedPlaceModel speedPlaceModel,
        PlayerStatusProvider statusProvider,
        EffectEmitter effectEmitter,
        AnimationAudioSequentialController
            audioSequentialController,
        PlayerAudioSequentialTableAsset
            audioSequentialTableAsset,
        Health health,
        PlayerDiedEvent playerDiedEvent)
    {
        ApplyParameterAsset();

        if (inputReader == null ||
            monitor == null ||
            motor == null ||
            animationPresenter == null ||
            attackController == null ||
            splineGrindController == null ||
            movementParameterAsset == null ||
            vBoostMovementParameterAsset == null ||
            boostChargingParameterAsset == null ||
            vGaugePlaceModel == null ||
            speedPlaceModel == null ||
            statusProvider == null ||
            health == null)
        {
            Debug.LogError(
                $"[{nameof(PlayerStateMachineComponent)}] " +
                "初期化に必要な参照が不足しています。",
                this);

            m_isInitialized = false;
            return;
        }

        if (playerCamera == null)
        {
            Debug.LogWarning(
                $"[{nameof(PlayerStateMachineComponent)}] " +
                $"{nameof(PlayerCamera)}が設定されていません。" +
                "チャージ中のカメラ演出は行われません。",
                this);
        }

        if (modelTransform == null)
        {
            Debug.LogWarning(
                $"[{nameof(PlayerStateMachineComponent)}] " +
                $"{nameof(ModelTransform)}が設定されていません。" +
                "モデルの向きを個別制御する演出は行われません。",
                this);
        }

        if (audioSequentialController == null)
        {
            Debug.LogWarning(
                $"[{nameof(PlayerStateMachineComponent)}] " +
                $"{nameof(AnimationAudioSequentialController)}" +
                "が設定されていません。" +
                "Stateからシーケンス音声を再生できません。",
                this);
        }

        if (audioSequentialTableAsset == null)
        {
            Debug.LogWarning(
                $"[{nameof(PlayerStateMachineComponent)}] " +
                $"{nameof(PlayerAudioSequentialTableAsset)}" +
                "が設定されていません。" +
                "ActionIDから音声データを取得できません。",
                this);
        }

        if (playerDiedEvent == null)
        {
            Debug.LogWarning(
                $"[{nameof(PlayerStateMachineComponent)}] " +
                $"{nameof(PlayerDiedEvent)}が設定されていません。" +
                "HP0かつダウン状態になっても死亡通知は発火しません。",
                this);
        }

        // 再初期化時に旧イベント購読を残さない
        UnsubscribeAttackHitAudio();
        UnsubscribeHealthEvents();

        m_stateMachine?.Dispose();

        m_inputReader = inputReader;
        m_monitor = monitor;
        m_motor = motor;
        m_animationPresenter =
            animationPresenter;

        m_attackController =
            attackController;

        m_splineGrindController =
            splineGrindController;

        m_movementParameterAsset =
            movementParameterAsset;

        m_vBoostMovementParameterAsset =
            vBoostMovementParameterAsset;

        m_boostChargingParameterAsset =
            boostChargingParameterAsset;

        m_playerCamera = playerCamera;
        m_modelTransform = modelTransform;
        m_vGaugePlaceModel = vGaugePlaceModel;
        m_vGaugePlaceModel.ConfigureBoostRanks(boostChargingParameterAsset);
        m_speedPlaceModel = speedPlaceModel;
        m_vGaugePlaceModel.ResetGauge();
        m_speedPlaceModel.ResetSpeed();
        m_effectEmitter = effectEmitter;
        m_statusProvider = statusProvider;
        m_audioSequentialController =
            audioSequentialController;
        m_audioSequentialTableAsset =
            audioSequentialTableAsset;

        m_health = health;
        m_playerDiedEvent = playerDiedEvent;
        m_hasRaisedPlayerDiedEvent = false;

        SubscribeAttackHitAudio();
        SubscribeHealthEvents();

        m_stateMachine =
            new StateMachine<PlayerStateMachineComponent>(
                this);

        m_isInitialized = true;

        m_stateMachine.ChangeState<PlayerIdlingState>();
    }


    // ============================================================
    // State
    // ============================================================

    /// <summary>
    /// 現在のステートが指定された型か確認します。
    /// </summary>
    public bool IsCurrentState<TState>()
        where TState :
            StateBase<PlayerStateMachineComponent>
    {
        if (!m_isInitialized)
        {
            return false;
        }

        return m_stateMachine.IsCurrentState<TState>();
    }


    // ============================================================
    // 更新
    // ============================================================

    /// <summary>
    /// ステートマシンを更新します。
    /// </summary>
    private void Update()
    {
        if (!m_isInitialized)
        {
            return;
        }

        m_stateMachine.Update(Time.deltaTime);
    }

    /// <summary>
    /// 物理状態とステートを更新します。
    /// </summary>
    private void FixedUpdate()
    {
        if (!m_isInitialized)
        {
            return;
        }

        m_monitor.Refresh();

        // 滑走を進める前に押下を消費し、この物理更新内で発射します。
        // Updateでの予約待ち中に終端へ到達して入力が失われることを防ぎます。
        if (m_pendingRailStateChange == null &&
            m_stateMachine.IsCurrentState<PlayerGrindingState>() &&
            m_splineGrindController.IsGrinding && m_inputReader.ConsumeJumpPress())
        {
            PlayerGrindingState grindingState = m_stateMachine.GetNowState() as PlayerGrindingState;
            grindingState?.CancelChargeForRailJump();
            Vector2 moveInput = m_inputReader.MoveInput;
            PlayerRailTransferParameters transfer = RailTransferParameters;
            SplineRailInfo sourceRail = m_splineGrindController.CurrentRail;
            bool hasLateralInput = transfer != null &&
                Mathf.Abs(moveInput.x) >= transfer.HorizontalInputThreshold;
            if (hasLateralInput && sourceRail != null &&
                Time.time >= m_nextRailTransferTime &&
                PlayerRailTransferChecker.TryFind(m_splineGrindController, transfer, moveInput.x,
                    out SplineRailInfo targetRail, out float targetT, out int targetDirection) &&
                PlayerRailTransferPathChecker.IsClear(m_splineGrindController,
                    targetRail, targetT, targetDirection, transfer))
            {
                m_nextRailTransferTime = Time.time + transfer.Cooldown;
                RequestRailStateChange<PlayerRailTransferState>(
                    targetRail, targetT, targetDirection, transfer);
            }
            else
            {
                // 横入力で候補がない、または経路が塞がれている場合は従来の方向指定ジャンプ。
                // 前後・ニュートラル入力ではレール追従ジャンプを維持する。
                RequestRailStateChange<PlayerRailJumpingState>(
                    hasLateralInput ? moveInput : Vector2.zero);
            }
        }

        System.Action railStateChange = m_pendingRailStateChange;
        m_pendingRailStateChange = null;
        railStateChange?.Invoke();
        m_stateMachine.FixedUpdate();

        // Vブースト中（中断中を含む）は、
        // 現在のStateに関係なく常にゲージを消費する
        UpdateSuspendableBoostGauge();
    }

    /// <summary>
    /// 物理更新とState更新の後に、毎フレーム速度をモデルへ保存して表示します。
    /// </summary>
    private void LateUpdate()
    {
        if (!m_isInitialized)
        {
            return;
        }

        m_speedPlaceModel.UpdateSpeed(m_motor.HorizontalSpeed);
    }

    /// <summary>
    /// Vブースト中（VRunningState中・中断中の両方）の
    /// モデルのゲージ消費をStateに関係なく行います。表示はLateUpdateで反映します。
    /// </summary>
    private void UpdateSuspendableBoostGauge()
    {
        bool isConsumingGauge =
            IsCurrentState<PlayerVRunningState>() ||
            IsCurrentState<PlayerBoostDashingState>() ||
            m_isBoostSuspended;

        if (!isConsumingGauge)
        {
            return;
        }

        m_vGaugePlaceModel.ConsumeBoostGauge(Time.fixedDeltaTime);

        // 中断中にゲージを使い切った場合は、
        // PlayerVRunningStateへ戻らないため、この場でVブースト音を終了します。
        if (SuspendedBoostGaugeRate <= 0.0f &&
            m_isBoostSuspended)
        {
            PlayerAudioActionUtility.StopSequential(
                this,
                PlayerAudioActionID.V_RUNNING);

            m_isBoostSuspended = false;
        }
    }


    // ============================================================
    // Player Death
    // ============================================================

    /// <summary>
    /// Playerがダウン状態へ入ったことを通知します。
    /// HPが0の場合のみ死亡イベントを発火します。
    /// </summary>
    public void NotifyDownStateEntered()
    {
        TryRaisePlayerDiedEvent();
    }

    /// <summary>
    /// Healthのイベントを購読します。
    /// </summary>
    private void SubscribeHealthEvents()
    {
        if (m_health == null)
        {
            return;
        }

        m_health.Died -=
            HandleHealthDied;

        m_health.Died +=
            HandleHealthDied;

        m_health.HealthChanged -=
            HandleHealthChanged;

        m_health.HealthChanged +=
            HandleHealthChanged;
    }

    /// <summary>
    /// Healthのイベント購読を解除します。
    /// </summary>
    private void UnsubscribeHealthEvents()
    {
        if (m_health == null)
        {
            return;
        }

        m_health.Died -=
            HandleHealthDied;

        m_health.HealthChanged -=
            HandleHealthChanged;
    }

    /// <summary>
    /// HPが0になった際に、ダウン状態なら死亡イベントを発火します。
    /// </summary>
    private void HandleHealthDied()
    {
        TryRaisePlayerDiedEvent();
    }

    /// <summary>
    /// HP回復後に死亡イベントの発火済み状態を解除します。
    /// </summary>
    /// <param name="currentHealth">現在のHP。</param>
    /// <param name="maxHealth">最大HP。</param>
    private void HandleHealthChanged(
        int currentHealth,
        int maxHealth)
    {
        if (currentHealth > 0)
        {
            m_hasRaisedPlayerDiedEvent = false;
        }
    }

    /// <summary>
    /// HP0かつPlayerHitState中の場合のみ死亡イベントを発火します。
    /// </summary>
    private void TryRaisePlayerDiedEvent()
    {
        if (m_hasRaisedPlayerDiedEvent ||
            m_health == null ||
            !m_health.IsDead ||
            m_stateMachine == null ||
            !m_stateMachine.IsCurrentState<PlayerHitState>())
        {
            return;
        }

        if (m_playerDiedEvent == null)
        {
            return;
        }

        m_hasRaisedPlayerDiedEvent = true;
        m_playerDiedEvent.Raise();
    }


    // ============================================================
    // Attack Hit Audio
    // ============================================================

    /// <summary>
    /// PlayerAttackControllerの命中通知を購読します。
    /// </summary>
    private void SubscribeAttackHitAudio()
    {
        if (m_attackController == null)
        {
            return;
        }

        m_attackController.ContinuousAttackHit -=
            HandleContinuousAttackHitAudio;

        m_attackController.ContinuousAttackHit +=
            HandleContinuousAttackHitAudio;

        m_lastAttackHitAudioTime =
            float.NegativeInfinity;
    }

    /// <summary>
    /// PlayerAttackControllerの命中通知購読を解除します。
    /// </summary>
    private void UnsubscribeAttackHitAudio()
    {
        if (m_attackController == null)
        {
            return;
        }

        m_attackController.ContinuousAttackHit -=
            HandleContinuousAttackHitAudio;
    }

    /// <summary>
    /// Player自身の攻撃でダメージが成立した時に、
    /// HIT_ACTIVEのOneShotを再生します。
    /// </summary>
    /// <param name="target">
    /// ダメージを与えた対象。
    /// </param>
    private void HandleContinuousAttackHitAudio(
        IDamageable target)
    {
        if (target == null ||
            m_audioSequentialController == null ||
            m_audioSequentialTableAsset == null)
        {
            return;
        }

        float currentTime =
            Time.time;

        // 多段攻撃は高頻度で命中通知されるため、
        // OneShotが過密にならないよう最小再生間隔を設けます。
        if (m_attackHitAudioInterval > 0.0f &&
            currentTime -
            m_lastAttackHitAudioTime <
            m_attackHitAudioInterval)
        {
            return;
        }

        bool hasPlayed =
            PlayerAudioActionUtility.PlayOneShot(
                this,
                PlayerAudioActionID.HIT_ACTIVE);

        if (!hasPlayed)
        {
            return;
        }

        m_lastAttackHitAudioTime =
            currentTime;
    }


    // ============================================================
    // 破棄
    // ============================================================

    /// <summary>
    /// ステートマシンを破棄します。
    /// </summary>
    private void OnDestroy()
    {
        /*
         * Dispose()では現在StateのOnExitState()が呼ばれるため、
         * 先に破棄中フラグを立ててゲームプレイ用の終了処理を抑止します。
         */
        m_isDestroying = true;
        m_isInitialized = false;

        UnsubscribeAttackHitAudio();
        UnsubscribeHealthEvents();

        m_stateMachine?.Dispose();

        m_pendingRailStateChange = null;
        m_stateMachine = null;
    }
    [SerializeField, Header("被弾ノックバック"), Min(0.0f)]
    private float m_knockbackSpeed = 12.0f;
    [SerializeField, Min(0.0f), Tooltip("全攻撃共通のノックバック倍率。攻撃固有の倍率と乗算します。")]
    private float m_knockbackRate = 1.0f;
    [SerializeField, Tooltip("攻撃別設定が渡されなかった場合の設定。未設定なら従来の速度・時間を使用します。")]
    private PlayerKnockbackProfile m_defaultKnockbackProfile;
    [SerializeField, Min(0.0f)]
    private float m_knockbackLiftSpeed = 5.0f;
    [SerializeField, Min(0.01f)]
    private float m_knockbackDuration = 0.8f;
    [SerializeField, Min(0.0f)]
    private float m_hitRecoveryDuration = 0.2f;
    [SerializeField, Tooltip("被弾状態終了後の無敵時間設定。")]
    private PlayerInvincibilityParameterAsset m_invincibilityParameterAsset;
    [SerializeField, Tooltip("吹き飛びを終了させる地形・壁のレイヤー")]
    private LayerMask m_hitEnvironmentLayerMask = ~0;

    private Coroutine m_postHitInvincibilityCoroutine;
    private bool m_isPostHitInvincible;

    /// <summary>被弾中の無敵状態を取得します。</summary>
    public bool IsHitReacting { get; private set; }

    /// <summary>被弾ステートが正常終了したときに通知します。</summary>
    public event System.Action HitReactionEnded;

    /// <summary>
    /// 被弾State中か、被弾Stateへの遷移直後かを取得します。
    /// </summary>
    /// <remarks>
    /// 無敵判定は経過時間ではなく、PlayerHitStateの有効期間に連動します。
    /// </remarks>
    public bool IsInvincible =>
        IsHitReacting ||
        m_isPostHitInvincible ||
        (m_stateMachine != null &&
         m_stateMachine.IsCurrentState<PlayerHitState>());
    /// <summary>被弾中に地形へ衝突したかを取得します。</summary>
    public bool HasHitEnvironment { get; private set; }
    /// <summary>吹き飛びの水平速度を取得します。</summary>
    public float KnockbackSpeed => Mathf.Max(0.0f, m_knockbackSpeed);
    /// <summary>吹き飛び開始時の上向き速度を取得します。</summary>
    public float KnockbackLiftSpeed => Mathf.Max(0.0f, m_knockbackLiftSpeed);
    /// <summary>吹き飛びの最大時間を取得します。</summary>
    public float KnockbackDuration => Mathf.Max(0.01f, m_knockbackDuration);
    /// <summary>吹き飛び後の復帰待機時間を取得します。</summary>
    public float HitRecoveryDuration => Mathf.Max(0.0f, m_hitRecoveryDuration);

    /// <summary>既存の遷移予約より優先して被弾状態を開始します。</summary>
    public bool TryStartHitReaction(Vector3 attackCenter)
    {
        return TryStartHitReaction(attackCenter, null);
    }

    /// <summary>弱被弾をその場で開始し、ノックバックを発生させません。</summary>
    /// <param name="attackCenter">攻撃の中心位置。</param>
    /// <returns>true: 開始した。false: 被弾中または未初期化。</returns>
    public bool TryStartStationaryHitReaction(Vector3 attackCenter)
    {
        if (!m_isInitialized || !isActiveAndEnabled || IsHitReacting) return false;
        m_pendingRailStateChange = null;
        IsHitReacting = true;
        HasHitEnvironment = false;
        m_stateMachine.ChangeState<PlayerHitState>(attackCenter, 0f, 0f, 0f, HitRecoveryDuration);
        m_stateMachine.Update(0f);
        return true;
    }

    /// <summary>攻撃別設定を使用して吹き飛び被弾を開始します。</summary>
    public bool TryStartHitReaction(Vector3 attackCenter, PlayerKnockbackProfile profile, AttackIdentifier attackIdentifier = null)
    {
        if (!m_isInitialized || !isActiveAndEnabled || IsHitReacting) return false;

        m_pendingRailStateChange = null;
        IsHitReacting = true;
        HasHitEnvironment = false;
        PlayerKnockbackProfile selectedProfile = profile != null ? profile : m_defaultKnockbackProfile;
        float rate = Mathf.Max(0.0f, m_knockbackRate);
        float horizontalSpeed = KnockbackSpeed;
        float liftSpeed = KnockbackLiftSpeed;
        float duration = KnockbackDuration;
        float recoveryDuration = HitRecoveryDuration;
        if (selectedProfile != null)
        {
            // 攻撃IDが未設定・未登録なら、既存アセットの標準設定を使用します。
            bool hasAttackSettings = selectedProfile.TryGetSettings(attackIdentifier, out PlayerAttackKnockbackSettings settings);
            rate *= hasAttackSettings ? settings.KnockbackRate : selectedProfile.KnockbackRate;
            horizontalSpeed = hasAttackSettings ? settings.HorizontalSpeed : selectedProfile.HorizontalSpeed;
            liftSpeed = hasAttackSettings ? settings.LiftSpeed : selectedProfile.LiftSpeed;
            duration = hasAttackSettings ? settings.Duration : selectedProfile.Duration;
            recoveryDuration = hasAttackSettings ? settings.RecoveryDuration : selectedProfile.RecoveryDuration;
        }

        // 被弾開始時に値を確定し、共有アセットの変更で飛行途中の設定が変わることを防ぎます。
        m_stateMachine.ChangeState<PlayerHitState>(attackCenter,
            horizontalSpeed * rate, liftSpeed * rate, duration, recoveryDuration);
        // 通常の遷移はUpdateまで保留されるため、被弾時は直ちに適用します。
        // これにより次のFixedUpdateで古い移動や攻撃が継続することを防ぎます。
        m_stateMachine.Update(0.0f);
        return true;
    }

    /// <summary>被弾状態の終了時に無敵と衝突記録を解除します。</summary>
    public void EndHitReaction()
    {
        IsHitReacting = false;
        HasHitEnvironment = false;

        /*
         * OnDestroy()からStateMachine.Dispose()された場合も
         * PlayerHitState.OnExitState()経由でここへ到達します。
         * 破棄中は通常プレイ用の被弾後無敵処理を開始しません。
         */
        if (m_isDestroying)
        {
            return;
        }

        HitReactionEnded?.Invoke();
        StartPostHitInvincibility();
    }

    /// <summary>被弾状態終了後の無敵時間を開始します。</summary>
    private void StartPostHitInvincibility()
    {
        /*
         * 非アクティブ化・無効化されたMonoBehaviourでは
         * Coroutineを開始できないため、ここでも防御します。
         */
        if (m_isDestroying
            || !isActiveAndEnabled
            || !gameObject.activeInHierarchy)
        {
            m_isPostHitInvincible = false;
            m_postHitInvincibilityCoroutine = null;

            return;
        }

        if (m_postHitInvincibilityCoroutine != null)
        {
            StopCoroutine(m_postHitInvincibilityCoroutine);
            m_postHitInvincibilityCoroutine = null;
        }

        float duration = m_invincibilityParameterAsset != null
            ? m_invincibilityParameterAsset.PostHitDuration
            : 0.0f;

        if (duration <= 0.0f)
        {
            m_isPostHitInvincible = false;
            return;
        }

        m_isPostHitInvincible = true;
        m_postHitInvincibilityCoroutine =
            StartCoroutine(WaitForPostHitInvincibility(duration));
    }

    /// <summary>指定時間の経過後、被弾後の無敵状態を解除します。</summary>
    /// <param name="duration">無敵状態を維持する秒数。</param>
    private IEnumerator WaitForPostHitInvincibility(float duration)
    {
        yield return new WaitForSeconds(duration);

        m_isPostHitInvincible = false;
        m_postHitInvincibilityCoroutine = null;
    }

    /// <summary>地形との新たな接触を被弾終了判定へ渡します。</summary>
    private void OnCollisionEnter(Collision collision)
    {
        CheckHitEnvironment(collision);
    }

    /// <summary>既に壁に触れている場合も被弾終了を検知します。</summary>
    private void OnCollisionStay(Collision collision)
    {
        CheckHitEnvironment(collision);
    }

    /// <summary>発射直後の床接触を除外し、地形・壁への衝突を記録します。</summary>
    private void CheckHitEnvironment(Collision collision)
    {
        if (!IsHitReacting || (m_hitEnvironmentLayerMask.value & (1 << collision.gameObject.layer)) == 0)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (normal.y > 0.5f && m_motor.VerticalVelocity > 0.0f) continue;
            HasHitEnvironment = true;
            return;
        }
    }
    /// <summary>Applies the assigned parameter asset.</summary>
    private void ApplyParameterAsset()
    {
        if (m_parameterAsset == null) return;
        m_railJumpParameterAsset = m_parameterAsset.RailJumpParameterAsset;
        m_knockbackSpeed = m_parameterAsset.KnockbackSpeed;
        m_knockbackRate = m_parameterAsset.KnockbackRate;
        m_defaultKnockbackProfile = m_parameterAsset.DefaultKnockbackProfile;
        m_knockbackLiftSpeed = m_parameterAsset.KnockbackLiftSpeed;
        m_knockbackDuration = m_parameterAsset.KnockbackDuration;
        m_hitRecoveryDuration = m_parameterAsset.HitRecoveryDuration;
        m_invincibilityParameterAsset = m_parameterAsset.InvincibilityParameterAsset;
        m_hitEnvironmentLayerMask = m_parameterAsset.HitEnvironmentLayerMask;
    }

}

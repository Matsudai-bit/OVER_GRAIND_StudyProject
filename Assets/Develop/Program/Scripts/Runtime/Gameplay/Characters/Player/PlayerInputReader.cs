using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// プレイヤー入力を取得して保持します。
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerInputReader : MonoBehaviour
{
    // 移動入力の有効判定に使用する閾値
    private const float MOVE_INPUT_SQR_THRESHOLD = 0.0001f;

    // Vブーストの長押し判定時間
    private const float V_BOOST_HOLD_TIME = 0.2f;

    [SerializeField, Header("Parameter Asset")]
    private PlayerInputReaderParameterAsset m_parameterAsset;

    private float m_moveInputSqrThreshold = MOVE_INPUT_SQR_THRESHOLD;
    private float m_vBoostHoldThreshold = V_BOOST_HOLD_TIME;

    // 移動入力アクション
    [SerializeField, Header("移動入力アクション")]
    private InputActionReference m_moveActionReference;

    // 攻撃入力アクション
    [SerializeField, Header("攻撃入力アクション")]
    private InputActionReference m_attackActionReference;

    // ジャンプ入力アクション
    [SerializeField, Header("ジャンプ入力アクション")]
    private InputActionReference m_jumpActionReference;

    // Vブースト入力アクション
    [SerializeField, Header("Vブースト入力アクション")]
    private InputActionReference m_vBoostActionReference;

    // Input Actionsアセットから取得するチャージアクション名
    [SerializeField]
    private InputActionAsset m_inputActionsAsset;

    [SerializeField]
    private string m_vBoostActionName = "Player/Charge";

    // 現在の移動入力
    private Vector2 m_moveInput;

    // 攻撃入力があるか
    private bool m_hasAttackInput;

    // 攻撃入力が押され続けているか
    private bool m_isAttackHeld;
    private bool m_suppressAttackUntilRelease;

    // ジャンプ入力中か
    private bool m_hasJumpInput;

    // 押下イベントを保持し、短い入力もグラインド側で一度だけ消費します。
    private bool m_hasJumpPress;
    private bool m_suppressJumpUntilRelease;

    // Vブースト入力が開始されたか
    private bool m_hasVBoostStarted;

    // Vブーストを押すたびに更新する識別番号
    private int m_vBoostPressId;

    // Vブースト入力中か
    private bool m_isVBoostHeld;
    private bool m_suppressRailChargeUntilRelease;

    // Vブースト入力が長押し状態になったか（外部消費用フラグ）
    private bool m_hasVBoostHoldStarted;

    // 今回の押下中にすでに長押しをトリガー済みか
    // （Consumeされても戻らない、内部専用ガード）
    private bool m_vBoostHoldTriggeredThisPress;

    // Vブースト入力が離されたか
    private bool m_hasVBoostReleased;

    // Vブーストを押している時間
    private float m_vBoostHoldTime;

    // 入力が有効か
    private bool m_isInputEnabled;
    private PlayerElectricDamageController m_electricDamageController;

    /// <summary>電気デバフの入力制限を参照します。</summary>
    private void Awake()
    {
        m_electricDamageController = GetComponent<PlayerElectricDamageController>();
    }

    /// <summary>
    /// 現在の移動入力を取得します。
    /// </summary>
    public Vector2 MoveInput => m_moveInput;

    /// <summary>
    /// 移動入力があるかどうかを取得します。
    /// </summary>
    public bool HasMoveInput =>
        m_moveInput.sqrMagnitude >
        m_moveInputSqrThreshold;

    /// <summary>
    /// 攻撃入力が押され続けているかどうかを取得します。
    /// 地上攻撃など、押している間継続する攻撃の判定に使用します。
    /// </summary>
    public bool IsAttackHeld => m_isAttackHeld;

    /// <summary>
    /// ジャンプ入力中かどうかを取得します。
    /// </summary>
    public bool HasJumpInput => m_hasJumpInput && !m_suppressJumpUntilRelease &&
        (m_electricDamageController == null || !m_electricDamageController.IsJumpLocked);

    /// <summary>ジャンプの押下を一度だけ取得します。長押し状態は変更しません。</summary>
    /// <returns>true：未消費の押下あり。false：押下なし。</returns>
    public bool ConsumeJumpPress()
    {
        bool hasPress = m_hasJumpPress &&
            (m_electricDamageController == null || !m_electricDamageController.IsJumpLocked);
        m_hasJumpPress = false;
        return hasPress;
    }

    /// <summary>前の状態で記録されたジャンプ押下を破棄します。</summary>
    public void DiscardJumpPendingInput()
    {
        m_hasJumpPress = false;
    }

    /// <summary>現在の長押しによる着地直後の再ジャンプを、ボタンを離すまで抑制します。</summary>
    public void SuppressJumpUntilRelease()
    {
        m_suppressJumpUntilRelease = m_hasJumpInput;
        m_hasJumpPress = false;
    }

    /// <summary>
    /// 入力が有効かどうかを取得します。
    /// </summary>
    public bool IsInputEnabled => m_isInputEnabled;

    /// <summary>Player操作用のAction Mapが有効で、移動入力を受け付けられるか取得します。</summary>
    public bool IsControlAvailable =>
        m_isInputEnabled &&
        m_moveActionReference != null &&
        m_moveActionReference.action != null &&
        m_moveActionReference.action.enabled;

    /// <summary>
    /// Vブースト入力が押され続けているか取得します。
    /// </summary>
    public bool IsVBoostHeld => m_isVBoostHeld &&
        (m_electricDamageController == null || !m_electricDamageController.IsChargeLocked);

    /// <summary>現在の押下でレールチャージを開始できるか取得します。</summary>
    public bool CanStartRailCharge => m_isVBoostHeld && !m_suppressRailChargeUntilRelease &&
        (m_electricDamageController == null || !m_electricDamageController.IsChargeLocked);

    /// <summary>レールジャンプで中断したチャージの再開を、ボタンを離すまで抑制します。</summary>
    public void SuppressRailChargeUntilRelease()
    {
        m_suppressRailChargeUntilRelease = m_isVBoostHeld;
    }

    /// <summary>
    /// 未消費のVブースト開始入力があるか取得します。
    /// </summary>
    public bool HasVBoostStarted => m_hasVBoostStarted &&
        (m_electricDamageController == null || !m_electricDamageController.IsChargeLocked);

    /// <summary>
    /// 現在のVブースト押下を識別する番号を取得します。
    /// </summary>
    public int VBoostPressId =>
        m_vBoostPressId;

    /// <summary>
    /// 攻撃入力を取得して消費します。
    /// </summary>
    /// <returns>
    /// true：攻撃入力がある。
    /// false：攻撃入力がない。
    /// </returns>
    public bool ConsumeAttackInput()
    {
        if (!m_hasAttackInput)
        {
            return false;
        }

        m_hasAttackInput = false;
        return true;
    }

    /// <summary>現在の攻撃押下を破棄し、ボタンを離すまで次の押下イベントを抑制します。</summary>
    public void SuppressAttackUntilRelease()
    {
        m_hasAttackInput = false;
        m_suppressAttackUntilRelease = m_isAttackHeld;
    }

    /// <summary>
    /// Vブースト入力を取得して消費します。
    /// 既存のVブースト状態との互換性のために残します。
    /// </summary>
    /// <returns>
    /// true：Vブースト入力がある。
    /// false：Vブースト入力がない。
    /// </returns>
    public bool ConsumeVBoostInput()
    {
        if (m_electricDamageController != null && m_electricDamageController.IsChargeLocked)
        {
            DiscardVBoostPendingInput();
            return false;
        }
        if (!m_hasVBoostStarted && !m_hasVBoostHoldStarted)
        {
            return false;
        }

        m_hasVBoostStarted = false;
        m_hasVBoostHoldStarted = false;
        return true;
    }

    /// <summary>
    /// Vブーストの長押し成立を取得して消費します。
    /// </summary>
    /// <returns>
    /// true：Vブーストの長押しが成立した。
    /// false：成立していない。
    /// </returns>
    public bool ConsumeVBoostHoldStarted()
    {
        if (m_electricDamageController != null && m_electricDamageController.IsChargeLocked)
        {
            DiscardVBoostPendingInput();
            return false;
        }
        if (!m_hasVBoostHoldStarted)
        {
            return false;
        }

        m_hasVBoostHoldStarted = false;
        return true;
    }

    /// <summary>
    /// Vブースト入力が開始されたか取得します。
    /// 取得すると開始入力を消費します。
    /// </summary>
    /// <returns>
    /// true：Vブースト入力が開始された。
    /// false：開始されていない。
    /// </returns>
    public bool ConsumeVBoostStarted()
    {
        if (m_electricDamageController != null && m_electricDamageController.IsChargeLocked)
        {
            DiscardVBoostPendingInput();
            return false;
        }
        if (!m_hasVBoostStarted)
        {
            return false;
        }

        m_hasVBoostStarted = false;
        return true;
    }

    /// <summary>
    /// Vブースト入力が押され続けているか取得します。
    /// </summary>
    public bool IsVBoostHeldInput => IsVBoostHeld;

    /// <summary>Vブーストの長押しが成立し、まだチャージ開始に使用されていないか取得します。</summary>
    public bool HasVBoostHoldStarted => m_hasVBoostHoldStarted &&
        (m_electricDamageController == null || !m_electricDamageController.IsChargeLocked);

    /// <summary>
    /// Vブースト入力が離されたか取得します。
    /// 取得すると離した入力を消費します。
    /// </summary>
    /// <returns>
    /// true：Vブースト入力が離された。
    /// false：離されていない。
    /// </returns>
    public bool ConsumeVBoostReleased()
    {
        if (!m_hasVBoostReleased)
        {
            return false;
        }

        m_hasVBoostReleased = false;
        return true;
    }

    /// <summary>
    /// チャージ開始待ちの入力状態を破棄します。
    /// 攻撃など、チャージより優先する状態へ遷移したときに使用します。
    /// </summary>
    public void DiscardVBoostPendingInput()
    {
        m_hasVBoostStarted = false;
        m_hasVBoostHoldStarted = false;
        m_hasVBoostReleased = false;
        m_vBoostHoldTime = 0.0f;

        // 押しっぱなし中に攻撃へ遷移した場合、攻撃終了直後の再チャージを防ぎます。
        if (m_isVBoostHeld)
        {
            m_vBoostHoldTriggeredThisPress = true;
        }
    }

    /// <summary>
    /// プレイヤー入力を有効化します。
    /// </summary>
    public void EnableInput()
    {
        if (m_isInputEnabled)
        {
            return;
        }

        ApplyParameterAsset();

        if (TryGetAction(
            m_moveActionReference,
            out InputAction moveAction))
        {
            moveAction.performed +=
                HandleMovePerformed;

            moveAction.canceled +=
                HandleMoveCanceled;

            moveAction.Enable();

            m_moveInput =
                moveAction.ReadValue<Vector2>();
        }

        if (TryGetAction(
            m_attackActionReference,
            out InputAction attackAction))
        {
            attackAction.performed +=
                HandleAttackPerformed;

            attackAction.canceled +=
                HandleAttackCanceled;

            attackAction.Enable();
        }

        if (TryGetAction(
            m_jumpActionReference,
            out InputAction jumpAction))
        {
            jumpAction.performed +=
                HandleJumpPerformed;

            jumpAction.canceled +=
                HandleJumpCanceled;

            jumpAction.Enable();
        }

        if (TryGetVBoostAction(out InputAction vBoostAction))
        {
            vBoostAction.started +=
                HandleVBoostStarted;

            vBoostAction.canceled +=
                HandleVBoostCanceled;

            vBoostAction.Enable();
        }

        m_isInputEnabled = true;
    }

    /// <summary>
    /// プレイヤー入力を無効化します。
    /// </summary>
    public void DisableInput()
    {
        if (!m_isInputEnabled)
        {
            ClearInput();
            return;
        }

        if (TryGetAction(
            m_moveActionReference,
            out InputAction moveAction))
        {
            moveAction.performed -=
                HandleMovePerformed;

            moveAction.canceled -=
                HandleMoveCanceled;

            moveAction.Disable();
        }

        if (TryGetAction(
            m_attackActionReference,
            out InputAction attackAction))
        {
            attackAction.performed -=
                HandleAttackPerformed;

            attackAction.canceled -=
                HandleAttackCanceled;

            attackAction.Disable();
        }

        if (TryGetAction(
            m_jumpActionReference,
            out InputAction jumpAction))
        {
            jumpAction.performed -=
                HandleJumpPerformed;

            jumpAction.canceled -=
                HandleJumpCanceled;

            jumpAction.Disable();
        }

        if (TryGetVBoostAction(out InputAction vBoostAction))
        {
            vBoostAction.started -=
                HandleVBoostStarted;

            vBoostAction.canceled -=
                HandleVBoostCanceled;

            vBoostAction.Disable();
        }

        ClearInput();

        m_isInputEnabled = false;
    }

    /// <summary>
    /// コンポーネント無効化時に入力を停止します。
    /// </summary>
    private void OnDisable()
    {
        DisableInput();
    }

    /// <summary>
    /// 毎フレーム入力状態を更新します。
    /// </summary>
    private void Update()
    {
        UpdateVBoostHold();
    }

    /// <summary>
    /// Vブーストの長押し状態を更新します。
    /// </summary>
    private void UpdateVBoostHold()
    {
        if (!m_isVBoostHeld)
        {
            m_vBoostHoldTime = 0.0f;
            return;
        }

        // すでにこの押下中に長押しをトリガー済みなら再判定しない
        // （ConsumeVBoostHoldStarted()で外部フラグが消費されても
        // 　この内部ガードは戻らないため、押しっぱなし中の
        // 　多重トリガーを防げる）
        if (m_vBoostHoldTriggeredThisPress)
        {
            return;
        }

        m_vBoostHoldTime += Time.deltaTime;

        if (m_vBoostHoldTime < m_vBoostHoldThreshold)
        {
            return;
        }

        m_hasVBoostHoldStarted = true;
        m_vBoostHoldTriggeredThisPress = true;
    }

    /// <summary>
    /// 移動入力を更新します。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleMovePerformed(
        InputAction.CallbackContext context)
    {
        m_moveInput =
            context.ReadValue<Vector2>();
    }

    /// <summary>
    /// 移動入力をリセットします。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleMoveCanceled(
        InputAction.CallbackContext context)
    {
        m_moveInput = Vector2.zero;
    }

    /// <summary>
    /// 攻撃入力を取得します。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleAttackPerformed(
        InputAction.CallbackContext context)
    {
        m_isAttackHeld = true;
        if (!m_suppressAttackUntilRelease)
        {
            m_hasAttackInput = true;
        }
    }

    /// <summary>
    /// 攻撃入力が離されたことを記録します。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleAttackCanceled(
        InputAction.CallbackContext context)
    {
        m_isAttackHeld = false;
        m_suppressAttackUntilRelease = false;
    }

    /// <summary>
    /// ジャンプ入力を開始します。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleJumpPerformed(
        InputAction.CallbackContext context)
    {
        if (!m_hasJumpInput)
        {
            m_hasJumpPress = true;
        }
        m_hasJumpInput = true;
    }

    /// <summary>
    /// ジャンプ入力を終了します。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleJumpCanceled(
        InputAction.CallbackContext context)
    {
        m_hasJumpInput = false;
        m_suppressJumpUntilRelease = false;
    }

    /// <summary>
    /// Vブースト入力を開始します。
    /// </summary>
    /// <param name="context">入力情報。</param>
    private void HandleVBoostStarted(
        InputAction.CallbackContext context)
    {
        // 前回の入力状態をリセット
        m_hasVBoostReleased = false;
        m_suppressRailChargeUntilRelease = false;
        m_hasVBoostHoldStarted = false;
        m_vBoostHoldTriggeredThisPress = false;
        m_vBoostHoldTime = 0.0f;

        // 今回のVブースト開始を記録
        m_hasVBoostStarted = true;
        unchecked
        {
            m_vBoostPressId++;
        }

        // 現在Vブースト入力が押されている
        m_isVBoostHeld = true;
    }


/// <summary>
/// Vブースト入力を終了します。
/// </summary>
/// <param name="context">入力情報。</param>
private void HandleVBoostCanceled(
    InputAction.CallbackContext context)
    {
        m_isVBoostHeld = false;
        m_suppressRailChargeUntilRelease = false;
        // 押下イベントを離した後に状態遷移しても、古い開始要求を再利用しない。
        m_hasVBoostStarted = false;
        m_hasVBoostReleased = true;

        // ボタンを離した時点で長押し成立フラグを消費する。
        // 長押し成立はすでにチャージ開始に使用されているため、
        // 次のWalkingStateで再度チャージが始まることを防ぐ。
        m_hasVBoostHoldStarted = false;

        m_vBoostHoldTime = 0.0f;
    }



    /// <summary>
    /// 現在の入力状態をリセットします。
    /// </summary>
    private void ClearInput()
    {
        m_moveInput = Vector2.zero;
        m_hasAttackInput = false;
        m_isAttackHeld = false;
        m_suppressAttackUntilRelease = false;
        m_hasJumpInput = false;
        m_hasJumpPress = false;
        m_suppressJumpUntilRelease = false;
        m_hasVBoostStarted = false;
        m_isVBoostHeld = false;
        m_suppressRailChargeUntilRelease = false;
        m_hasVBoostHoldStarted = false;
        m_vBoostHoldTriggeredThisPress = false;
        m_hasVBoostReleased = false;
        m_vBoostHoldTime = 0.0f;
    }

    /// <summary>
    /// InputActionを取得します。
    /// </summary>
    /// <param name="actionReference">入力アクション参照。</param>
    /// <param name="action">取得した入力アクション。</param>
    /// <returns>
    /// true：入力アクションを取得できた。
    /// false：入力アクションを取得できなかった。
    /// </returns>
    private bool TryGetAction(
        InputActionReference actionReference,
        out InputAction action)
    {
        action = null;

        if (actionReference == null)
        {
            Debug.LogError(
                $"[{nameof(PlayerInputReader)}] " +
                "InputActionReferenceが設定されていません。",
                this);

            return false;
        }

        action = actionReference.action;

        if (action == null)
        {
            Debug.LogError(
                $"[{nameof(PlayerInputReader)}] " +
                "InputActionを取得できませんでした。",
                this);

            return false;
        }

        return true;
    }

    /// <summary>設定済みの場合にParameterAssetの値を適用します。</summary>
    private void ApplyParameterAsset()
    {
        if (m_parameterAsset == null)
        {
            m_moveInputSqrThreshold = MOVE_INPUT_SQR_THRESHOLD;
            m_vBoostHoldThreshold = V_BOOST_HOLD_TIME;
            return;
        }

        m_moveActionReference = m_parameterAsset.MoveActionReference;
        m_attackActionReference = m_parameterAsset.AttackActionReference;
        m_jumpActionReference = m_parameterAsset.JumpActionReference;
        m_vBoostActionReference = m_parameterAsset.VBoostActionReference;
        m_inputActionsAsset = m_parameterAsset.InputActionsAsset;
        m_vBoostActionName = m_parameterAsset.VBoostActionName;
        m_moveInputSqrThreshold = m_parameterAsset.MoveInputSqrThreshold;
        m_vBoostHoldThreshold = m_parameterAsset.VBoostHoldTime;
    }

    /// <summary>Input Actionsアセットからチャージアクションを取得します。</summary>
    /// <param name="action">取得したチャージアクション。</param>
    /// <returns>true：取得成功。false：参照またはアクションが未設定。</returns>
    private bool TryGetVBoostAction(out InputAction action)
    {
        action = null;
        InputActionAsset actionAsset = m_inputActionsAsset != null
            ? m_inputActionsAsset
            : InputSystem.actions;
        if (actionAsset != null && !string.IsNullOrWhiteSpace(m_vBoostActionName))
        {
            // FindActionのパス指定と名前指定の両方に対応します。
            action = actionAsset.FindAction(m_vBoostActionName, false);
            if (action == null)
            {
                int separatorIndex = m_vBoostActionName.LastIndexOf('/');
                string actionName = separatorIndex >= 0
                    ? m_vBoostActionName.Substring(separatorIndex + 1)
                    : m_vBoostActionName;
                InputActionMap playerMap = actionAsset.FindActionMap("Player", false);
                action = playerMap?.FindAction(actionName, false);
            }
            if (action != null) return true;
        }

        Debug.LogError(
            $"[{nameof(PlayerInputReader)}] チャージアクションを取得できません。" +
            $"Asset={actionAsset?.name}, Name={m_vBoostActionName}",
            this);
        return TryGetAction(m_vBoostActionReference, out action);
    }
    /// <summary>入力アクションの有効状態を変更せず、被弾中の入力を破棄します。</summary>
    public void DiscardInput()
    {
        ClearInput();
    }
}

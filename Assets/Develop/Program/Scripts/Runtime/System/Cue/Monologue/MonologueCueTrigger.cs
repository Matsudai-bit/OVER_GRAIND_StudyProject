using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ゲーム状態の変更を監視し、設定された独り言Cueの開始を要求します。
/// </summary>
[DisallowMultipleComponent]
public sealed class MonologueCueTrigger : MonoBehaviour
{
    /// <summary>
    /// ゲーム進行状態と独り言Cueの対応情報です。
    /// </summary>
    [Serializable]
    private sealed class FlowStateBinding
    {
        // 発火対象の遷移先
        [SerializeField, Tooltip("このゲーム進行状態に遷移したときに発火します。")]
        private GameFlowStateType m_state;

        // 発火する独り言
        [SerializeField]
        private MonologueCueAsset m_cue;

        public GameFlowStateType State => m_state;
        public MonologueCueAsset Cue => m_cue;
    }

    /// <summary>
    /// ゲームプレイモードと独り言Cueの対応情報です。
    /// </summary>
    [Serializable]
    private sealed class ModeBinding
    {
        // 発火対象の遷移先
        [SerializeField, Tooltip("このゲームプレイモードに遷移したときに発火します。")]
        private GameplayModeType m_mode;

        // 発火する独り言
        [SerializeField]
        private MonologueCueAsset m_cue;

        public GameplayModeType Mode => m_mode;
        public MonologueCueAsset Cue => m_cue;
    }

    /// <summary>
    /// シーケンスの状態変更と独り言Cueの対応情報です。
    /// </summary>
    [Serializable]
    private sealed class SequenceBinding
    {
        // 発火対象のシーケンス
        [SerializeField, Tooltip("監視対象のシーケンスアセットを指定します。")]
        private GameplaySequenceAsset m_sequence;

        // 発火対象の通知種別
        [SerializeField, Tooltip("開始、終了、キャンセルなどの通知種別を指定します。")]
        private GameplaySequenceEventType m_eventType;

        // 発火する独り言
        [SerializeField]
        private MonologueCueAsset m_cue;

        public GameplaySequenceAsset Sequence => m_sequence;
        public GameplaySequenceEventType EventType => m_eventType;
        public MonologueCueAsset Cue => m_cue;
    }

    // 監視対象のゲーム状態イベント
    [SerializeField, Header("監視対象イベント")]
    private GameFlowStateChangedEvent m_flowStateChangedEvent;
    [SerializeField]
    private GameplayModeChangedEvent m_modeChangedEvent;
    [SerializeField]
    private GameplaySequenceChangedEvent m_sequenceChangedEvent;

    // 独り言Cueの開始要求を発行するイベント
    [SerializeField, Header("Cue要求イベント")]
    private GameplayCueRequestEvent m_cueRequestEvent;

    // ゲーム進行状態別の発火設定
    [SerializeField, Header("ゲーム進行状態別の独り言")]
    private List<FlowStateBinding> m_flowStateBindings = new();

    // ゲームプレイモード別の発火設定
    [SerializeField, Header("ゲームプレイモード別の独り言")]
    private List<ModeBinding> m_modeBindings = new();

    // シーケンス別の発火設定
    [SerializeField, Header("シーケンス別の独り言")]
    private List<SequenceBinding> m_sequenceBindings = new();

    // 登録済みイベント（解除時に同じアセットを使用する）
    private GameFlowStateChangedEvent m_registeredFlowStateEvent;
    private GameplayModeChangedEvent m_registeredModeEvent;
    private GameplaySequenceChangedEvent m_registeredSequenceEvent;

    private void OnEnable()
    {
        // 要求先が未設定の場合はイベントを購読しない
        if (m_cueRequestEvent == null)
        {
            Debug.LogWarning("独り言Cueの要求イベントが未設定です。", this);
            return;
        }

        // 必要なイベントだけを購読する
        m_registeredFlowStateEvent = m_flowStateChangedEvent;
        m_registeredModeEvent = m_modeChangedEvent;
        m_registeredSequenceEvent = m_sequenceChangedEvent;

        if (m_registeredFlowStateEvent != null)
        {
            m_registeredFlowStateEvent.RegisterListener(HandleFlowStateChanged);
        }

        if (m_registeredModeEvent != null)
        {
            m_registeredModeEvent.RegisterListener(HandleModeChanged);
        }

        if (m_registeredSequenceEvent != null)
        {
            m_registeredSequenceEvent.RegisterListener(HandleSequenceChanged);
        }

        if (m_registeredFlowStateEvent == null &&
            m_registeredModeEvent == null &&
            m_registeredSequenceEvent == null)
        {
            Debug.LogWarning("監視対象のゲーム状態イベントが未設定です。", this);
        }
    }

    private void OnDisable()
    {
        // 登録時のイベントから購読を解除する
        if (m_registeredFlowStateEvent != null)
        {
            m_registeredFlowStateEvent.UnregisterListener(HandleFlowStateChanged);
        }

        if (m_registeredModeEvent != null)
        {
            m_registeredModeEvent.UnregisterListener(HandleModeChanged);
        }

        if (m_registeredSequenceEvent != null)
        {
            m_registeredSequenceEvent.UnregisterListener(HandleSequenceChanged);
        }

        m_registeredFlowStateEvent = null;
        m_registeredModeEvent = null;
        m_registeredSequenceEvent = null;
    }

    /// <summary>
    /// ゲーム進行状態の遷移先に対応する独り言を要求します。
    /// </summary>
    /// <param name="eventData">ゲーム進行状態変更情報。</param>
    private void HandleFlowStateChanged(GameFlowStateChangedEventData eventData)
    {
        // 状態が変化していない通知は無視する
        if (!isActiveAndEnabled || eventData.PreviousState == eventData.CurrentState)
        {
            return;
        }

        // 遷移先に一致する最初の有効な設定を採用する
        foreach (FlowStateBinding binding in m_flowStateBindings)
        {
            if (binding == null ||
                binding.Cue == null ||
                binding.State != eventData.CurrentState)
            {
                continue;
            }

            RequestMonologue(binding.Cue);
            return;
        }
    }

    /// <summary>
    /// ゲームプレイモードの遷移先に対応する独り言を要求します。
    /// </summary>
    /// <param name="eventData">ゲームプレイモード変更情報。</param>
    private void HandleModeChanged(GameplayModeChangedEventData eventData)
    {
        // モードが変化していない通知は無視する
        if (!isActiveAndEnabled || eventData.PreviousMode == eventData.CurrentMode)
        {
            return;
        }

        // 遷移先に一致する最初の有効な設定を採用する
        foreach (ModeBinding binding in m_modeBindings)
        {
            if (binding == null ||
                binding.Cue == null ||
                binding.Mode != eventData.CurrentMode)
            {
                continue;
            }

            RequestMonologue(binding.Cue);
            return;
        }
    }

    /// <summary>
    /// シーケンスと通知種別に対応する独り言を要求します。
    /// </summary>
    /// <param name="eventData">シーケンス変更情報。</param>
    private void HandleSequenceChanged(GameplaySequenceChangedEventData eventData)
    {
        if (!isActiveAndEnabled || eventData.Sequence == null)
        {
            return;
        }

        // シーケンスアセットと通知種別の両方が一致する設定を探す
        foreach (SequenceBinding binding in m_sequenceBindings)
        {
            if (binding == null ||
                binding.Cue == null ||
                binding.Sequence != eventData.Sequence ||
                binding.EventType != eventData.EventType)
            {
                continue;
            }

            RequestMonologue(binding.Cue);
            return;
        }
    }

    /// <summary>
    /// 独り言Cueの開始要求をイベントチャネルへ発行します。
    /// </summary>
    /// <param name="cue">再生する独り言Cue。</param>
    private void RequestMonologue(MonologueCueAsset cue)
    {
        if (!isActiveAndEnabled || m_cueRequestEvent == null || cue == null)
        {
            return;
        }

        // 再生と終了管理はMonologueCueControllerに委譲する
        m_cueRequestEvent.RaiseStart(cue);
    }
}

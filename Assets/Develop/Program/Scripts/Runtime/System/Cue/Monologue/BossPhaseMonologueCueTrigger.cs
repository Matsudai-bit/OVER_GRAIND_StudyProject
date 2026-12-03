using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ボスフェーズの変更を監視し、対応する独り言Cueの開始を要求します。
/// </summary>
[DisallowMultipleComponent]
public sealed class BossPhaseMonologueCueTrigger : MonoBehaviour
{
    /// <summary>
    /// ボスフェーズと独り言Cueの対応情報です。
    /// </summary>
    [Serializable]
    private sealed class PhaseBinding
    {
        // 発火対象の遷移先フェーズ
        [SerializeField, Tooltip("このフェーズに遷移したときに発火します。")]
        private BossPhaseID m_phaseID = BossPhaseID.PHASE_1;

        // 発火する独り言Cue
        [SerializeField, Tooltip("フェーズ変更後に表示する独り言です。")]
        private MonologueCueAsset m_cue;

        /// <summary>
        /// 対象のフェーズIDを取得します。
        /// </summary>
        public BossPhaseID PhaseID => m_phaseID;

        /// <summary>
        /// 発火する独り言Cueを取得します。
        /// </summary>
        public MonologueCueAsset Cue => m_cue;
    }

    // 監視対象のボスフェーズ管理
    [SerializeField, Header("参照")]
    private BossPhaseController m_bossPhaseController;

    // チェックポイント管理（復元中の発火を抑制する場合に設定）
    [SerializeField, Tooltip("設定するとチェックポイント復元中の発火を抑制します。")]
    private StageCheckpointController m_checkpointController;

    // 独り言Cueの開始要求イベント
    [SerializeField, Header("Cue要求イベント")]
    private GameplayCueRequestEvent m_cueRequestEvent;

    // フェーズ別の発火設定
    [SerializeField, Header("ボスフェーズ別の独り言")]
    private List<PhaseBinding> m_phaseBindings = new();

    // 購読中のボスフェーズ管理
    private BossPhaseController m_registeredPhaseController;

    // 最後に確認したフェーズ
    private BossPhaseID m_lastPhaseID;

    /// <summary>
    /// フェーズ変更イベントを購読します。
    /// </summary>
    private void OnEnable()
    {
        // 必須参照が不足している場合は購読しない
        if (m_bossPhaseController == null || m_cueRequestEvent == null)
        {
            Debug.LogWarning(
                $"[{nameof(BossPhaseMonologueCueTrigger)}] " +
                "ボスフェーズ管理またはCue要求イベントが未設定です。",
                this);

            return;
        }

        // 現在のフェーズを記録し、以降の変更通知を購読する
        m_registeredPhaseController = m_bossPhaseController;
        m_lastPhaseID = m_registeredPhaseController.CurrentPhase;
        m_registeredPhaseController.PhaseChanged += OnBossPhaseChanged;
    }

    /// <summary>
    /// フェーズ変更イベントの購読を解除します。
    /// </summary>
    private void OnDisable()
    {
        // 購読時と同じControllerから解除する
        if (m_registeredPhaseController != null)
        {
            m_registeredPhaseController.PhaseChanged -= OnBossPhaseChanged;
        }

        m_registeredPhaseController = null;
    }

    /// <summary>
    /// 変更後のフェーズに対応する独り言Cueを要求します。
    /// </summary>
    /// <param name="phaseID">変更後のフェーズID。</param>
    private void OnBossPhaseChanged(BossPhaseID phaseID)
    {
        // 同一フェーズへの再設定は変更として扱わない
        if (!isActiveAndEnabled || m_lastPhaseID == phaseID)
        {
            return;
        }

        // 復元中や発火対象外でも最新のフェーズを記録する
        m_lastPhaseID = phaseID;

        // チェックポイント復元による発火を抑制する
        if (m_checkpointController != null && m_checkpointController.IsRestoring)
        {
            return;
        }

        if (m_cueRequestEvent == null)
        {
            return;
        }

        // 遷移先に一致する最初の有効な設定を採用する
        foreach (PhaseBinding binding in m_phaseBindings)
        {
            if (binding == null ||
                binding.PhaseID != phaseID ||
                binding.Cue == null)
            {
                continue;
            }

            // 既存のイベントチャネルを通じて独り言を要求する
            m_cueRequestEvent.RaiseStart(binding.Cue);
            return;
        }
    }
}

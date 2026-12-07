using ControllerRumbleSystem;
using Unity.VisualScripting;
using UnityEngine;

/// <summary>
/// Player固有のコントローラ振動演出を管理します。
/// Stateは振動Presetやハンドルを直接管理せず、
/// このコンポーネントへ開始・停止だけを通知します。
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerRumbleController : MonoBehaviour
{
    [SerializeField, Header("通常攻撃振動")]
    [Tooltip("通常攻撃中かつ未ヒット時に継続再生する振動Presetです。")]
    private ControllerRumblePreset m_attackRumblePreset;

    [SerializeField]
    [Tooltip("通常攻撃がヒットしている間に継続再生する振動Presetです。")]
    private ControllerRumblePreset m_attackHitRumblePreset;

    [SerializeField, Header("ブースト攻撃振動")]
    [Tooltip("ブースト攻撃中かつ未ヒット時に継続再生する振動Presetです。未設定の場合は通常攻撃用を使用します。")]
    private ControllerRumblePreset m_boostAttackRumblePreset;

    [SerializeField]
    [Tooltip("ブースト攻撃がヒットしている間に継続再生する振動Presetです。未設定の場合は通常ヒット用を使用します。")]
    private ControllerRumblePreset m_boostAttackHitRumblePreset;

    // 現在再生中の未ヒット時攻撃振動
    private ControllerRumbleHandle m_attackRumbleHandle;

    // 現在再生中のヒット時攻撃振動
    private ControllerRumbleHandle m_attackHitRumbleHandle;

    // 現在攻撃中か
    private bool m_isAttacking;

    // 現在攻撃がヒット中か
    private bool m_isHitting;

    // 現在の攻撃がブースト攻撃か
    private bool m_isBoostAttack;


    /// <summary>
    /// 攻撃中の振動を開始します。
    /// 攻撃開始時に通常攻撃かブースト攻撃かを確定します。
    /// </summary>
    /// <param name="isBoostAttack">
    /// true：ブースト攻撃用Presetを使用します。
    /// false：通常攻撃用Presetを使用します。
    /// </param>
    public void StartAttackRumble(
        bool isBoostAttack)
    {
        StopAttackRumble();

        m_isAttacking = true;
        m_isHitting = false;
        m_isBoostAttack = isBoostAttack;

        PlayBaseAttackRumble();
    }

    /// <summary>
    /// 攻撃のヒット状態に応じて振動を切り替えます。
    /// </summary>
    /// <param name="isHitting">
    /// true：ヒット中の振動へ切り替えます。
    /// false：未ヒット時の攻撃振動へ戻します。
    /// </param>
    public void SetAttackHitState(
        bool isHitting)
    {
        if (!m_isAttacking ||
            m_isHitting == isHitting)
        {
            return;
        }

        m_isHitting = isHitting;

        if (m_isHitting)
        {
            StopHandle(
                ref m_attackRumbleHandle);

            PlayHitAttackRumble();

            return;
        }

        StopHandle(
            ref m_attackHitRumbleHandle);

        PlayBaseAttackRumble();
    }

    /// <summary>
    /// 現在再生中の攻撃関連振動をすべて停止します。
    /// </summary>
    public void StopAttackRumble()
    {
        m_isAttacking = false;
        m_isHitting = false;
        m_isBoostAttack = false;

        StopHandle(
            ref m_attackRumbleHandle);

        StopHandle(
            ref m_attackHitRumbleHandle);
    }

    /// <summary>
    /// 未ヒット時の攻撃振動を開始します。
    /// </summary>
    private void PlayBaseAttackRumble()
    {
        ControllerRumbleManager manager =
            ControllerRumbleManager.Instance;

        ControllerRumblePreset preset =
            GetBaseAttackRumblePreset();

        if (manager == null ||
            preset == null)
        {
            return;
        }

        m_attackRumbleHandle =
            manager.Play2D(
                preset,
                true);
    }

    /// <summary>
    /// ヒット中の攻撃振動を開始します。
    /// </summary>
    private void PlayHitAttackRumble()
    {
        ControllerRumbleManager manager =
            ControllerRumbleManager.Instance;

        ControllerRumblePreset preset =
            GetHitAttackRumblePreset();

        if (manager == null ||
            preset == null)
        {
            return;
        }

        m_attackHitRumbleHandle =
            manager.Play2D(
                preset,
                true);
    }

    /// <summary>
    /// 現在の攻撃種別に対応する未ヒット時Presetを取得します。
    /// </summary>
    /// <returns>
    /// ブースト攻撃ならブースト用Preset。
    /// ブースト用が未設定の場合は通常攻撃用Presetです。
    /// </returns>
    private ControllerRumblePreset GetBaseAttackRumblePreset()
    {
        if (m_isBoostAttack &&
            m_boostAttackRumblePreset != null)
        {
            return m_boostAttackRumblePreset;
        }

        return m_attackRumblePreset;
    }

    /// <summary>
    /// 現在の攻撃種別に対応するヒット時Presetを取得します。
    /// </summary>
    /// <returns>
    /// ブースト攻撃ならブーストヒット用Preset。
    /// ブースト用が未設定の場合は通常ヒット用Presetです。
    /// </returns>
    private ControllerRumblePreset GetHitAttackRumblePreset()
    {
        if (m_isBoostAttack &&
            m_boostAttackHitRumblePreset != null)
        {
            return m_boostAttackHitRumblePreset;
        }

        return m_attackHitRumblePreset;
    }

    /// <summary>
    /// 指定した振動ハンドルを停止して参照を解除します。
    /// </summary>
    /// <param name="handle">停止する振動ハンドル。</param>
    private static void StopHandle(
        ref ControllerRumbleHandle handle)
    {
        if (handle == null)
        {
            return;
        }

        if (handle.IsPlaying)
        {
            handle.Stop();
        }

        handle = null;
    }

    /// <summary>
    /// Player無効化時に振動を残さないよう停止します。
    /// </summary>
    private void OnDisable()
    {
        StopAttackRumble();
    }
}

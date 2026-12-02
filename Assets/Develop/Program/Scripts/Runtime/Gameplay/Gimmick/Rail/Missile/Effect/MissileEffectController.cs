using UnityEngine;

/// <summary>
/// ミサイル発射・飛行・爆発の見た目だけを制御します。
/// </summary>
[DisallowMultipleComponent]
public sealed class MissileEffectController : MonoBehaviour
{
    [SerializeField, Header("共有プール型：発射エフェクト")]
    private EffectId m_launchEffectId = EffectId.NONE;

    [SerializeField, Header("子配置型：飛行パーティクル")]
    private ParticleSystem m_flightParticle;

    [SerializeField, Header("共有プール型：爆発エフェクト")]
    private EffectId m_explosionEffectId = EffectId.NONE;

    [SerializeField, Header("ミサイルエフェクト 発射->移動中")]
    AudioSequentialAsset m_missileAudioSequentialAsset;

    [SerializeField, Header("爆発サウンド")]
    AudioOneShotAsset m_explosionAudioOneShotAsset;

    [SerializeField, Header("エミッター")]
    private SequentialAudioPlayer m_sequentialAudioPlayer;

    [SerializeField, Header("振動：発射〜飛行中"), RumbleId]
    private string m_flightRumbleId;

    [SerializeField, Header("振動：爆発"), RumbleId]
    private string m_explosionRumbleId;

    private EffectEmitter m_sceneEmitter;
    private RumblePlayHandle m_flightRumbleHandle;

    public void SetEmitter(EffectEmitter sceneEmitter)
    {
        m_sceneEmitter = sceneEmitter;
    }

    public void PlayLaunch()
    {
        if (m_sceneEmitter != null && m_launchEffectId != EffectId.NONE)
        {
            m_sceneEmitter.PlayAt(m_launchEffectId, transform.position, transform.rotation);
        }

        if (m_sequentialAudioPlayer != null)
        {
            m_sequentialAudioPlayer.PlayFollowing(m_missileAudioSequentialAsset, transform);
        }

        if (m_flightParticle != null)
        {
            m_flightParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_flightParticle.Play(true);
        }

        if (!string.IsNullOrEmpty(m_flightRumbleId))
        {
            m_flightRumbleHandle?.Stop();
            m_flightRumbleHandle = RumbleManager.Instance?.Play3DFollowing(m_flightRumbleId, transform);
        }
    }

    public void StopFlight()
    {
        if (m_flightParticle != null)
        {
            m_flightParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        m_flightRumbleHandle?.Stop();
        m_flightRumbleHandle = null;
    }

    public void PlayExplosion(Vector3 position)
    {
        StopFlight();

        if (m_sceneEmitter != null && m_explosionEffectId != EffectId.NONE)
        {
            m_sceneEmitter.PlayAt(m_explosionEffectId, position, Quaternion.identity);

            if (m_sequentialAudioPlayer != null)
            {
                m_sequentialAudioPlayer.PlayOneShotAt(m_explosionAudioOneShotAsset, position);
            }
        }

        if (!string.IsNullOrEmpty(m_explosionRumbleId))
        {
            RumbleManager.Instance?.Play3DAtPosition(m_explosionRumbleId, position);
        }
    }

    private void OnDisable()
    {
        StopFlight();
    }
}
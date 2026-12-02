using UnityEngine;

/// <summary>
/// AudioSourceに相当するコンポーネント。
/// オブジェクトにアタッチして2D/3Dの振動を発生させます。
/// </summary>
public class RumbleSource : MonoBehaviour
{
    [Header("振動データ (AudioClip相当)")]
    [SerializeField] private GamepadRumbleAsset m_rumbleAsset;

    [Header("再生設定")]
    [Tooltip("有効化（生成）された瞬間に自動で振動を開始するか")]
    [SerializeField] private bool m_playOnEnable = true;

    [Tooltip("無効化（破棄）された瞬間に、Play()で鳴らした振動を停止するか")]
    [SerializeField] private bool m_stopOnDisable = true;

    [Tooltip("個別の振動強度倍率（AudioSource.volume 相当）")]
    [SerializeField, Range(0f, 1f)] private float m_volume = 1f;

    [Header("3D Rumble Settings (3D音響相当)")]
    [Tooltip("共通の距離減衰プリセット。未設定の場合は下の個別設定が使用されます")]
    [SerializeField] private Rumble3DSettingsAsset m_spatialPreset;

    [Tooltip("プリセットが設定されていても、このオブジェクト独自の設定で上書きするか")]
    [SerializeField] private bool m_overridePreset = false;

    [SerializeField] private Rumble3DSettings m_spatialSettings = Rumble3DSettings.Default3D;

    private RumblePlayHandle m_currentHandle;

    public GamepadRumbleAsset RumbleAsset
    {
        get => m_rumbleAsset;
        set => m_rumbleAsset = value;
    }

    public float Volume
    {
        get => m_volume;
        set => m_volume = Mathf.Clamp01(value);
    }

    public Rumble3DSettingsAsset SpatialPreset
    {
        get => m_spatialPreset;
        set => m_spatialPreset = value;
    }

    /// <summary>
    /// 現在実際に適用される3D距離設定を取得します。
    /// </summary>
    public Rumble3DSettings EffectiveSpatialSettings
    {
        get
        {
            if (m_spatialPreset != null && !m_overridePreset)
            {
                return m_spatialPreset.Settings;
            }
            return m_spatialSettings;
        }
    }

    private void OnValidate()
    {
        m_spatialSettings.Validate();
    }

    private void OnEnable()
    {
        if (m_playOnEnable)
        {
            Play();
        }
    }

    private void OnDisable()
    {
        if (m_stopOnDisable)
        {
            Stop();
        }
    }

    /// <summary>
    /// 設定されているRumbleAssetを再生します（継続振動・ループ向け）。
    /// </summary>
    public void Play()
    {
        if (m_rumbleAsset == null || RumbleManager.Instance == null) return;

        Stop();
        m_currentHandle = RumbleManager.Instance.PlayAttached(m_rumbleAsset, transform, EffectiveSpatialSettings, m_volume);
    }

    /// <summary>
    /// Play()で再生中の振動を停止します。
    /// </summary>
    public void Stop()
    {
        m_currentHandle?.Stop();
        m_currentHandle = null;
    }

    /// <summary>
    /// 単発の振動を再生します（AudioSource.PlayOneShot 相当）。
    /// Animation Event からも直接指定して呼び出せます。
    /// ※オブジェクトが途中で破棄されても最後の位置で振動が最後まで鳴り切ります。
    /// </summary>
    public void PlayOneShot(GamepadRumbleAsset asset)
    {
        PlayOneShot(asset, 1f);
    }

    /// <summary>
    /// 強度倍率を指定して単発の振動を再生します。
    /// </summary>
    public void PlayOneShot(GamepadRumbleAsset asset, float volumeScale)
    {
        if (asset == null || RumbleManager.Instance == null) return;
        float finalVolume = Mathf.Clamp01(m_volume * volumeScale);
        RumbleManager.Instance.PlayAttached(asset, transform, EffectiveSpatialSettings, finalVolume);
    }

    /// <summary>
    /// 一時的に別の距離プリセットを指定して単発の振動を再生します（咆哮や爆発など）。
    /// </summary>
    public void PlayOneShot(GamepadRumbleAsset asset, Rumble3DSettingsAsset overridePreset, float volumeScale = 1f)
    {
        if (asset == null || RumbleManager.Instance == null) return;
        float finalVolume = Mathf.Clamp01(m_volume * volumeScale);
        Rumble3DSettings settings = overridePreset != null ? overridePreset.Settings : EffectiveSpatialSettings;
        RumbleManager.Instance.PlayAttached(asset, transform, settings, finalVolume);
    }

    /// <summary>
    /// AudioSourceと同様に、SceneビューでMinDistanceとMaxDistanceを可視化します。
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        Rumble3DSettings settings = EffectiveSpatialSettings;
        if (settings.SpatialBlend <= 0f) return;

        // MinDistance（最大強度エリア：水色）
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, settings.MinDistance);

        // MaxDistance（振動が届く限界エリア：青色）
        Gizmos.color = new Color(0.2f, 0.4f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, settings.MaxDistance);
    }
}
using UnityEngine;

/// <summary>
/// 3D振動の距離減衰プリセットを保持するアセット。
/// 複数のRumbleSourceで距離設定を使い回すために使用します。
/// </summary>
[CreateAssetMenu(fileName = "NewRumble3DPreset", menuName = "Game/Rumble/Rumble 3D Settings Preset")]
public class Rumble3DSettingsAsset : ScriptableObject
{
    [SerializeField] private Rumble3DSettings m_settings = Rumble3DSettings.Default3D;

    /// <summary>保持している3D距離減衰設定を取得します。</summary>
    public Rumble3DSettings Settings => m_settings;

    private void OnValidate()
    {
        m_settings.Validate();
    }
}
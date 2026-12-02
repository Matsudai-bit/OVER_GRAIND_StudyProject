using UnityEngine;

/// <summary>
/// AudioListenerに相当するコンポーネント。
/// カメラやプレイヤーにアタッチし、3D振動の距離計算の基準点となります。
/// </summary>
public class RumbleListener : MonoBehaviour
{
    // <summary> 現在シーンで有効になっている下記のクラスを記憶する </summary>
    private static RumbleListener s_active;

    /// <summary>現在有効なRumbleListener。</summary>
    public static RumbleListener Active => s_active;

    /// <summary>
    /// 全体の振動強度倍率（0.0 ~ 1.0)
    /// </summary>
    public static float Volume
    {
        get => RumbleManager.Instance != null ? RumbleManager.Instance.MasterStrength : 1f;
        set
        {
            if (RumbleManager.Instance != null)
            {
                RumbleManager.Instance.SetMasterStrength(value);
            }
        }
    }

    /// <summary>
    /// 振動の一時停止フラグ。AudioListener.pause
    /// </summary>
    public static bool Pause
    {
        get => RumbleManager.Instance != null && RumbleManager.Instance.IsInGameRumblePaused;
        set
        {
            if (RumbleManager.Instance == null) return;

            if (value)
            {
                RumbleManager.Instance.PauseInGameRumble();
            }
            else
            {
                RumbleManager.Instance.ResumeInGameRumble();
            }
        }
    }

    /// <summary>
    /// エディタ再生時のリセット処理
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticFields()
    {
        s_active = null;
    }

    private void OnEnable()
    {
        if (s_active != null && s_active != this)
        {
            Debug.LogWarning($"[RumbleListener] シーン内に複数のRumbleListenerが存在します: {name}", this);
        }
        s_active = this;
    }

    private void OnDisable()
    {
        if (s_active == this)
        {
            s_active = null;
        }
    }

    /// <summary>
    /// 現在のリスナー位置を取得します。未配置の場合はMainCameraの位置を返します。
    /// </summary>
    public static bool TryGetPosition(out Vector3 position)
    {
        if (s_active != null)
        {
            //位置を取得する
            position = s_active.transform.position;
            return true;
        }

        if (Camera.main != null)
        {
            position = Camera.main.transform.position;
            return true;
        }

        position = Vector3.zero;
        return false;
    }
}
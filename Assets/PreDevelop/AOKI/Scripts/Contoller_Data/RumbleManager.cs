using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 再生中の振動を個別に停止するためのハンドル。
/// </summary>
public readonly struct RumbleHandle
{
    private readonly int m_id;

    /// <summary>有効なハンドルかどうか。</summary>
    public bool IsValid => m_id != 0;

    internal RumbleHandle(int id) => m_id = id;

    /// <summary>このハンドルに対応する振動を停止します。</summary>
    public void Stop()
    {
        if (IsValid)
        {
            RumbleManager.Stop(m_id);
        }
    }
}

/// <summary>
/// コントローラー振動を一括管理するマネージャー。
/// シーンに配置しなくても初回呼び出し時に自動生成されます。
/// </summary>
public class RumbleManager : MonoBehaviour
{
    private class ActiveRumble
    {
        public int Id;
        public GamepadRumbleAsset Asset;
        public float ElapsedTime;
        public float StrengthScale;
    }

    private static RumbleManager s_instance;
    private static bool s_isQuitting;

    private readonly List<ActiveRumble> m_activeRumbles = new List<ActiveRumble>();
    private int m_nextId = 1;
    private int m_lastPlayedId = -1;

    /// <summary>
    /// 全体の振動強度倍率（0.0 ~ 1.0）。オプション画面の振動設定などに使用します。
    /// </summary>
    public static float MasterStrength { get; set; } = 1f;

    private static RumbleManager Instance
    {
        get
        {
            if (s_isQuitting) return null;

            if (s_instance == null)
            {
                s_instance = FindFirstObjectByType<RumbleManager>();
                if (s_instance == null)
                {
                    var obj = new GameObject(nameof(RumbleManager));
                    s_instance = obj.AddComponent<RumbleManager>();
                }
            }
            return s_instance;
        }
    }

    private void Awake()
    {
        if (s_instance == null)
        {
            s_instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (s_instance != this)
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 振動を再生します。
    /// </summary>
    /// <param name="asset">振動データアセット</param>
    /// <param name="strengthScale">個別の強度倍率（距離減衰などに使用。通常は1.0）</param>
    /// <returns>個別停止用のハンドル</returns>
    public static RumbleHandle Play(GamepadRumbleAsset asset, float strengthScale = 1f)
    {
        if (asset == null || Instance == null) return default;
        return Instance.PlayInternal(asset, Mathf.Clamp01(strengthScale));
    }

    /// <summary>
    /// 指定IDの振動を停止します（RumbleHandle経由で呼ばれます）。
    /// </summary>
    internal static void Stop(int id)
    {
        if (s_instance == null) return;
        s_instance.m_activeRumbles.RemoveAll(r => r.Id == id);
    }

    /// <summary>
    /// 再生中のすべての振動を即座に強制停止します。
    /// </summary>
    public static void StopAll()
    {
        if (s_instance == null) return;
        s_instance.m_activeRumbles.Clear();
        SetMotorSpeedsSafe(0f, 0f);
    }

    private RumbleHandle PlayInternal(GamepadRumbleAsset asset, float strengthScale)
    {
        int id = m_nextId++;
        m_activeRumbles.Add(new ActiveRumble
        {
            Id = id,
            Asset = asset,
            ElapsedTime = 0f,
            StrengthScale = strengthScale
        });
        return new RumbleHandle(id);
    }

    private void Update()
    {
        if (m_activeRumbles.Count == 0)
        {
            SetMotorSpeedsSafe(0f, 0f);
            m_lastPlayedId = -1;
            return;
        }

        // ヒットストップ（Time.timeScale = 0）中でも振動できるよう unscaledDeltaTime を使用
        float dt = Time.unscaledDeltaTime;

        // 1. 時間経過の更新と、終了した振動の削除
        for (int i = m_activeRumbles.Count - 1; i >= 0; i--)
        {
            var r = m_activeRumbles[i];
            r.ElapsedTime += dt;

            if (r.Asset.Duration <= 0f)
            {
                if (!r.Asset.IsLoop)
                {
                    m_activeRumbles.RemoveAt(i);
                }
                continue;
            }

            if (r.ElapsedTime >= r.Asset.Duration)
            {
                if (r.Asset.IsLoop)
                {
                    r.ElapsedTime %= r.Asset.Duration;
                }
                else
                {
                    m_activeRumbles.RemoveAt(i);
                }
            }
        }

        if (m_activeRumbles.Count == 0)
        {
            SetMotorSpeedsSafe(0f, 0f);
            m_lastPlayedId = -1;
            return;
        }

        // 2. 最も優先度が高い振動を選出（同じ優先度なら後から再生された方を優先）
        ActiveRumble highest = m_activeRumbles[0];
        for (int i = 1; i < m_activeRumbles.Count; i++)
        {
            if (m_activeRumbles[i].Asset.Priority >= highest.Asset.Priority)
            {
                highest = m_activeRumbles[i];
            }
        }

        // 3. 別の振動に割り込まれた場合、復帰不可（CanResumeAfterInterrupt == false）の振動を破棄
        if (m_lastPlayedId != -1 && m_lastPlayedId != highest.Id)
        {
            m_activeRumbles.RemoveAll(r => r.Id != highest.Id && !r.Asset.CanResumeAfterInterrupt);
        }
        m_lastPlayedId = highest.Id;

        // 4. 減衰カーブを評価してモーターへ出力
        float t = highest.Asset.Duration > 0f
            ? Mathf.Clamp01(highest.ElapsedTime / highest.Asset.Duration)
            : 1f;
        float curveValue = highest.Asset.DampingCurve != null
            ? highest.Asset.DampingCurve.Evaluate(t)
            : 1f;
        float scale = curveValue * highest.StrengthScale * MasterStrength;

        float low = Mathf.Clamp01(highest.Asset.LowFrequencyStrength * scale);
        float high = Mathf.Clamp01(highest.Asset.HighFrequencyStrength * scale);

        SetMotorSpeedsSafe(low, high);
    }

    private static void SetMotorSpeedsSafe(float low, float high)
    {
        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(low, high);
        }
    }

    private void OnDisable()
    {
        SetMotorSpeedsSafe(0f, 0f);
    }

    private void OnApplicationQuit()
    {
        s_isQuitting = true;
        SetMotorSpeedsSafe(0f, 0f);
    }
}
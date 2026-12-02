using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 3D音響（AudioSource）と同様の距離減衰設定。
/// </summary>
[Serializable]
public struct Rumble3DSettings
{
    [Tooltip("0.0 = 2D（距離を無視）, 1.0 = 3D（距離で減衰）")]
    [Range(0f, 1f)]
    [SerializeField] private float m_spatialBlend;

    [Tooltip("距離による減衰カーブの種類")]
    [SerializeField] private AudioRolloffMode m_rolloffMode;

    [Tooltip("この距離以内は最大強度で振動します")]
    [Min(0.01f)]
    [SerializeField] private float m_minDistance;

    [Tooltip("この距離以上になると振動が0になります")]
    [Min(0.01f)]
    [SerializeField] private float m_maxDistance;

    [Tooltip("RolloffModeがCustomのときに使用する減衰カーブ（横軸0=距離0, 横軸1=MaxDistance）")]
    [SerializeField] private AnimationCurve m_customRolloffCurve;

    public float SpatialBlend => m_spatialBlend;
    public AudioRolloffMode RolloffMode => m_rolloffMode;
    public float MinDistance => m_minDistance;
    public float MaxDistance => m_maxDistance;

    /// <summary>距離減衰なし（2D）のデフォルト設定。</summary>
    public static Rumble3DSettings Default2D => new Rumble3DSettings
    {
        m_spatialBlend = 0f,
        m_rolloffMode = AudioRolloffMode.Logarithmic,
        m_minDistance = 1f,
        m_maxDistance = 30f,
        m_customRolloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f)
    };

    /// <summary>3D距離減衰ありのデフォルト設定。</summary>
    public static Rumble3DSettings Default3D => new Rumble3DSettings
    {
        m_spatialBlend = 1f,
        m_rolloffMode = AudioRolloffMode.Linear,
        m_minDistance = 8f,
        m_maxDistance = 40f,
        m_customRolloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f)
    };

    public void Validate()
    {
        m_minDistance = Mathf.Max(0.01f, m_minDistance);
        m_maxDistance = Mathf.Max(m_minDistance, m_maxDistance);
        if (m_customRolloffCurve == null || m_customRolloffCurve.length == 0)
        {
            m_customRolloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        }
    }

    /// <summary>
    /// 指定された距離における減衰倍率（0.0 ~ 1.0）を計算します。
    /// </summary>
    public float EvaluateAttenuation(float distance)
    {
        if (m_spatialBlend <= 0f) return 1f;

        float safeMin = Mathf.Max(0.01f, m_minDistance);
        float safeMax = Mathf.Max(safeMin, m_maxDistance);
        float attenuation3D;

        if (m_rolloffMode == AudioRolloffMode.Custom && m_customRolloffCurve != null)
        {
            float normalizedDist = Mathf.Clamp01(distance / safeMax);
            attenuation3D = Mathf.Clamp01(m_customRolloffCurve.Evaluate(normalizedDist));
        }
        else if (distance <= safeMin)
        {
            attenuation3D = 1f;
        }
        else if (distance >= safeMax)
        {
            attenuation3D = 0f;
        }
        else if (m_rolloffMode == AudioRolloffMode.Linear)
        {
            attenuation3D = 1f - Mathf.InverseLerp(safeMin, safeMax, distance);
        }
        else
        {
            float minRatio = safeMin / safeMax;
            float currentRatio = safeMin / distance;
            attenuation3D = Mathf.Clamp01((currentRatio - minRatio) / (1f - minRatio));
        }

        return Mathf.Lerp(1f, attenuation3D, m_spatialBlend);
    }
}

/// <summary>
/// 全コントローラー振動の再生およびRumbleNodeプールを管理します。
/// </summary>
public class RumbleManager : MonoBehaviour
{
    private const int DEFAULT_POOL_COUNT = 10;

    public static RumbleManager Instance { get; private set; }

    [Header("Rumble Resources")]
    [SerializeField] private RumbleDatabase m_database;

    [Header("ポーズ中も再生する振動カテゴリ")]
    [SerializeField] private bool m_keepSystemRumblePlayingDuringPause = true;

    [Header("強度設定（0?1）")]
    [Range(0f, 1f)][SerializeField] private float m_masterStrength = 1f;
    [Range(0f, 1f)][SerializeField] private float m_inGameStrength = 1f;
    [Range(0f, 1f)][SerializeField] private float m_systemStrength = 1f;

    private bool m_isInGameRumblePaused;
    private bool m_wasRumbling;
    private int m_nextPlayId = 1;
    private int m_lastPlayedId = -1;

    public bool IsInGameRumblePaused => m_isInGameRumblePaused;
    public float MasterStrength => m_masterStrength;

    private readonly List<RumbleNode> m_pool = new List<RumbleNode>();
    private readonly List<RumbleNode> m_activeNodes = new List<RumbleNode>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticFields()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializePool();
    }

    private void OnDisable()
    {
        if (Instance == this)
        {
            ResumeInGameRumble();
            StopMotorSafe();
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        ResumeInGameRumble();
        StopMotorSafe();
        Instance = null;
    }

    private void OnApplicationQuit()
    {
        StopMotorSafe();
    }

    public void PauseInGameRumble()
    {
        if (m_isInGameRumblePaused) return;

        foreach (RumbleNode node in m_activeNodes)
        {
            if (node == null) continue;
            node.SetIgnorePause(ShouldIgnorePause(node.Category));
        }

        m_isInGameRumblePaused = true;
    }

    public void ResumeInGameRumble()
    {
        if (!m_isInGameRumblePaused) return;
        m_isInGameRumblePaused = false;
    }

    /// <summary>
    /// 外部スクリプトから実行時に振動データを追加・上書き登録します。
    /// </summary>
    public void RegisterRumble(
        string id,
        GamepadRumbleAsset asset,
        RumbleCategory category = RumbleCategory.InGame,
        float baseStrength = 1f,
        Rumble3DSettings? spatialSettings = null)
    {
        if (m_database == null)
        {
            m_database = ScriptableObject.CreateInstance<RumbleDatabase>();
        }

        m_database.Register(id, asset, category, baseStrength, spatialSettings);
    }

    // --- 文字列ID指定での再生メソッド ---

    public RumblePlayHandle Play2D(string id) => Play2D(id, null);

    public RumblePlayHandle Play2D(string id, bool? loopOverride)
    {
        return PlayInternal(id, node => node.Play2D(), loopOverride);
    }

    public RumblePlayHandle Play2D(string id, bool? loopOverride, float initialStrengthMultiplier)
    {
        return PlayInternal(id, node => node.Play2D(), loopOverride, initialStrengthMultiplier);
    }

    public RumblePlayHandle Play3DAtPosition(string id, Vector3 position) => Play3DAtPosition(id, position, null);

    public RumblePlayHandle Play3DAtPosition(string id, Vector3 position, bool? loopOverride)
    {
        return PlayInternal(id, node => node.Play3DAtPosition(position), loopOverride);
    }

    public RumblePlayHandle Play3DFollowing(string id, Transform target) => Play3DFollowing(id, target, null);

    public RumblePlayHandle Play3DFollowing(string id, Transform target, bool? loopOverride)
    {
        if (target == null)
        {
            Debug.LogWarning("RumbleManager: 追従先Transformが設定されていません。");
            return null;
        }

        return PlayInternal(id, node => node.Play3DFollowing(target), loopOverride);
    }

    /// <summary>
    /// UnityEventから文字列IDで2D振動を再生します。
    /// </summary>
    public void Play2DFromEvent(string rumbleId)
    {
        if (string.IsNullOrEmpty(rumbleId)) return;
        Play2D(rumbleId);
    }

    // --- 既存の enum（RumbleID）指定での互換メソッド ---

    public RumblePlayHandle Play2D(RumbleID id) => Play2D(id, null);

    public RumblePlayHandle Play2D(RumbleID id, bool? loopOverride)
    {
        if (id == RumbleID.None) return null;
        return Play2D(id.ToString(), loopOverride);
    }

    public RumblePlayHandle Play2D(RumbleID id, bool? loopOverride, float initialStrengthMultiplier)
    {
        if (id == RumbleID.None) return null;
        return Play2D(id.ToString(), loopOverride, initialStrengthMultiplier);
    }

    public RumblePlayHandle Play3DAtPosition(RumbleID id, Vector3 position) => Play3DAtPosition(id, position, null);

    public RumblePlayHandle Play3DAtPosition(RumbleID id, Vector3 position, bool? loopOverride)
    {
        if (id == RumbleID.None) return null;
        return Play3DAtPosition(id.ToString(), position, loopOverride);
    }

    public RumblePlayHandle Play3DFollowing(RumbleID id, Transform target) => Play3DFollowing(id, target, null);

    public RumblePlayHandle Play3DFollowing(RumbleID id, Transform target, bool? loopOverride)
    {
        if (id == RumbleID.None) return null;
        return Play3DFollowing(id.ToString(), target, loopOverride);
    }

    public void Play2DFromEvent(int rumbleId)
    {
        if (!Enum.IsDefined(typeof(RumbleID), rumbleId))
        {
            Debug.LogWarning($"[RumbleManager] 存在しないRumbleIDです: {rumbleId}", this);
            return;
        }

        Play2D((RumbleID)rumbleId);
    }

    // --- Asset直接指定での再生メソッド（RumbleSource用） ---

    public RumblePlayHandle PlayAttached(
        GamepadRumbleAsset asset,
        Transform target,
        Rumble3DSettings spatialSettings,
        float strengthMultiplier = 1f,
        RumbleCategory category = RumbleCategory.InGame)
    {
        if (asset == null) return null;

        RumbleDatabase.RumbleData tempData = new RumbleDatabase.RumbleData
        {
            m_asset = asset,
            m_category = category,
            m_baseStrength = 1f,
            m_spatialSettings = spatialSettings
        };

        RumbleNode node = GetAvailableNode();
        node.Setup(m_nextPlayId++, tempData, ReturnNodeToPool);
        node.SetIgnorePause(ShouldIgnorePause(category));
        node.SetStrengthMultiplier(strengthMultiplier);

        RumblePlayHandle handle = new RumblePlayHandle(node);
        node.SetPlaybackFinishedCallback(handle.NotifyFinished);

        if (target != null)
        {
            node.Play3DFollowing(target);
        }
        else
        {
            node.Play2D();
        }

        return handle;
    }

    public void Stop3DFollowing(Transform target)
    {
        if (target == null) return;

        for (int i = m_activeNodes.Count - 1; i >= 0; i--)
        {
            RumbleNode node = m_activeNodes[i];
            if (node != null && node.FollowTarget == target)
            {
                node.StopAndReturnToPool();
            }
        }
    }

    public void StopAllInGameRumbles()
    {
        for (int i = m_activeNodes.Count - 1; i >= 0; i--)
        {
            RumbleNode node = m_activeNodes[i];
            if (node != null && node.Category == RumbleCategory.InGame)
            {
                node.StopAndReturnToPool();
            }
        }
    }

    public void StopAll()
    {
        for (int i = m_activeNodes.Count - 1; i >= 0; i--)
        {
            m_activeNodes[i]?.StopAndReturnToPool();
        }
        StopMotorSafe();
    }

    public void SetMasterStrength(float strength0to1)
    {
        m_masterStrength = Mathf.Clamp01(strength0to1);
    }

    public void SetStrength(RumbleCategory category, float strength0to1)
    {
        float value = Mathf.Clamp01(strength0to1);
        switch (category)
        {
            case RumbleCategory.InGame:
                m_inGameStrength = value;
                break;
            case RumbleCategory.System:
                m_systemStrength = value;
                break;
        }
    }

    public void SetInGameRumbleStrength(float strength) => SetStrength(RumbleCategory.InGame, strength);
    public void SetSystemRumbleStrength(float strength) => SetStrength(RumbleCategory.System, strength);

    private RumblePlayHandle PlayInternal(
        string id,
        Action<RumbleNode> playAction,
        bool? loopOverride,
        float initialStrengthMultiplier = 1.0f)
    {
        if (string.IsNullOrEmpty(id)) return null;

        if (m_database == null)
        {
            Debug.LogError("RumbleManager: RumbleDatabaseが未設定です。");
            return null;
        }

        RumbleDatabase.RumbleData data = m_database.GetRumbleData(id);
        if (data == null || data.m_asset == null)
        {
            Debug.LogWarning($"RumbleManager: 振動ID \"{id}\" が見つからないか、GamepadRumbleAssetがありません。");
            return null;
        }

        RumbleNode node = GetAvailableNode();
        node.Setup(m_nextPlayId++, data, ReturnNodeToPool);
        node.SetIgnorePause(ShouldIgnorePause(data.m_category));
        if (loopOverride.HasValue) node.SetLoop(loopOverride.Value);
        node.SetStrengthMultiplier(initialStrengthMultiplier);

        RumblePlayHandle handle = new RumblePlayHandle(node);
        node.SetPlaybackFinishedCallback(handle.NotifyFinished);
        playAction(node);
        return handle;
    }

    private void Update()
    {
        if (m_activeNodes.Count == 0)
        {
            StopMotorIfNeeded();
            m_lastPlayedId = -1;
            return;
        }

        float dt = Time.unscaledDeltaTime;
        bool hasListener = RumbleListener.TryGetPosition(out Vector3 listenerPos);

        for (int i = m_activeNodes.Count - 1; i >= 0; i--)
        {
            RumbleNode node = m_activeNodes[i];

            if (m_isInGameRumblePaused && !node.IgnorePause)
            {
                continue;
            }

            node.ElapsedTime += dt;

            if (node.Asset.Duration <= 0f)
            {
                if (!node.IsLoop)
                {
                    node.StopAndReturnToPool();
                    continue;
                }
            }
            else if (node.ElapsedTime >= node.Asset.Duration)
            {
                if (node.IsLoop)
                {
                    node.ElapsedTime %= node.Asset.Duration;
                }
                else
                {
                    node.StopAndReturnToPool();
                    continue;
                }
            }

            if (node.IsSpatial && hasListener)
            {
                if (node.FollowTarget != null)
                {
                    node.WorldPosition = node.FollowTarget.position;
                }
                float distance = Vector3.Distance(listenerPos, node.WorldPosition);
                node.CurrentAttenuation = node.SpatialSettings.EvaluateAttenuation(distance);
            }
            else
            {
                node.CurrentAttenuation = 1f;
            }
        }

        RumbleNode highest = null;
        for (int i = 0; i < m_activeNodes.Count; i++)
        {
            RumbleNode candidate = m_activeNodes[i];
            if (m_isInGameRumblePaused && !candidate.IgnorePause) continue;
            if (candidate.CurrentAttenuation <= 0.0001f) continue;

            if (highest == null || candidate.Asset.Priority >= highest.Asset.Priority)
            {
                highest = candidate;
            }
        }

        if (highest == null)
        {
            StopMotorIfNeeded();
            m_lastPlayedId = -1;
            return;
        }

        if (m_lastPlayedId != -1 && m_lastPlayedId != highest.PlayId)
        {
            for (int i = m_activeNodes.Count - 1; i >= 0; i--)
            {
                RumbleNode node = m_activeNodes[i];
                if (node.PlayId == highest.PlayId) continue;
                if (m_isInGameRumblePaused && !node.IgnorePause) continue;
                if (!node.Asset.CanResumeAfterInterrupt)
                {
                    node.StopAndReturnToPool();
                }
            }
        }
        m_lastPlayedId = highest.PlayId;

        float t = highest.Asset.Duration > 0f
            ? Mathf.Clamp01(highest.ElapsedTime / highest.Asset.Duration)
            : 1f;
        float curveValue = highest.Asset.DampingCurve != null
            ? highest.Asset.DampingCurve.Evaluate(t)
            : 1f;

        float categoryStrength = GetCategoryStrength(highest.Category);
        float scale = curveValue * highest.CurrentAttenuation * highest.BaseStrength * highest.StrengthMultiplier * categoryStrength * m_masterStrength;

        float low = Mathf.Clamp01(highest.Asset.LowFrequencyStrength * scale);
        float high = Mathf.Clamp01(highest.Asset.HighFrequencyStrength * scale);

        m_wasRumbling = true;
        SetMotorSpeedsSafe(low, high);
    }

    private bool ShouldIgnorePause(RumbleCategory category)
    {
        return category switch
        {
            RumbleCategory.System => m_keepSystemRumblePlayingDuringPause,
            _ => false,
        };
    }

    private float GetCategoryStrength(RumbleCategory category)
    {
        return category switch
        {
            RumbleCategory.InGame => m_inGameStrength,
            RumbleCategory.System => m_systemStrength,
            _ => 1f,
        };
    }

    private void InitializePool()
    {
        for (int i = 0; i < DEFAULT_POOL_COUNT; i++)
        {
            m_pool.Add(new RumbleNode());
        }
    }

    private RumbleNode GetAvailableNode()
    {
        foreach (RumbleNode node in m_pool)
        {
            if (!node.IsActive)
            {
                m_activeNodes.Add(node);
                return node;
            }
        }

        RumbleNode created = new RumbleNode();
        m_pool.Add(created);
        m_activeNodes.Add(created);
        return created;
    }

    private void ReturnNodeToPool(RumbleNode node)
    {
        m_activeNodes.Remove(node);
    }

    private void StopMotorIfNeeded()
    {
        if (m_wasRumbling)
        {
            StopMotorSafe();
        }
    }

    private void StopMotorSafe()
    {
        m_wasRumbling = false;
        SetMotorSpeedsSafe(0f, 0f);
    }

    private static void SetMotorSpeedsSafe(float low, float high)
    {
        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(low, high);
        }
    }
}
using System;
using UnityEngine;

/// <summary>
/// 1件の振動再生状態を保持するプール用ノード（AudioSourceNode 相当）。
/// </summary>
internal sealed class RumbleNode
{
    private Action<RumbleNode> m_returnToPoolCallback;
    private Action m_playbackFinishedCallback;

    public int PlayId { get; private set; }
    public bool IsActive { get; private set; }
    public RumbleCategory Category { get; private set; }
    public GamepadRumbleAsset Asset { get; private set; }
    public float BaseStrength { get; private set; }
    public float StrengthMultiplier { get; private set; }
    public bool IsLoop { get; private set; }
    public bool IgnorePause { get; private set; }
    public float ElapsedTime { get; set; }

    // 3D空間計算用
    public bool IsSpatial { get; private set; }
    public Transform FollowTarget { get; private set; }
    public Vector3 WorldPosition { get; set; }
    public Rumble3DSettings SpatialSettings { get; private set; }
    public float CurrentAttenuation { get; set; } = 1f;

    public void Setup(int playId, RumbleDatabase.RumbleData data, Action<RumbleNode> returnCallback)
    {
        PlayId = playId;
        Category = data.m_category;
        Asset = data.m_asset;
        BaseStrength = Mathf.Clamp01(data.m_baseStrength);
        StrengthMultiplier = 1f;
        IsLoop = data.m_asset.IsLoop;
        SpatialSettings = data.m_spatialSettings;
        ElapsedTime = 0f;
        CurrentAttenuation = 1f;
        m_returnToPoolCallback = returnCallback;
        m_playbackFinishedCallback = null;
        IsActive = true;
    }

    public void SetIgnorePause(bool ignore) => IgnorePause = ignore;
    public void SetLoop(bool loop) => IsLoop = loop;
    public void SetStrengthMultiplier(float multiplier) => StrengthMultiplier = Mathf.Clamp01(multiplier);
    public void SetPlaybackFinishedCallback(Action callback) => m_playbackFinishedCallback = callback;

    public void Play2D()
    {
        IsSpatial = false;
        FollowTarget = null;
        WorldPosition = Vector3.zero;
    }

    public void Play3DAtPosition(Vector3 position)
    {
        IsSpatial = SpatialSettings.SpatialBlend > 0f;
        FollowTarget = null;
        WorldPosition = position;
    }

    public void Play3DFollowing(Transform target)
    {
        IsSpatial = SpatialSettings.SpatialBlend > 0f;
        FollowTarget = target;
        WorldPosition = target != null ? target.position : Vector3.zero;
    }

    public void StopAndReturnToPool()
    {
        if (!IsActive) return;

        IsActive = false;
        var finished = m_playbackFinishedCallback;
        var returnToPool = m_returnToPoolCallback;

        m_playbackFinishedCallback = null;
        m_returnToPoolCallback = null;
        FollowTarget = null;
        Asset = null;

        finished?.Invoke();
        returnToPool?.Invoke(this);
    }
}
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// START・LOOP・ENDの複数音声をDSP時刻で同期させる再生ハンドルです。
/// 各段階は複数のAudioSourceを同時に再生し、一括で停止・追従します。
/// </summary>
public sealed class AudioSequentialHandle
{
    private enum PlaybackState
    {
        IDLE,
        STARTING,
        LOOPING,
        ENDING
    }

    // シーケンス設定と発生地点。
    private readonly AudioSequentialAsset m_asset;
    private Transform m_emissionPoint;
    private readonly Vector3 m_fixedPosition;
    private readonly AudioSequentialSpatialMode m_spatialMode;

    // 各段階で鳴らしている音声を個別に保持します。
    private readonly List<AudioPlayHandle> m_startHandles = new List<AudioPlayHandle>();
    private readonly List<AudioPlayHandle> m_loopHandles = new List<AudioPlayHandle>();
    private readonly List<AudioPlayHandle> m_endHandles = new List<AudioPlayHandle>();

    private Coroutine m_endTransitionCoroutine;
    private PlaybackState m_state = PlaybackState.IDLE;

    // Controller側から適用するシーケンス全体の音量倍率。
    // START/LOOP/END内部の補間とは独立して管理します。
    private float m_sequenceVolumeMultiplier = 1.0f;

    // Sequence内部で使用する各段階の相対音量。
    private float m_startStageVolumeMultiplier = 1.0f;
    private float m_loopStageVolumeMultiplier = 1.0f;
    private float m_endStageVolumeMultiplier = 1.0f;

    /// <summary>シーケンス全体が終了した際に通知します。</summary>
    public event Action<AudioSequentialHandle> Finished;

    /// <summary>シーケンスが動作中かを取得します。</summary>
    public bool IsActive => m_state != PlaybackState.IDLE;

    /// <summary>ENDへの切り替え中かを取得します。</summary>
    public bool IsStopping => m_state == PlaybackState.ENDING;

    /// <summary>設定された再生方式で音声セットを作成します。</summary>
    internal AudioSequentialHandle(AudioSequentialAsset asset, Transform emissionPoint)
        : this(asset,
            asset != null ? asset.SpatialMode : AudioSequentialSpatialMode.TWO_DIMENSIONAL,
            emissionPoint, emissionPoint != null ? emissionPoint.position : Vector3.zero)
    {
    }

    /// <summary>固定位置3D再生する音声セットを作成します。</summary>
    internal AudioSequentialHandle(AudioSequentialAsset asset, Vector3 position)
        : this(asset, AudioSequentialSpatialMode.THREE_DIMENSIONAL_AT_POSITION, null, position)
    {
    }

    /// <summary>再生方式と発生位置を指定して音声セットを作成します。</summary>
    internal AudioSequentialHandle(AudioSequentialAsset asset, AudioSequentialSpatialMode spatialMode,
        Transform emissionPoint, Vector3 position)
    {
        m_asset = asset;
        m_spatialMode = spatialMode;
        m_emissionPoint = emissionPoint;
        m_fixedPosition = position;
    }

    /// <summary>
    /// STARTの全音声を同時に予約し、最も長いSTARTの終端からLOOPを開始します。
    /// </summary>
    /// <returns>true：再生開始成功。false：設定不正または再生失敗。</returns>
    internal bool Begin()
    {
        AudioManager manager = AudioManager.Instance;
        if (m_asset == null || manager == null || !manager.isActiveAndEnabled ||
            m_state != PlaybackState.IDLE)
        {
            return false;
        }

        ResetVolumeMultipliers();

        IReadOnlyList<AudioID> loopIDs = m_asset.LoopAudioIDs;
        if (!HasValidIds(loopIDs))
        {
            Debug.LogWarning("[AudioSequentialHandle] LOOPには有効なAudioIDが1個以上必要です。");
            return false;
        }

        if (!m_asset.HasStartAudio)
        {
            // STARTを使わない場合は、LOOPレイヤーを同時に直ちに開始します。
            m_state = PlaybackState.LOOPING;
            if (!PlayStageNow(loopIDs, m_loopHandles, true))
            {
                FinishSequence();
                return false;
            }

            Subscribe(m_loopHandles, OnLoopFinished);
            return true;
        }

        IReadOnlyList<AudioID> startIDs = m_asset.StartAudioIDs;
        if (!HasValidIds(startIDs))
        {
            Debug.LogWarning("[AudioSequentialHandle] STARTが有効ですが音声が未登録です。");
            return false;
        }

        // START全レイヤーの尺を調べ、最長クリップに合わせてLOOPの開始時刻を決めます。
        double startDuration = 0.0;
        foreach (AudioID id in startIDs)
        {
            if (!manager.TryGetClipDuration(id, out double clipDuration))
            {
                Debug.LogWarning($"[AudioSequentialHandle] STARTの長さを取得できません: {id}");
                return false;
            }

            startDuration = Math.Max(startDuration, clipDuration);
        }

        double startDspTime = AudioSettings.dspTime + m_asset.ScheduleLeadSeconds;
        double loopDspTime = startDspTime + startDuration;
        m_state = PlaybackState.STARTING;

        // すべてのSTARTとLOOPを先に予約します。途中で失敗したら一括で取り消します。
        if (!PlayStageScheduled(startIDs, m_startHandles, startDspTime, false) ||
            !PlayStageScheduled(loopIDs, m_loopHandles, loopDspTime, true))
        {
            Debug.LogWarning("[AudioSequentialHandle] START/LOOPの予約に失敗しました。");
            FinishSequence();
            return false;
        }

        Subscribe(m_startHandles, OnStartFinished);
        Subscribe(m_loopHandles, OnLoopFinished);
        return true;
    }

    /// <summary>
    /// STARTを再生せず、LOOP段階からシーケンスを開始します。
    /// 他の継続音からクロスフェードする場合に使用します。
    /// </summary>
    /// <param name="initialVolumeMultiplier">
    /// LOOPの開始音量倍率（0～1）。
    /// </param>
    /// <returns>
    /// true：LOOPからの再生開始に成功しました。
    /// false：設定不正または再生失敗です。
    /// </returns>
    internal bool BeginFromLoop(
        float initialVolumeMultiplier = 1.0f)
    {
        AudioManager manager =
            AudioManager.Instance;

        if (m_asset == null ||
            manager == null ||
            !manager.isActiveAndEnabled ||
            m_state != PlaybackState.IDLE)
        {
            return false;
        }

        ResetVolumeMultipliers();

        m_sequenceVolumeMultiplier =
            Mathf.Clamp01(
                initialVolumeMultiplier);

        IReadOnlyList<AudioID> loopIDs =
            m_asset.LoopAudioIDs;

        if (!HasValidIds(loopIDs))
        {
            Debug.LogWarning(
                "[AudioSequentialHandle] LOOPには有効なAudioIDが1個以上必要です。");

            return false;
        }

        double loopDspTime =
            AudioSettings.dspTime +
            m_asset.ScheduleLeadSeconds;

        m_state =
            PlaybackState.LOOPING;

        if (!PlayStageScheduled(
                loopIDs,
                m_loopHandles,
                loopDspTime,
                true,
                GetCombinedVolumeMultiplier(
                    m_loopStageVolumeMultiplier)))
        {
            FinishSequence();
            return false;
        }

        Subscribe(
            m_loopHandles,
            OnLoopFinished);

        return true;
    }

    /// <summary>START・LOOPの各レイヤーをフェードさせ、END全レイヤーへ移行します。</summary>
    public void Stop()
    {
        if (m_state == PlaybackState.IDLE || m_state == PlaybackState.ENDING) return;

        AudioManager manager = AudioManager.Instance;
        if (m_asset == null || !m_asset.HasEndAudio ||
            !HasValidIds(m_asset.EndAudioIDs) ||
            manager == null || !manager.isActiveAndEnabled)
        {
            // Coroutineが動かない状況ではEND予約を試みません。
            StopImmediate();
            return;
        }

        double endDspTime = AudioSettings.dspTime + m_asset.ScheduleLeadSeconds;
        float crossfade =
            m_asset.EndCrossfadeSeconds;

        m_endStageVolumeMultiplier =
            crossfade > 0.0f
                ? 0.0f
                : 1.0f;

        if (!PlayStageScheduled(
                m_asset.EndAudioIDs,
                m_endHandles,
                endDspTime,
                false,
                GetCombinedVolumeMultiplier(
                    m_endStageVolumeMultiplier)))
        {
            Debug.LogWarning("[AudioSequentialHandle] ENDの予約に失敗したため即時停止します。");
            StopImmediate();
            return;
        }

        m_state = PlaybackState.ENDING;
        Subscribe(m_endHandles, OnEndFinished);

        // AudioManagerがアクティブなときだけクロスフェードを開始します。
        m_endTransitionCoroutine = manager.StartCoroutine(CrossfadeToEnd(endDspTime, crossfade));
    }

    /// <summary>ENDを鳴らさず、予約音声を含む全レイヤーを即停止します。</summary>
    public void StopImmediate()
    {
        FinishSequence();
    }

    /// <summary>
    /// シーケンス全体へ外側の音量倍率を適用します。
    /// START/LOOP/END内部の補間倍率とは乗算して反映します。
    /// </summary>
    /// <param name="multiplier">シーケンス全体の倍率（0～1）。</param>
    public void SetVolumeMultiplier(
        float multiplier)
    {
        m_sequenceVolumeMultiplier =
            Mathf.Clamp01(
                multiplier);

        ApplyCurrentVolumes();
    }

    /// <summary>現在有効な全レイヤーの追従先Transformを変更します。</summary>
    /// <param name="newTarget">新しい追従先。</param>
    /// <returns>true：変更成功。false：再生停止中、または追従再生以外。</returns>
    public bool ChangeFollowTarget(Transform newTarget)
    {
        if (m_state == PlaybackState.IDLE ||
            m_spatialMode != AudioSequentialSpatialMode.THREE_DIMENSIONAL_FOLLOWING ||
            newTarget == null)
        {
            return false;
        }

        m_emissionPoint = newTarget;
        ChangeTargets(m_startHandles, newTarget);
        ChangeTargets(m_loopHandles, newTarget);
        ChangeTargets(m_endHandles, newTarget);
        return true;
    }

    /// <summary>音声ID一覧の入力が有効かを確認します。</summary>
    private static bool HasValidIds(IReadOnlyList<AudioID> audioIDs)
    {
        if (audioIDs == null || audioIDs.Count == 0) return false;

        foreach (AudioID id in audioIDs)
        {
            if (id == AudioID.None) return false;
        }

        return true;
    }

    /// <summary>複数音声を即再生します。失敗した場合は呼び出し側が全停止します。</summary>
    private bool PlayStageNow(IReadOnlyList<AudioID> ids, List<AudioPlayHandle> handles, bool loop)
    {
        foreach (AudioID id in ids)
        {
            AudioPlayHandle handle = PlayStageNow(id, loop);
            if (handle == null || !handle.IsActive) return false;
            handles.Add(handle);
        }

        return true;
    }

    /// <summary>すべての音声を指定DSP時刻に予約します。</summary>
    private bool PlayStageScheduled(IReadOnlyList<AudioID> ids, List<AudioPlayHandle> handles,
        double dspTime, bool loop, float volumeMultiplier = 1.0f)
    {
        foreach (AudioID id in ids)
        {
            AudioPlayHandle handle = PlayStageScheduled(id, dspTime, loop, volumeMultiplier);
            if (handle == null || !handle.IsActive) return false;
            handles.Add(handle);
        }

        return true;
    }

    /// <summary>有効なレイヤーに再生終了通知を登録します。</summary>
    private static void Subscribe(List<AudioPlayHandle> handles, Action<AudioPlayHandle, bool> callback)
    {
        foreach (AudioPlayHandle handle in handles)
        {
            handle.Finished += callback;
        }
    }

    /// <summary>各レイヤーの終了音量と旧音量をDSP時刻に合わせて補間します。</summary>
    private IEnumerator CrossfadeToEnd(double endDspTime, float duration)
    {
        // ENDが開始されるまでは旧段階の音声を維持します。
        while (m_state == PlaybackState.ENDING && HasActiveHandle(m_endHandles) &&
            AudioSettings.dspTime < endDspTime)
        {
            yield return null;
        }

        if (m_state != PlaybackState.ENDING || !HasActiveHandle(m_endHandles))
        {
            yield break;
        }

        if (duration > 0.0f)
        {
            while (m_state == PlaybackState.ENDING && HasActiveHandle(m_endHandles))
            {
                float progress =
                    Mathf.Clamp01(
                        (float)(
                            (AudioSettings.dspTime -
                             endDspTime) /
                            duration));

                SetEndStageVolumeMultiplier(
                    progress);

                SetStartStageVolumeMultiplier(
                    1.0f - progress);

                SetLoopStageVolumeMultiplier(
                    1.0f - progress);

                if (progress >= 1.0f) break;
                yield return null;
            }
        }

        if (m_state != PlaybackState.ENDING) yield break;

        // END段階を最大まで上げた後、旧段階の音声を解放します。
        SetEndStageVolumeMultiplier(
            1.0f);

        StopStage(m_startHandles, OnStartFinished);
        StopStage(m_loopHandles, OnLoopFinished);
        m_endTransitionCoroutine = null;
    }

    /// <summary>リスト内に1つでも有効な音声があるか確認します。</summary>
    private static bool HasActiveHandle(List<AudioPlayHandle> handles)
    {
        foreach (AudioPlayHandle handle in handles)
        {
            if (handle != null && handle.IsActive) return true;
        }

        return false;
    }

    /// <summary>
    /// Sequence全体倍率と各段階倍率を現在の再生へ反映します。
    /// </summary>
    private void ApplyCurrentVolumes()
    {
        ApplyVolumes(
            m_startHandles,
            m_startStageVolumeMultiplier);

        ApplyVolumes(
            m_loopHandles,
            m_loopStageVolumeMultiplier);

        ApplyVolumes(
            m_endHandles,
            m_endStageVolumeMultiplier);
    }

    /// <summary>
    /// START段階の内部音量倍率を更新します。
    /// </summary>
    private void SetStartStageVolumeMultiplier(
        float multiplier)
    {
        m_startStageVolumeMultiplier =
            Mathf.Clamp01(
                multiplier);

        ApplyVolumes(
            m_startHandles,
            m_startStageVolumeMultiplier);
    }

    /// <summary>
    /// LOOP段階の内部音量倍率を更新します。
    /// </summary>
    private void SetLoopStageVolumeMultiplier(
        float multiplier)
    {
        m_loopStageVolumeMultiplier =
            Mathf.Clamp01(
                multiplier);

        ApplyVolumes(
            m_loopHandles,
            m_loopStageVolumeMultiplier);
    }

    /// <summary>
    /// END段階の内部音量倍率を更新します。
    /// </summary>
    private void SetEndStageVolumeMultiplier(
        float multiplier)
    {
        m_endStageVolumeMultiplier =
            Mathf.Clamp01(
                multiplier);

        ApplyVolumes(
            m_endHandles,
            m_endStageVolumeMultiplier);
    }

    /// <summary>
    /// 指定段階へ「段階倍率 × Sequence全体倍率」を適用します。
    /// </summary>
    private void ApplyVolumes(
        List<AudioPlayHandle> handles,
        float stageMultiplier)
    {
        float combinedMultiplier =
            GetCombinedVolumeMultiplier(
                stageMultiplier);

        foreach (AudioPlayHandle handle in handles)
        {
            if (handle != null &&
                handle.IsActive)
            {
                handle.SetVolumeMultiplier(
                    combinedMultiplier);
            }
        }
    }

    /// <summary>
    /// Sequence全体倍率と段階倍率を乗算します。
    /// </summary>
    private float GetCombinedVolumeMultiplier(
        float stageMultiplier)
    {
        return Mathf.Clamp01(
            m_sequenceVolumeMultiplier *
            Mathf.Clamp01(
                stageMultiplier));
    }

    /// <summary>
    /// Sequence再生開始時の音量倍率を初期値へ戻します。
    /// </summary>
    private void ResetVolumeMultipliers()
    {
        m_sequenceVolumeMultiplier = 1.0f;
        m_startStageVolumeMultiplier = 1.0f;
        m_loopStageVolumeMultiplier = 1.0f;
        m_endStageVolumeMultiplier = 1.0f;
    }

    /// <summary>すべての音声の追従先を一括変更します。</summary>
    private static void ChangeTargets(List<AudioPlayHandle> handles, Transform target)
    {
        foreach (AudioPlayHandle handle in handles)
        {
            if (handle != null && handle.IsActive) handle.ChangeFollowTarget(target);
        }
    }

    /// <summary>STARTがすべて終了した時点でLOOP段階に進みます。</summary>
    private void OnStartFinished(AudioPlayHandle handle, bool completedNaturally)
    {
        if (!m_startHandles.Remove(handle)) return;
        handle.Finished -= OnStartFinished;

        if (m_state == PlaybackState.ENDING) return;
        if (!completedNaturally || !HasActiveHandle(m_loopHandles))
        {
            FinishSequence();
            return;
        }

        if (m_startHandles.Count == 0)
        {
            m_state = PlaybackState.LOOPING;
        }
    }

    /// <summary>LOOP全レイヤーが外部終了した場合はシーケンスも終了します。</summary>
    private void OnLoopFinished(AudioPlayHandle handle, bool completedNaturally)
    {
        if (!m_loopHandles.Remove(handle)) return;
        handle.Finished -= OnLoopFinished;

        if (m_state != PlaybackState.ENDING && m_loopHandles.Count == 0)
        {
            FinishSequence();
        }
    }

    /// <summary>ENDの最長レイヤーが終了するまでシーケンスを保持します。</summary>
    private void OnEndFinished(AudioPlayHandle handle, bool completedNaturally)
    {
        if (!m_endHandles.Remove(handle)) return;
        handle.Finished -= OnEndFinished;

        if (m_endHandles.Count == 0)
        {
            FinishSequence();
        }
    }

    /// <summary>音声の空間方式に応じた即時再生を行います。</summary>
    private AudioPlayHandle PlayStageNow(AudioID id, bool loop)
    {
        AudioManager manager = AudioManager.Instance;
        if (manager == null) return null;

        switch (m_spatialMode)
        {
            case AudioSequentialSpatialMode.THREE_DIMENSIONAL_AT_POSITION:
                return manager.Play3DAtPosition(id, m_fixedPosition, loop);

            case AudioSequentialSpatialMode.THREE_DIMENSIONAL_FOLLOWING:
                return m_emissionPoint != null
                    ? manager.Play3DFollowing(id, m_emissionPoint, loop)
                    : null;

            default:
                return manager.Play2D(id, loop);
        }
    }

    /// <summary>音声の空間方式に応じたDSP予約再生を行います。</summary>
    private AudioPlayHandle PlayStageScheduled(AudioID id, double dspTime, bool loop,
        float volumeMultiplier = 1.0f)
    {
        AudioManager manager = AudioManager.Instance;
        if (manager == null) return null;

        switch (m_spatialMode)
        {
            case AudioSequentialSpatialMode.THREE_DIMENSIONAL_AT_POSITION:
                return manager.PlayScheduled3DAtPosition(id, m_fixedPosition, dspTime, loop, volumeMultiplier);

            case AudioSequentialSpatialMode.THREE_DIMENSIONAL_FOLLOWING:
                return m_emissionPoint != null
                    ? manager.PlayScheduled3DFollowing(
                        id, m_emissionPoint, dspTime, loop, volumeMultiplier)
                    : null;

            default:
                return manager.PlayScheduled2D(id, dspTime, loop, volumeMultiplier);
        }
    }

    /// <summary>該当段階の終了通知を解除して全音声を停止します。</summary>
    private static void StopStage(List<AudioPlayHandle> handles,
        Action<AudioPlayHandle, bool> onFinished)
    {
        foreach (AudioPlayHandle handle in handles)
        {
            if (handle == null) continue;
            handle.Finished -= onFinished;
            if (handle.IsActive) handle.Stop();
        }

        handles.Clear();
    }

    /// <summary>全段階を解放し、終了イベントを一度だけ通知します。</summary>
    private void FinishSequence()
    {
        if (m_state == PlaybackState.IDLE) return;
        m_state = PlaybackState.IDLE;

        AudioManager manager = AudioManager.Instance;
        if (m_endTransitionCoroutine != null)
        {
            if (manager != null) manager.StopCoroutine(m_endTransitionCoroutine);
            m_endTransitionCoroutine = null;
        }

        StopStage(m_startHandles, OnStartFinished);
        StopStage(m_loopHandles, OnLoopFinished);
        StopStage(m_endHandles, OnEndFinished);

        Action<AudioSequentialHandle> finishedAction = Finished;
        Finished = null;
        finishedAction?.Invoke(this);
    }
}
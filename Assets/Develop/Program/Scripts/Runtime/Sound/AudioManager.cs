using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 全音声の再生およびAudioSourceプールを管理します。
/// </summary>
public class AudioManager : MonoBehaviour
{
    private const int DEFAULT_POOL_COUNT = 10;
    private const float MIN_VOLUME_THRESHOLD = 0.001f;
    private const float MIN_VOLUME_DB = -80.0f;
    private const float DECIBEL_MULTIPLIER = 20.0f;

#if UNITY_EDITOR
    [SerializeField, Header("音声診断（Editor限定）")]
    private bool m_enablePlaybackDiagnostics = false;
#endif

    /// <summary>
    /// Editor内の音声診断ログが有効か取得します。
    /// </summary>
    internal static bool IsPlaybackDiagnosticsEnabled
    {
        get
        {
#if UNITY_EDITOR
            return Instance != null && Instance.m_enablePlaybackDiagnostics;
#else
            return false;
#endif
        }
    }

    /// <summary>
    /// 共通の音声管理者を取得します。
    /// </summary>
    public static AudioManager Instance { get; private set; }

    [Header("Audio Resources")]
    [SerializeField] private SoundDatabase m_database;
    [SerializeField] private AudioSourceNode m_nodePrefab;

    [Header("Audio Mixer Groups")]
    [SerializeField] private AudioMixer m_audioMixer;
    [SerializeField] private AudioMixerGroup m_bgmGroup;
    [SerializeField] private AudioMixerGroup m_seInGameGroup;
    [SerializeField] private AudioMixerGroup m_seSystemGroup;
    [SerializeField] private AudioMixerGroup m_sePlayerGroup;
    [SerializeField] private AudioMixerGroup m_voiceGroup;
    [SerializeField] private AudioMixerGroup m_id1;
    [SerializeField] private AudioMixerGroup m_id2;
    [SerializeField] private AudioMixerGroup m_id3;
    [SerializeField] private AudioMixerGroup m_id4;
    [SerializeField] private AudioMixerGroup m_id5;

    [Header("ポーズ中も再生する音声カテゴリ")]
    [SerializeField] private bool m_keepBgmPlayingDuringPause = true;
    [SerializeField] private bool m_keepSystemSePlayingDuringPause = true;
    [SerializeField] private bool m_keepVoicePlayingDuringPause = false;

    // AudioListener.pauseをこのマネージャーで管理します。
    private bool m_isInGameAudioPaused;

    /// <summary>
    /// インゲーム音声を一時停止しているか取得します。
    /// </summary>
    public bool IsInGameAudioPaused => m_isInGameAudioPaused;

    // AudioSourceの再利用と現在再生中のノード
    private readonly List<AudioSourceNode> m_pool = new List<AudioSourceNode>();
    private readonly List<AudioSourceNode> m_activeNodes = new List<AudioSourceNode>();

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
        // 無効化後にAudioListener.pauseが残ることを防止します。
        if (Instance == this) ResumeInGameAudio();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        ResumeInGameAudio();
        Instance = null;
    }

    /// <summary>
    /// インゲーム音声を一時停止します。DSP予約再生も停止中の時刻を維持します。
    /// </summary>
    public void PauseInGameAudio()
    {
        if (m_isInGameAudioPaused) return;

        // 再生済みのノードにもカテゴリ別の除外設定を反映します。
        foreach (AudioSourceNode node in m_activeNodes)
        {
            if (node == null) continue;
            node.SetIgnoreListenerPause(ShouldIgnoreListenerPause(node.Category));
        }

        m_isInGameAudioPaused = true;
        AudioListener.pause = true;
    }

    /// <summary>
    /// インゲーム音声の一時停止を解除し、停止位置から再開します。
    /// </summary>
    public void ResumeInGameAudio()
    {
        if (!m_isInGameAudioPaused) return;

        // 一時停止前の再生位置とDSP予約時間が維持されます。
        AudioListener.pause = false;
        m_isInGameAudioPaused = false;
    }

    /// <summary>
    /// データベースの設定で2D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play2D(AudioID id)
    {
        return Play2D(id, null);
    }

    /// <summary>
    /// ループ指定を上書きして2D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="loopOverride">再生中のみ適用するループ設定。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play2D(AudioID id, bool? loopOverride)
    {
        return PlayInternal(id, node => node.Play2D(), loopOverride);
    }

    /// <summary>
    /// 指定倍率で音量を初期化してから2D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="loopOverride">再生中のみ適用するループ設定。</param>
    /// <param name="initialVolumeMultiplier">再生開始時の音量倍率（0〜1）。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play2D(AudioID id, bool? loopOverride, float initialVolumeMultiplier)
    {
        return PlayInternal(id, node => node.Play2D(), loopOverride, initialVolumeMultiplier);
    }

    /// <summary>
    /// データベースの設定で指定地点から3D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="position">再生位置。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play3DAtPosition(AudioID id, Vector3 position)
    {
        return Play3DAtPosition(id, position, null);
    }

    /// <summary>
    /// ループ指定を上書きして指定地点から3D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="position">再生位置。</param>
    /// <param name="loopOverride">再生中のみ適用するループ設定。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play3DAtPosition(AudioID id, Vector3 position, bool? loopOverride)
    {
        return PlayInternal(id, node => node.Play3DAtPosition(position), loopOverride);
    }

    /// <summary>
    /// データベースの設定で指定Transformに追従して3D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="target">追従先。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play3DFollowing(AudioID id, Transform target)
    {
        return Play3DFollowing(id, target, null);
    }

    /// <summary>
    /// ループ指定を上書きして指定Transformに追従して3D音声を再生します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="target">追従先。</param>
    /// <param name="loopOverride">再生中のみ適用するループ設定。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle Play3DFollowing(AudioID id, Transform target, bool? loopOverride)
    {
        if (target == null)
        {
            Debug.LogWarning("AudioManager: 追従先Transformが設定されていません。");
            return null;
        }

        return PlayInternal(id, node => node.Play3DFollowing(target), loopOverride);
    }

    /// <summary>
    /// DSP時刻を指定して2D音声を予約します。
    /// </summary>
    /// <param name="id">音声ID。</param>
    /// <param name="dspTime">AudioSettings.dspTime基準の開始時刻。</param>
    /// <param name="loop">今回の再生だけで使うループ指定。</param>
    /// <param name="initialVolumeMultiplier">開始音量倍率（0〜1）。</param>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle PlayScheduled2D(AudioID id, double dspTime, bool loop,
        float initialVolumeMultiplier = 1.0f)
    {
        return PlayInternal(id, node => node.Schedule2D(dspTime), loop, initialVolumeMultiplier);
    }

    /// <summary>
    /// DSP時刻を指定して固定位置3D音声を予約します。
    /// </summary>
    public AudioPlayHandle PlayScheduled3DAtPosition(AudioID id, Vector3 position,
        double dspTime, bool loop, float initialVolumeMultiplier = 1.0f)
    {
        return PlayInternal(id, node => node.Schedule3DAtPosition(position, dspTime),
            loop, initialVolumeMultiplier);
    }

    /// <summary>
    /// DSP時刻を指定して3D追従音声を予約します。
    /// </summary>
    public AudioPlayHandle PlayScheduled3DFollowing(AudioID id, Transform target,
        double dspTime, bool loop, float initialVolumeMultiplier = 1.0f)
    {
        if (target == null)
        {
            Debug.LogWarning("[AudioManager] 予約音声の追従先がありません。", this);
            return null;
        }

        return PlayInternal(id, node => node.Schedule3DFollowing(target, dspTime),
            loop, initialVolumeMultiplier);
    }

    /// <summary>
    /// クリップとPitchから音声の再生時間を取得します。
    /// </summary>
    /// <returns>true：有効な再生時間です。false：音声が未登録またはPitch不正です。</returns>
    public bool TryGetClipDuration(AudioID id, out double durationSeconds)
    {
        durationSeconds = 0.0;
        if (m_database == null)
        {
            return false;
        }

        SoundDatabase.SoundData data = m_database.GetSoundData(id);
        if (data == null || data.m_clip == null || data.m_clip.frequency <= 0 ||
            data.m_pitch <= 0.0f)
        {
            return false;
        }

        durationSeconds = (double)data.m_clip.samples / data.m_clip.frequency / data.m_pitch;
        return durationSeconds > 0.0;
    }

    /// <summary>
    /// 指定したTransformに追従するすべての音声を停止します。
    /// </summary>
    /// <param name="target">追従先。</param>
    public void Stop3DFollowing(Transform target)
    {
        if (target == null) return;

        // 追従先変更後も正しく停止できるよう、現在のノード状態で判定します。
        for (int i = m_activeNodes.Count - 1; i >= 0; i--)
        {
            AudioSourceNode node = m_activeNodes[i];
            if (node != null && node.FollowTarget == target)
            {
                node.StopAndReturnToPool();
            }
        }
    }

    /// <summary>
    /// インゲームSEをすべて停止します。
    /// </summary>
    public void StopAllInGameSounds()
    {
        for (int i = m_activeNodes.Count - 1; i >= 0; i--)
        {
            AudioSourceNode node = m_activeNodes[i];
            if (node != null && node.Category == SoundCategory.SE_InGame)
            {
                node.StopAndReturnToPool();
            }
        }
    }

    /// <summary>
    /// ポーズ中も音を鳴らすカテゴリかを判定します。
    /// </summary>
    /// <param name="category">音声カテゴリ。</param>
    /// <returns>true：ポーズ対象外。false：ポーズ対象。</returns>
    private bool ShouldIgnoreListenerPause(SoundCategory category)
    {
        switch (category)
        {
            case SoundCategory.BGM:
                return m_keepBgmPlayingDuringPause;

            case SoundCategory.SE_System:
                return m_keepSystemSePlayingDuringPause;

            case SoundCategory.Voice:
                return m_keepVoicePlayingDuringPause;

            case SoundCategory.SE_InGame:
            default:
                return false;
        }
    }

    /// <summary>
    /// カテゴリごとの音量を変更します。
    /// </summary>
    /// <param name="category">音声カテゴリ。</param>
    /// <param name="volume0to1">0〜1の音量。</param>
    public void SetVolume(SoundCategory category, float volume0to1)
    {
        if (m_audioMixer == null)
        {
            Debug.LogWarning("AudioManager: AudioMixerが設定されていません。");
            return;
        }

        float volume = Mathf.Clamp01(volume0to1);
        float db = volume > MIN_VOLUME_THRESHOLD
            ? DECIBEL_MULTIPLIER * Mathf.Log10(volume)
            : MIN_VOLUME_DB;
        m_audioMixer.SetFloat(category.ToString() + "Volume", db);
    }

    /// <summary>
    /// UnityEventの整数パラメータから2D音声を再生します。
    /// </summary>
    /// <param name="audioId">再生するAudioIDの数値。</param>
    public void Play2DFromEvent(int audioId)
    {
        // 数値とAudioIDの対応が有効か確認します。
        if (!Enum.IsDefined(typeof(AudioID), audioId))
        {
            Debug.LogWarning($"[AudioManager] 存在しないAudioIDです: {audioId}", this);
            return;
        }

        Play2D((AudioID)audioId);
    }

    /// <summary>
    /// UnityEventからBGMカテゴリの音量を変更します。
    /// </summary>
    /// <param name="volume">音量（0〜1）。</param>
    public void SetBGMVolume(float volume)
    {
        SetVolume(SoundCategory.BGM, volume);
    }

    /// <summary>
    /// UnityEventからインゲームSEカテゴリの音量を変更します。
    /// </summary>
    /// <param name="volume">音量（0〜1）。</param>
    public void SetInGameSEVolume(float volume)
    {
        SetVolume(SoundCategory.SE_InGame, volume);
    }

    /// <summary>
    /// UnityEventからボイスカテゴリの音量を変更します。
    /// </summary>
    /// <param name="volume">音量（0〜1）。</param>
    public void SetVoiceVolume(float volume)
    {
        SetVolume(SoundCategory.Voice, volume);
    }

    /// <summary>
    /// 音声IDを検索し、個別音源を取得して再生します。
    /// </summary>
    private AudioPlayHandle PlayInternal(
        AudioID id,
        Action<AudioSourceNode> playAction,
        bool? loopOverride,
        float initialVolumeMultiplier = 1.0f)
    {
        if (m_database == null || m_nodePrefab == null)
        {
            Debug.LogError("AudioManager: SoundDatabaseまたはNode Prefabが未設定です。");
            return null;
        }

        SoundDatabase.SoundData data = m_database.GetSoundData(id);
        if (data == null || data.m_clip == null)
        {
            Debug.LogWarning($"AudioManager: 音声ID {id} が見つからないか、AudioClipがありません。");
            return null;
        }

        AudioSourceNode node = GetAvailableNode();
        if (node == null) return null;

        node.Setup(data, GetMixerGroup(data.m_category), ReturnNodeToPool);

        // AudioSourceNodeはプールで再利用されるため、再生ごとに設定します。
        // ポーズ中に新たに再生するUI音も例外なく鳴らせるようにします。
        node.SetIgnoreListenerPause(ShouldIgnoreListenerPause(data.m_category));
        if (loopOverride.HasValue) node.SetLoop(loopOverride.Value);
        node.SetVolumeMultiplier(initialVolumeMultiplier);

#if UNITY_EDITOR
        if (m_enablePlaybackDiagnostics)
        {
            Debug.Log(
                $"[AudioTrace:PLAY_REQUEST] ID={id}, Node={node.GetInstanceID()}, " +
                $"Version={node.PlaybackVersion}, BaseVolume={data.m_volume:F3}, " +
                $"InitialMultiplier={initialVolumeMultiplier:F3}, " +
                $"Category={data.m_category}, LoopOverride={loopOverride}, " +
                $"ListenerPaused={AudioListener.pause}",
                node);
        }
#endif

        // 再生終了を見逃さないように、Playより前にハンドルを登録します。
        AudioPlayHandle handle = new AudioPlayHandle(node, id);
        node.SetPlaybackFinishedCallback(handle.NotifyFinished);
        playAction(node);

#if UNITY_EDITOR
        if (m_enablePlaybackDiagnostics)
        {
            Debug.Log(
                $"[AudioTrace:PLAY_STARTED] ID={id}, Node={node.GetInstanceID()}, " +
                $"Version={node.PlaybackVersion}, IsActive={node.IsPlaybackActive}, " +
                $"IsPlaying={node.IsPlaying}, DSP={AudioSettings.dspTime:F3}",
                node);
        }
#endif
        return handle;
    }

    /// <summary>
    /// プールを初期化します。
    /// </summary>
    private void InitializePool()
    {
        if (m_nodePrefab == null)
        {
            Debug.LogError("AudioManager: Node Prefabが設定されていません。");
            return;
        }

        for (int i = 0; i < DEFAULT_POOL_COUNT; i++) CreateNewNode();
    }

    /// <summary>
    /// 新しい音源ノードを生成します。
    /// </summary>
    private AudioSourceNode CreateNewNode()
    {
        AudioSourceNode node = Instantiate(m_nodePrefab, transform);
        node.gameObject.SetActive(false);
        m_pool.Add(node);
        return node;
    }

    /// <summary>
    /// プールから未使用の音源ノードを取得します。
    /// </summary>
    private AudioSourceNode GetAvailableNode()
    {
        foreach (AudioSourceNode node in m_pool)
        {
            if (node != null && !node.gameObject.activeInHierarchy)
            {
                node.gameObject.SetActive(true);
                m_activeNodes.Add(node);
                return node;
            }
        }

        AudioSourceNode createdNode = CreateNewNode();
        createdNode.gameObject.SetActive(true);
        m_activeNodes.Add(createdNode);
        return createdNode;
    }

    /// <summary>
    /// 再生を終えた音源ノードを使用中リストから除外します。
    /// </summary>
    private void ReturnNodeToPool(AudioSourceNode node)
    {
        m_activeNodes.Remove(node);
    }

    /// <summary>
    /// 音声カテゴリのMixerGroupを取得します。
    /// </summary>
    private AudioMixerGroup GetMixerGroup(SoundCategory category)
    {
        return category switch
        {
            SoundCategory.BGM => m_bgmGroup,
            SoundCategory.SE_InGame => m_seInGameGroup,
            SoundCategory.Voice => m_voiceGroup,
            SoundCategory.SE_InGame_Player => m_sePlayerGroup,
            SoundCategory.ID_1 => m_id1,
            SoundCategory.ID_2 => m_id2,
            SoundCategory.ID_3 => m_id3,
            SoundCategory.ID_4 => m_id4,
            SoundCategory.ID_5 => m_id5,
            _ => m_seSystemGroup,
        };
    }
}

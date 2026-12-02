using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// START・LOOP・ENDに複数のAudioIDを登録できる連続音声設定です。
/// 同じ段階の音声は同時に重ねて再生します。
/// </summary>
[CreateAssetMenu(fileName = "AudioSequentialAsset", menuName = "Game/Audio/Sequential Audio Asset")]
public sealed class AudioSequentialAsset : ScriptableObject
{
    private const float MIN_SCHEDULE_LEAD_SECONDS = 0.02f;

    // 以前の単一ID方式で保存されたアセットを移行するため、フィールド名を変更しません。
    [SerializeField, HideInInspector] private AudioID m_startAudioID;
    [SerializeField, HideInInspector] private AudioID m_loopAudioID;
    [SerializeField, HideInInspector] private AudioID m_endAudioID;
    [SerializeField, HideInInspector] private bool m_hasMigratedAudioIdLists;

    // 同じ段階のAudioIDは同時に再生します。
    [Header("開始音（任意・同時再生）")]
    [SerializeField] private bool m_hasStartAudio = true;
    [SerializeField] private List<AudioID> m_startAudioIDs = new List<AudioID>();

    [Header("ループ音（必須・同時再生）")]
    [SerializeField] private List<AudioID> m_loopAudioIDs = new List<AudioID>();

    [Header("終了音（任意・同時再生）")]
    [SerializeField] private bool m_hasEndAudio = true;
    [SerializeField] private List<AudioID> m_endAudioIDs = new List<AudioID>();

    [Header("再生位置")]
    [SerializeField]
    private AudioSequentialSpatialMode m_spatialMode =
        AudioSequentialSpatialMode.THREE_DIMENSIONAL_FOLLOWING;

    [Header("DSP予約とクロスフェード")]
    [SerializeField, Min(MIN_SCHEDULE_LEAD_SECONDS)] private float m_scheduleLeadSeconds = 0.05f;
    [SerializeField, Min(0.0f)] private float m_endCrossfadeSeconds = 0.06f;

    // 別のAudioSequentialAssetへ直接遷移する際のクロスフェード時間
    [SerializeField, Min(0.0f)]
    private float m_sequenceCrossfadeSeconds = 0.25f;

    [Header("アニメーション連携")]
    [SerializeField] private bool m_stopOnAnimationEnd = true;
    [SerializeField] private bool m_preventDuplicatePlayback = true;

    /// <summary>開始音を使用するかを取得します。</summary>
    public bool HasStartAudio => m_hasStartAudio;

    /// <summary>ループ段階に移る前に同時再生する音声IDです。</summary>
    public IReadOnlyList<AudioID> StartAudioIDs
    {
        get
        {
            UpgradeLegacyAudioIds();
            return m_startAudioIDs;
        }
    }

    /// <summary>ループ再生する音声IDです。</summary>
    public IReadOnlyList<AudioID> LoopAudioIDs
    {
        get
        {
            UpgradeLegacyAudioIds();
            return m_loopAudioIDs;
        }
    }

    /// <summary>終了時に同時再生する音声IDです。</summary>
    public IReadOnlyList<AudioID> EndAudioIDs
    {
        get
        {
            UpgradeLegacyAudioIds();
            return m_endAudioIDs;
        }
    }

    /// <summary>終了音を使用するかを取得します。</summary>
    public bool HasEndAudio => m_hasEndAudio;

    /// <summary>音源位置の方式を取得します。</summary>
    public AudioSequentialSpatialMode SpatialMode => m_spatialMode;

    /// <summary>DSP予約の先読み時間（秒）です。</summary>
    public float ScheduleLeadSeconds => Mathf.Max(MIN_SCHEDULE_LEAD_SECONDS, m_scheduleLeadSeconds);

    /// <summary>終了段階へのクロスフェード時間（秒）です。</summary>
    public float EndCrossfadeSeconds =>
        Mathf.Max(
            0.0f,
            m_endCrossfadeSeconds);

    /// <summary>
    /// 別のAudioSequentialAssetへ直接遷移する際の
    /// クロスフェード時間（秒）を取得します。
    /// </summary>
    public float SequenceCrossfadeSeconds =>
        Mathf.Max(
            0.0f,
            m_sequenceCrossfadeSeconds);

    /// <summary>アニメーションまたはTimeline終了時に止める設定です。</summary>
    public bool StopOnAnimationEnd => m_stopOnAnimationEnd;

    /// <summary>同じCueの多重再生を防ぐ設定です。</summary>
    public bool PreventDuplicatePlayback => m_preventDuplicatePlayback;

    // 旧APIの参照を残すため、先頭の音声IDを返します。
    // 複数音声の再生処理では、必ず複数形のプロパティを使用してください。
    /// <summary>開始段階の先頭のID（旧API互換）です。</summary>
    public AudioID StartAudioID => StartAudioIDs.Count > 0 ? StartAudioIDs[0] : AudioID.None;

    /// <summary>ループ段階の先頭のID（旧API互換）です。</summary>
    public AudioID LoopAudioID => LoopAudioIDs.Count > 0 ? LoopAudioIDs[0] : AudioID.None;

    /// <summary>終了段階の先頭のID（旧API互換）です。</summary>
    public AudioID EndAudioID => EndAudioIDs.Count > 0 ? EndAudioIDs[0] : AudioID.None;

    /// <summary>
    /// 以前保存された単一AudioIDを、新しいレイヤー一覧に一度だけ移します。
    /// </summary>
    /// <returns>true：移行した。false：すでに移行済み。</returns>
    public bool UpgradeLegacyAudioIds()
    {
        if (m_hasMigratedAudioIdLists) return false;

        if (m_startAudioIDs == null) m_startAudioIDs = new List<AudioID>();
        if (m_loopAudioIDs == null) m_loopAudioIDs = new List<AudioID>();
        if (m_endAudioIDs == null) m_endAudioIDs = new List<AudioID>();

        // 空の一覧にのみ追加し、既存の複数登録を上書きしません。
        AddLegacyAudioId(m_startAudioIDs, m_startAudioID);
        AddLegacyAudioId(m_loopAudioIDs, m_loopAudioID);
        AddLegacyAudioId(m_endAudioIDs, m_endAudioID);

        m_hasMigratedAudioIdLists = true;
        return true;
    }

    /// <summary>未設定IDを除外して旧音声IDを移行します。</summary>
    private static void AddLegacyAudioId(List<AudioID> audioIDs, AudioID legacyId)
    {
        if (audioIDs.Count == 0 && legacyId != AudioID.None)
        {
            audioIDs.Add(legacyId);
        }
    }

    private void OnEnable()
    {
        UpgradeLegacyAudioIds();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UpgradeLegacyAudioIds();
    }
#endif
}

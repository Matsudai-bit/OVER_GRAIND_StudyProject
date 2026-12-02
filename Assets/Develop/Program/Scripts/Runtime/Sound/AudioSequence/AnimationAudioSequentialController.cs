using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Animation Eventで開始した連続音声を、Assetとチャンネルごとに管理します。
/// </summary>
[DisallowMultipleComponent]
public sealed class AnimationAudioSequentialController : MonoBehaviour
{
    /// <summary>
    /// 再生設定とチャンネルの組を識別します。
    /// </summary>
    private readonly struct PlaybackKey : IEquatable<PlaybackKey>
    {
        private readonly AudioSequentialAsset m_asset;
        private readonly int m_channel;

        public PlaybackKey(AudioSequentialAsset asset, int channel)
        {
            m_asset = asset;
            m_channel = channel;
        }

        public AudioSequentialAsset Asset => m_asset;
        public bool HasChannel(int channel) => m_channel == channel;

        public bool Equals(PlaybackKey other)
        {
            return ReferenceEquals(m_asset, other.m_asset) && m_channel == other.m_channel;
        }

        public override bool Equals(object obj)
        {
            return obj is PlaybackKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((m_asset != null ? m_asset.GetInstanceID() : 0) * 397) ^ m_channel;
            }
        }
    }

    [SerializeField, Header("音声セット再生コンポーネント")]
    private SequentialAudioPlayer m_audioPlayer;

    [SerializeField, Header("アニメーション音声の発生位置（未指定時はPlayer既定値）")]
    private Transform m_emissionPoint;

    // 同一Assetとチャンネルで発生した複数の再生を管理します。
    private readonly Dictionary<PlaybackKey, List<AudioSequentialHandle>> m_activeHandles =
        new Dictionary<PlaybackKey, List<AudioSequentialHandle>>();

    // 現在実行中のシーケンス間クロスフェード
    private Coroutine m_crossFadeCoroutine;

    // クロスフェード中の遷移元・遷移先
    // 次の遷移が始まった場合に、前の遷移を安全に完了させるため保持します。
    private List<AudioSequentialHandle> m_crossFadeFromHandles;
    private List<AudioSequentialHandle> m_crossFadeToHandles;

    // END完了後に別シーケンスのLOOPへ移る遷移
    private Coroutine m_endThenPlayLoopCoroutine;

    // END完了待ち中の遷移元
    private AudioSequentialAsset m_endTransitionSourceAsset;
    private int m_endTransitionSourceChannel;
    private List<AudioSequentialHandle> m_endTransitionSourceHandles;

    private void Awake()
    {
        if (m_audioPlayer == null)
        {
            m_audioPlayer = GetComponent<SequentialAudioPlayer>();
        }
    }

    /// <summary>
    /// 音声セットを再生し、停止イベント用にハンドルを保持します。
    /// </summary>
    /// <param name="asset">再生する音声セット。</param>
    /// <param name="channel">再生グループを識別する番号。</param>
    /// <returns>有効な再生ハンドル。失敗した場合はnull。</returns>
    public AudioSequentialHandle Play(AudioSequentialAsset asset, int channel = 0)
    {
        if (asset == null || m_audioPlayer == null)
        {
            Debug.LogWarning("[AnimationAudioSequentialController] AssetまたはSequentialAudioPlayerがありません。", this);
            return null;
        }

        if (asset.PreventDuplicatePlayback && HasActiveAsset(asset))
        {
            return null;
        }

        AudioSequentialHandle handle = m_audioPlayer.Play(asset, m_emissionPoint);
        if (handle == null)
        {
            return null;
        }

        PlaybackKey key = new PlaybackKey(asset, channel);
        if (!m_activeHandles.TryGetValue(key, out List<AudioSequentialHandle> handles))
        {
            handles = new List<AudioSequentialHandle>();
            m_activeHandles.Add(key, handles);
        }

        handle.Finished += OnPlaybackFinished;
        handles.Add(handle);
        return handle;
    }


    /// <summary>
    /// STARTを飛ばしてLOOP段階から音声セットを開始します。
    /// </summary>
    /// <param name="asset">再生する音声セット。</param>
    /// <param name="channel">再生グループを識別する番号。</param>
    /// <param name="initialVolumeMultiplier">開始音量倍率（0～1）。</param>
    /// <returns>有効な再生ハンドル。失敗した場合はnull。</returns>
    public AudioSequentialHandle PlayFromLoop(
        AudioSequentialAsset asset,
        int channel = 0,
        float initialVolumeMultiplier = 1.0f)
    {
        if (asset == null ||
            m_audioPlayer == null)
        {
            Debug.LogWarning(
                "[AnimationAudioSequentialController] AssetまたはSequentialAudioPlayerがありません。",
                this);

            return null;
        }

        PlaybackKey key =
            new PlaybackKey(
                asset,
                channel);

        if (TryGetActiveHandles(
                key,
                out _))
        {
            return null;
        }

        if (asset.PreventDuplicatePlayback &&
            HasActiveAsset(asset))
        {
            return null;
        }

        AudioSequentialHandle handle =
            m_audioPlayer.PlayFromLoop(
                asset,
                m_emissionPoint,
                initialVolumeMultiplier);

        if (handle == null)
        {
            return null;
        }

        if (!m_activeHandles.TryGetValue(
                key,
                out List<AudioSequentialHandle> handles))
        {
            handles =
                new List<AudioSequentialHandle>();

            m_activeHandles.Add(
                key,
                handles);
        }

        handle.Finished +=
            OnPlaybackFinished;

        handles.Add(
            handle);

        return handle;
    }

    /// <summary>
    /// 指定したAssetとチャンネルのシーケンス音声が
    /// 現在有効か確認します。
    /// </summary>
    /// <param name="asset">確認する音声セット。</param>
    /// <param name="channel">確認する再生チャンネル。</param>
    /// <returns>
    /// true：対象のシーケンス音声が有効です。
    /// false：対象が存在しない、またはすでに終了しています。
    /// </returns>
    public bool IsPlaying(
        AudioSequentialAsset asset,
        int channel = 0)
    {
        if (asset == null)
        {
            return false;
        }

        PlaybackKey key =
            new PlaybackKey(
                asset,
                channel);

        return TryGetActiveHandles(
            key,
            out _);
    }

    /// <summary>
    /// すでに再生中の2つのシーケンス間でクロスフェードします。
    /// 遷移元のEND音は再生せず、クロスフェード完了後に即時停止します。
    /// </summary>
    /// <param name="fromAsset">フェードアウトするAsset。</param>
    /// <param name="fromChannel">フェードアウトするチャンネル。</param>
    /// <param name="toAsset">フェードインするAsset。</param>
    /// <param name="toChannel">フェードインするチャンネル。</param>
    /// <param name="duration">クロスフェード時間（秒）。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：遷移元または遷移先が再生されていません。
    /// </returns>
    public bool CrossFade(
        AudioSequentialAsset fromAsset,
        int fromChannel,
        AudioSequentialAsset toAsset,
        int toChannel,
        float duration)
    {
        if (fromAsset == null ||
            toAsset == null)
        {
            return false;
        }

        PlaybackKey fromKey =
            new PlaybackKey(
                fromAsset,
                fromChannel);

        PlaybackKey toKey =
            new PlaybackKey(
                toAsset,
                toChannel);

        if (!TryGetActiveHandles(
                fromKey,
                out List<AudioSequentialHandle> fromHandles) ||
            !TryGetActiveHandles(
                toKey,
                out List<AudioSequentialHandle> toHandles))
        {
            return false;
        }

        return StartCrossFade(
            fromHandles,
            toHandles,
            duration,
            AudioSettings.dspTime);
    }

    /// <summary>
    /// 遷移先を通常のSTART段階から開始し、
    /// 現在のシーケンスから直接クロスフェードします。
    /// </summary>
    /// <param name="fromAsset">フェードアウトするAsset。</param>
    /// <param name="fromChannel">フェードアウトするチャンネル。</param>
    /// <param name="toAsset">STARTから開始する遷移先Asset。</param>
    /// <param name="toChannel">遷移先チャンネル。</param>
    /// <param name="duration">クロスフェード時間（秒）。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：遷移元が未再生、または遷移先の開始に失敗しました。
    /// </returns>
    public bool CrossFadeToStart(
        AudioSequentialAsset fromAsset,
        int fromChannel,
        AudioSequentialAsset toAsset,
        int toChannel,
        float duration)
    {
        if (fromAsset == null ||
            toAsset == null)
        {
            return false;
        }

        PlaybackKey fromKey =
            new PlaybackKey(
                fromAsset,
                fromChannel);

        if (!TryGetActiveHandles(
                fromKey,
                out List<AudioSequentialHandle> fromHandles))
        {
            return false;
        }

        PlaybackKey toKey =
            new PlaybackKey(
                toAsset,
                toChannel);

        List<AudioSequentialHandle> toHandles;

        double fadeStartDspTime =
            AudioSettings.dspTime;

        if (!TryGetActiveHandles(
                toKey,
                out toHandles))
        {
            AudioSequentialHandle toHandle =
                Play(
                    toAsset,
                    toChannel);

            if (toHandle == null ||
                !TryGetActiveHandles(
                    toKey,
                    out toHandles))
            {
                return false;
            }

            // STARTはScheduleLeadSeconds後に始まるため、
            // 実際の再生開始時刻から音量補間を開始します。
            fadeStartDspTime =
                AudioSettings.dspTime +
                toAsset.ScheduleLeadSeconds;
        }

        return StartCrossFade(
            fromHandles,
            toHandles,
            duration,
            fadeStartDspTime);
    }

    /// <summary>
    /// 遷移先のSTARTを飛ばしてLOOPを開始し、
    /// 現在のシーケンスから直接クロスフェードします。
    /// </summary>
    /// <param name="fromAsset">フェードアウトするAsset。</param>
    /// <param name="fromChannel">フェードアウトするチャンネル。</param>
    /// <param name="toAsset">LOOPから開始する遷移先Asset。</param>
    /// <param name="toChannel">遷移先チャンネル。</param>
    /// <param name="duration">クロスフェード時間（秒）。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：遷移元が未再生、または遷移先の開始に失敗しました。
    /// </returns>
    public bool CrossFadeToLoop(
        AudioSequentialAsset fromAsset,
        int fromChannel,
        AudioSequentialAsset toAsset,
        int toChannel,
        float duration)
    {
        if (fromAsset == null ||
            toAsset == null)
        {
            return false;
        }

        PlaybackKey fromKey =
            new PlaybackKey(
                fromAsset,
                fromChannel);

        if (!TryGetActiveHandles(
                fromKey,
                out List<AudioSequentialHandle> fromHandles))
        {
            return false;
        }

        PlaybackKey toKey =
            new PlaybackKey(
                toAsset,
                toChannel);

        List<AudioSequentialHandle> toHandles;

        double fadeStartDspTime =
            AudioSettings.dspTime;

        if (!TryGetActiveHandles(
                toKey,
                out toHandles))
        {
            AudioSequentialHandle toHandle =
                PlayFromLoop(
                    toAsset,
                    toChannel,
                    0.0f);

            if (toHandle == null ||
                !TryGetActiveHandles(
                    toKey,
                    out toHandles))
            {
                return false;
            }

            fadeStartDspTime =
                AudioSettings.dspTime +
                toAsset.ScheduleLeadSeconds;
        }

        return StartCrossFade(
            fromHandles,
            toHandles,
            duration,
            fadeStartDspTime);
    }

    /// <summary>
    /// 遷移元を通常のEND段階へ移行させながら、
    /// 遷移先のLOOPへクロスフェードします。
    /// </summary>
    /// <param name="fromAsset">ENDへ移行してフェードアウトするAsset。</param>
    /// <param name="fromChannel">遷移元チャンネル。</param>
    /// <param name="toAsset">LOOPからフェードインするAsset。</param>
    /// <param name="toChannel">遷移先チャンネル。</param>
    /// <param name="duration">シーケンス間クロスフェード時間（秒）。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：遷移元が未再生、または遷移先を開始できませんでした。
    /// </returns>
    public bool CrossFadeEndToLoop(
        AudioSequentialAsset fromAsset,
        int fromChannel,
        AudioSequentialAsset toAsset,
        int toChannel,
        float duration)
    {
        if (fromAsset == null ||
            toAsset == null)
        {
            return false;
        }

        PlaybackKey fromKey =
            new PlaybackKey(
                fromAsset,
                fromChannel);

        if (!TryGetActiveHandles(
                fromKey,
                out List<AudioSequentialHandle> fromHandles))
        {
            return false;
        }

        // Brake開始時などの直前クロスフェードを確定し、
        // 遷移元を通常音量へ戻してからENDへ移行します。
        CompleteActiveCrossFade();

        CancelEndThenPlayLoopInternal(
            stopSourceImmediately: false);

        PlaybackKey toKey =
            new PlaybackKey(
                toAsset,
                toChannel);

        List<AudioSequentialHandle> toHandles;

        double fadeStartDspTime =
            AudioSettings.dspTime;

        if (!TryGetActiveHandles(
                toKey,
                out toHandles))
        {
            AudioSequentialHandle toHandle =
                PlayFromLoop(
                    toAsset,
                    toChannel,
                    0.0f);

            if (toHandle == null ||
                !TryGetActiveHandles(
                    toKey,
                    out toHandles))
            {
                return false;
            }

            fadeStartDspTime =
                AudioSettings.dspTime +
                toAsset.ScheduleLeadSeconds;
        }

        // Sequence内部ではLOOP -> ENDを行い、
        // Controller側ではSequence全体を1 -> 0へ落とします。
        foreach (AudioSequentialHandle handle in
                 fromHandles)
        {
            if (handle != null &&
                handle.IsActive &&
                !handle.IsStopping)
            {
                handle.Stop();
            }
        }

        return StartCrossFade(
            fromHandles,
            toHandles,
            duration,
            fadeStartDspTime);
    }

    /// <summary>
    /// 指定シーケンスを通常のENDへ遷移させ、
    /// ENDの再生完了後に別シーケンスのLOOPから再生します。
    /// </summary>
    /// <param name="fromAsset">ENDまで再生する遷移元Asset。</param>
    /// <param name="fromChannel">遷移元チャンネル。</param>
    /// <param name="toAsset">END完了後にLOOPから再生するAsset。</param>
    /// <param name="toChannel">遷移先チャンネル。</param>
    /// <returns>
    /// true：END待ち遷移を開始しました。
    /// false：設定不足または遷移元が再生されていません。
    /// </returns>
    public bool EndThenPlayLoop(
        AudioSequentialAsset fromAsset,
        int fromChannel,
        AudioSequentialAsset toAsset,
        int toChannel)
    {
        if (fromAsset == null ||
            toAsset == null)
        {
            return false;
        }

        PlaybackKey fromKey =
            new PlaybackKey(
                fromAsset,
                fromChannel);

        if (!TryGetActiveHandles(
                fromKey,
                out List<AudioSequentialHandle> fromHandles))
        {
            return false;
        }

        // 直前のクロスフェードを遷移先側へ確定し、
        // Brakeシーケンスを通常音量にしてからENDへ移します。
        CompleteActiveCrossFade();

        CancelEndThenPlayLoopInternal(
            stopSourceImmediately: false);

        List<AudioSequentialHandle> sourceSnapshot =
            new List<AudioSequentialHandle>(
                fromHandles);

        m_endTransitionSourceAsset =
            fromAsset;

        m_endTransitionSourceChannel =
            fromChannel;

        m_endTransitionSourceHandles =
            sourceSnapshot;

        m_endThenPlayLoopCoroutine =
            StartCoroutine(
                EndThenPlayLoopRoutine(
                    sourceSnapshot,
                    toAsset,
                    toChannel));

        foreach (AudioSequentialHandle handle in
                 sourceSnapshot)
        {
            if (handle != null &&
                handle.IsActive)
            {
                handle.Stop();
            }
        }

        return true;
    }

    /// <summary>
    /// 指定シーケンスを遷移元とする
    /// END完了後LOOP再生の予約を解除します。
    /// </summary>
    /// <param name="fromAsset">予約中の遷移元Asset。</param>
    /// <param name="fromChannel">遷移元チャンネル。</param>
    /// <param name="stopSourceImmediately">
    /// true：現在再生中の遷移元も即時停止します。
    /// false：予約だけ解除し、END音は継続します。
    /// </param>
    /// <returns>
    /// true：対象の予約を解除しました。
    /// false：一致する予約がありません。
    /// </returns>
    public bool CancelEndThenPlayLoop(
        AudioSequentialAsset fromAsset,
        int fromChannel,
        bool stopSourceImmediately = false)
    {
        if (fromAsset == null ||
            m_endThenPlayLoopCoroutine == null ||
            !ReferenceEquals(
                m_endTransitionSourceAsset,
                fromAsset) ||
            m_endTransitionSourceChannel !=
                fromChannel)
        {
            return false;
        }

        CancelEndThenPlayLoopInternal(
            stopSourceImmediately);

        return true;
    }

    /// <summary>
    /// Animation Event向けの単発音声を再生します。
    /// </summary>
    /// <returns>再生ハンドル。失敗した場合はnull。</returns>
    public AudioPlayHandle PlayOneShot(AudioOneShotAsset asset)
    {
        if (m_audioPlayer == null)
        {
            Debug.LogWarning("[AnimationAudioSequentialController] SequentialAudioPlayerがありません。", this);
            return null;
        }

        return m_audioPlayer.PlayOneShot(asset, m_emissionPoint);
    }

    /// <summary>
    /// 再生時と同じAssetとチャンネルの音声セットを終了音へ遷移させます。
    /// </summary>
    /// <returns>true：停止対象がありました。false：対象なし。</returns>
    public bool Stop(AudioSequentialAsset asset, int channel = 0)
    {
        if (asset == null)
        {
            return false;
        }

        PlaybackKey key = new PlaybackKey(asset, channel);
        if (!m_activeHandles.TryGetValue(key, out List<AudioSequentialHandle> handles))
        {
            return false;
        }

        // 遷移先を停止する場合、以前のフェードがその音量を上書きしないよう確定します。
        CompleteCrossFadeIfIncoming(handles);
        m_activeHandles.Remove(key);
        return StopHandles(handles, false);
    }


    /// <summary>
    /// 再生時と同じAssetとチャンネルの音声セットを、
    /// END音を再生せず即時停止します。
    /// </summary>
    /// <param name="asset">停止する音声セット。</param>
    /// <param name="channel">停止する再生チャンネル。</param>
    /// <returns>
    /// true：停止対象がありました。
    /// false：停止対象がありません。
    /// </returns>
    public bool StopImmediate(
        AudioSequentialAsset asset,
        int channel = 0)
    {
        if (asset == null)
        {
            return false;
        }

        PlaybackKey key =
            new PlaybackKey(
                asset,
                channel);

        if (!m_activeHandles.TryGetValue(
                key,
                out List<AudioSequentialHandle> handles))
        {
            return false;
        }

        // END再生を省略しても、古いクロスフェードが後から作用しないようにします。
        CompleteCrossFadeIfIncoming(handles);
        m_activeHandles.Remove(key);

        return StopHandles(
            handles,
            true);
    }

    /// <summary>
    /// 指定チャンネルの自動停止対象を終了音へ遷移させます。
    /// </summary>
    public void StopOnAnimationEnd(int channel)
    {
        List<PlaybackKey> keys = new List<PlaybackKey>();
        foreach (KeyValuePair<PlaybackKey, List<AudioSequentialHandle>> pair in m_activeHandles)
        {
            if (pair.Key.HasChannel(channel) &&
                pair.Key.Asset != null &&
                pair.Key.Asset.StopOnAnimationEnd)
            {
                keys.Add(pair.Key);
            }
        }

        StopKeys(keys, false);
    }

    /// <summary>
    /// 指定チャンネルの音声セットを終了します。
    /// </summary>
    /// <param name="channel">停止するチャンネル。</param>
    /// <param name="immediate">true：終了音を再生せず停止。</param>
    public void StopChannel(int channel, bool immediate = false)
    {
        List<PlaybackKey> keys = new List<PlaybackKey>();
        foreach (KeyValuePair<PlaybackKey, List<AudioSequentialHandle>> pair in m_activeHandles)
        {
            if (pair.Key.HasChannel(channel))
            {
                keys.Add(pair.Key);
            }
        }

        StopKeys(keys, immediate);
    }

    /// <summary>
    /// 管理しているすべての音声セットを即座に停止します。
    /// </summary>
    public void StopAllImmediate()
    {
        CancelEndThenPlayLoopInternal(
            stopSourceImmediately: false);

        // フェードアウト中の旧ハンドルは辞書から取り外されているため、
        // クロスフェードの管理情報からも確実に停止します。
        if (m_crossFadeCoroutine != null)
        {
            StopCoroutine(m_crossFadeCoroutine);
        }

        List<AudioSequentialHandle> fromHandles = m_crossFadeFromHandles;
        List<AudioSequentialHandle> toHandles = m_crossFadeToHandles;
        ClearCrossFadeState();

        StopHandlesImmediate(fromHandles);
        StopHandlesImmediate(toHandles);

        List<PlaybackKey> keys = new List<PlaybackKey>(m_activeHandles.Keys);
        StopKeys(keys, true);
    }

    /// <summary>
    /// 2つのシーケンス間のクロスフェードを開始します。
    /// 新しい遷移を開始する前に、実行中の遷移があれば遷移先へ確定します。
    /// </summary>
    /// <param name="fromHandles">フェードアウト対象。</param>
    /// <param name="toHandles">フェードイン対象。</param>
    /// <param name="duration">クロスフェード時間。</param>
    /// <param name="fadeStartDspTime">音量補間を開始するDSP時刻。</param>
    /// <returns>
    /// true：クロスフェードを開始または即時完了しました。
    /// false：有効な対象がありません。
    /// </returns>
    private bool StartCrossFade(
        List<AudioSequentialHandle> fromHandles,
        List<AudioSequentialHandle> toHandles,
        float duration,
        double fadeStartDspTime)
    {
        if (!HasActiveHandles(fromHandles) || !HasActiveHandles(toHandles) ||
            ReferenceEquals(fromHandles, toHandles))
        {
            return false;
        }

        // 前回の遷移を確定してから、新たな遷移の対象を取得します。
        // ここで遷移元が停止済みになった場合は、新しい音だけを通常音量で残します。
        CompleteActiveCrossFade();

        // 新しい音声遷移を優先し、
        // 以前予約したEND完了後のLOOP復帰は無効化します。
        CancelEndThenPlayLoopInternal(
            stopSourceImmediately: false);

        if (!HasActiveHandles(toHandles))
        {
            return false;
        }

        if (!HasActiveHandles(fromHandles))
        {
            SetHandleVolumes(toHandles, 1.0f);
            return true;
        }

        // コルーチンで共有リストを参照しないよう、実際の再生ハンドルを固定します。
        List<AudioSequentialHandle> fromSnapshot =
            new List<AudioSequentialHandle>(fromHandles);
        List<AudioSequentialHandle> toSnapshot =
            new List<AudioSequentialHandle>(toHandles);

        // ここが今回の不具合の修正点です。
        // フェードアウトする音は「再生中のAction」ではなくなったので、
        // IsPlaying / 重複防止が古い音を拾わないよう登録を解除します。
        // 実際の音声はfromSnapshotでフェード終了まで保持します。
        DetachOutgoingHandles(fromSnapshot);

        SetHandleVolumes(fromSnapshot, 1.0f);
        SetHandleVolumes(toSnapshot, 0.0f);

        float crossFadeDuration = Mathf.Max(0.0f, duration);
        if (crossFadeDuration <= 0.0f)
        {
            SetHandleVolumes(toSnapshot, 1.0f);
            StopHandlesImmediate(fromSnapshot);
            return true;
        }

        m_crossFadeFromHandles = fromSnapshot;
        m_crossFadeToHandles = toSnapshot;
        m_crossFadeCoroutine = StartCoroutine(
            CrossFadeRoutine(fromSnapshot, toSnapshot, crossFadeDuration, fadeStartDspTime));

        return true;
    }

    /// <summary>
    /// フェードアウト開始時点で旧ハンドルの論理的な再生管理を解除します。
    /// 音声自体は停止せず、クロスフェード完了までスナップショットで保持します。
    /// </summary>
    /// <param name="outgoingHandles">今回フェードアウトさせるハンドル。</param>
    private void DetachOutgoingHandles(List<AudioSequentialHandle> outgoingHandles)
    {
        if (outgoingHandles == null || outgoingHandles.Count == 0)
        {
            return;
        }

        List<PlaybackKey> emptyKeys = new List<PlaybackKey>();
        foreach (KeyValuePair<PlaybackKey, List<AudioSequentialHandle>> pair in m_activeHandles)
        {
            foreach (AudioSequentialHandle handle in outgoingHandles)
            {
                if (handle == null || !pair.Value.Remove(handle))
                {
                    continue;
                }

                // 旧音声は以後クロスフェード側が寿命を管理します。
                handle.Finished -= OnPlaybackFinished;
            }

            if (pair.Value.Count == 0)
            {
                emptyKeys.Add(pair.Key);
            }
        }

        foreach (PlaybackKey key in emptyKeys)
        {
            m_activeHandles.Remove(key);
        }
    }

    /// <summary>
    /// 停止する音声が進行中クロスフェードの遷移先なら、先に補間を確定します。
    /// </summary>
    /// <param name="handles">停止対象のハンドル一覧。</param>
    private void CompleteCrossFadeIfIncoming(List<AudioSequentialHandle> handles)
    {
        if (handles == null || m_crossFadeToHandles == null)
        {
            return;
        }

        foreach (AudioSequentialHandle handle in handles)
        {
            if (handle != null && m_crossFadeToHandles.Contains(handle))
            {
                CompleteActiveCrossFade();
                return;
            }
        }
    }

    /// <summary>
    /// END完了まで待機し、その後に遷移先をLOOPから開始します。
    /// </summary>
    private IEnumerator EndThenPlayLoopRoutine(
        List<AudioSequentialHandle> sourceHandles,
        AudioSequentialAsset toAsset,
        int toChannel)
    {
        while (HasActiveHandles(
                   sourceHandles))
        {
            yield return null;
        }

        ClearEndThenPlayLoopState();

        PlaybackKey toKey =
            new PlaybackKey(
                toAsset,
                toChannel);

        if (TryGetActiveHandles(
                toKey,
                out _))
        {
            yield break;
        }

        PlayFromLoop(
            toAsset,
            toChannel);
    }

    /// <summary>
    /// END完了後LOOP再生の予約を解除します。
    /// </summary>
    private void CancelEndThenPlayLoopInternal(
        bool stopSourceImmediately)
    {
        if (m_endThenPlayLoopCoroutine != null)
        {
            StopCoroutine(
                m_endThenPlayLoopCoroutine);
        }

        if (stopSourceImmediately)
        {
            StopHandlesImmediate(
                m_endTransitionSourceHandles);
        }

        ClearEndThenPlayLoopState();
    }

    /// <summary>
    /// END完了後LOOP再生の管理情報を初期化します。
    /// </summary>
    private void ClearEndThenPlayLoopState()
    {
        m_endThenPlayLoopCoroutine = null;
        m_endTransitionSourceAsset = null;
        m_endTransitionSourceChannel = 0;
        m_endTransitionSourceHandles = null;
    }

    /// <summary>
    /// 実行中のクロスフェードを遷移先側へ確定します。
    /// </summary>
    private void CompleteActiveCrossFade()
    {
        if (m_crossFadeCoroutine != null)
        {
            StopCoroutine(
                m_crossFadeCoroutine);

            m_crossFadeCoroutine = null;
        }

        SetHandleVolumes(
            m_crossFadeToHandles,
            1.0f);

        StopHandlesImmediate(
            m_crossFadeFromHandles);

        ClearCrossFadeState();
    }

    /// <summary>
    /// クロスフェード管理情報を初期化します。
    /// </summary>
    private void ClearCrossFadeState()
    {
        m_crossFadeCoroutine = null;
        m_crossFadeFromHandles = null;
        m_crossFadeToHandles = null;
    }

    /// <summary>
    /// 指定キーに対応する有効な再生ハンドルを取得します。
    /// </summary>
    /// <returns>
    /// true：有効なハンドルがあります。
    /// false：対象がありません。
    /// </returns>
    private bool TryGetActiveHandles(
        PlaybackKey key,
        out List<AudioSequentialHandle> handles)
    {
        handles = null;

        if (!m_activeHandles.TryGetValue(
                key,
                out List<AudioSequentialHandle> registeredHandles))
        {
            return false;
        }

        bool hasActiveHandle = false;

        foreach (AudioSequentialHandle handle in
                 registeredHandles)
        {
            if (handle != null &&
                handle.IsActive && !handle.IsStopping)
            {
                hasActiveHandle = true;
                break;
            }
        }

        if (!hasActiveHandle)
        {
            return false;
        }

        handles = registeredHandles;
        return true;
    }

    /// <summary>
    /// 2つのシーケンスの音量を補間し、
    /// 完了後に遷移元だけをENDなしで停止します。
    /// </summary>
    private IEnumerator CrossFadeRoutine(
        List<AudioSequentialHandle> fromHandles,
        List<AudioSequentialHandle> toHandles,
        float duration,
        double fadeStartDspTime = -1.0)
    {
        double startDspTime =
            fadeStartDspTime >= 0.0
                ? fadeStartDspTime
                : AudioSettings.dspTime;

        // LOOP予約再生を使用する場合は、
        // 実際の開始DSP時刻までは遷移元を最大音量で維持します。
        while (HasActiveHandles(toHandles) &&
               AudioSettings.dspTime <
                   startDspTime)
        {
            yield return null;
        }

        while (true)
        {
            if (!HasActiveHandles(
                    toHandles))
            {
                StopHandlesImmediate(
                    fromHandles);

                ClearCrossFadeState();
                yield break;
            }

            float progress =
                Mathf.Clamp01(
                    (float)(
                        (AudioSettings.dspTime -
                         startDspTime) /
                        duration));

            SetHandleVolumes(
                fromHandles,
                1.0f - progress);

            SetHandleVolumes(
                toHandles,
                progress);

            if (progress >= 1.0f)
            {
                break;
            }

            yield return null;
        }

        SetHandleVolumes(
            toHandles,
            1.0f);

        StopHandlesImmediate(
            fromHandles);

        ClearCrossFadeState();
    }

    /// <summary>
    /// リスト内に有効なシーケンスが存在するか確認します。
    /// </summary>
    private static bool HasActiveHandles(
        List<AudioSequentialHandle> handles)
    {
        if (handles == null)
        {
            return false;
        }

        foreach (AudioSequentialHandle handle in
                 handles)
        {
            if (handle != null &&
                handle.IsActive)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 有効なシーケンスへ音量倍率を適用します。
    /// </summary>
    private static void SetHandleVolumes(
        List<AudioSequentialHandle> handles,
        float multiplier)
    {
        if (handles == null)
        {
            return;
        }

        foreach (AudioSequentialHandle handle in
                 handles)
        {
            if (handle != null &&
                handle.IsActive)
            {
                handle.SetVolumeMultiplier(
                    multiplier);
            }
        }
    }

    /// <summary>
    /// ENDを鳴らさずに有効なシーケンスを停止します。
    /// </summary>
    private static void StopHandlesImmediate(
        List<AudioSequentialHandle> handles)
    {
        if (handles == null)
        {
            return;
        }

        foreach (AudioSequentialHandle handle in
                 handles)
        {
            if (handle != null &&
                handle.IsActive)
            {
                handle.StopImmediate();
            }
        }
    }

    /// <summary>
    /// 同じAssetの音声セットがすでに動作しているか調べます。
    /// </summary>
    private bool HasActiveAsset(AudioSequentialAsset asset)
    {
        foreach (KeyValuePair<PlaybackKey, List<AudioSequentialHandle>> pair in m_activeHandles)
        {
            if (!ReferenceEquals(pair.Key.Asset, asset))
            {
                continue;
            }

            foreach (AudioSequentialHandle handle in pair.Value)
            {
                if (handle != null && handle.IsActive && !handle.IsStopping)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// 列挙中に辞書を変更しないよう、対象を取り出してから停止します。
    /// </summary>
    private void StopKeys(List<PlaybackKey> keys, bool immediate)
    {
        foreach (PlaybackKey key in keys)
        {
            if (!m_activeHandles.TryGetValue(key, out List<AudioSequentialHandle> handles))
            {
                continue;
            }

            CompleteCrossFadeIfIncoming(handles);
            m_activeHandles.Remove(key);
            StopHandles(handles, immediate);
        }
    }

    /// <summary>
    /// 管理対象から解除して音声を停止します。
    /// </summary>
    /// <returns>true：停止対象がありました。false：対象なし。</returns>
    private bool StopHandles(List<AudioSequentialHandle> handles, bool immediate)
    {
        bool hasStopped = false;
        foreach (AudioSequentialHandle handle in handles)
        {
            if (handle == null)
            {
                continue;
            }

            handle.Finished -= OnPlaybackFinished;
            if (!handle.IsActive)
            {
                continue;
            }

            hasStopped = true;
            if (immediate)
            {
                handle.StopImmediate();
            }
            else
            {
                handle.Stop();
            }
        }

        return hasStopped;
    }

    /// <summary>
    /// 自然終了したハンドルを管理対象から取り除きます。
    /// </summary>
    private void OnPlaybackFinished(AudioSequentialHandle handle)
    {
        handle.Finished -= OnPlaybackFinished;

        List<PlaybackKey> emptyKeys = new List<PlaybackKey>();
        foreach (KeyValuePair<PlaybackKey, List<AudioSequentialHandle>> pair in m_activeHandles)
        {
            pair.Value.Remove(handle);
            if (pair.Value.Count == 0)
            {
                emptyKeys.Add(pair.Key);
            }
        }

        foreach (PlaybackKey key in emptyKeys)
        {
            m_activeHandles.Remove(key);
        }
    }

    private void OnDisable()
    {
        StopAllImmediate();
    }
}

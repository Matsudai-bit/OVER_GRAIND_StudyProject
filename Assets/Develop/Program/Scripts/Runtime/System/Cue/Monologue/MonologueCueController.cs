using System.Collections;
using UnityEngine;

/// <summary>
/// 独り言Cueの再生、切り替え、終了通知を管理します。
/// </summary>
[DisallowMultipleComponent]
public sealed class MonologueCueController : MonoBehaviour
{
    // 表示を担当するView
    [SerializeField, Header("依存コンポーネント")]
    private MonologueCueView m_view;

    // Cueの開始・終了要求を受け取るイベント
    [SerializeField, Header("Cueイベント")]
    private GameplayCueRequestEvent m_requestEvent;

    // Cueの開始・終了を通知するイベント
    [SerializeField]
    private GameplayCueChangedEvent m_changedEvent;

    // 登録済みの要求イベント（解除時に同じアセットを使用する）
    private GameplayCueRequestEvent m_registeredRequestEvent;

    // 全独り言で共通の演出設定
    [SerializeField, Header("共通データ")]
    private MonologueCueSettings m_settings;

    // 現在再生しているCueと、次に再生するCue
    private MonologueCueAsset m_currentCue;
    private MonologueCueAsset m_pendingCue;

    // 終了要求とコルーチンの実行状態
    private bool m_stopRequested;
    private bool m_isRunning;

    // 無効化された再生処理を識別する世代番号
    private int m_runVersion;

    /// <summary> 実際に再生しているCueを取得します。 </summary>
    public MonologueCueAsset CurrentCue => m_currentCue;

    private float DeltaTime => m_settings.UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

    private void OnEnable()
    {
        // イベントが未設定の場合は要求を購読しない
        if (m_requestEvent == null || m_changedEvent == null)
        {
            Debug.LogWarning("独り言Cueの要求イベントまたは状態変更イベントが未設定です。", this);
            return;
        }

        m_registeredRequestEvent = m_requestEvent;
        m_registeredRequestEvent.RegisterListener(HandleCueRequest);
    }

    private void OnDisable()
    {
        // 再生終了の通知より先に要求イベントの購読を解除する
        if (m_registeredRequestEvent != null)
        {
            m_registeredRequestEvent.UnregisterListener(HandleCueRequest);
        }

        m_registeredRequestEvent = null;

        // 非表示化と通知を保証し、保留中の要求は破棄する
        ++m_runVersion;
        StopAllCoroutines();
        MonologueCueAsset finishedCue = m_currentCue;
        m_currentCue = null;
        m_pendingCue = null;
        m_stopRequested = false;
        m_isRunning = false;
        if (m_view != null)
        {
            m_view.ResetView();
        }

        if (finishedCue != null)
        {
            NotifyCueChanged(finishedCue, GameplayCueEventType.FINISHED);
        }
    }

    /// <summary>
    /// Cue要求イベントを受け取り、独り言Cueのみ処理します。
    /// </summary>
    /// <param name="eventData">Cue要求情報。</param>
    private void HandleCueRequest(GameplayCueRequestEventData eventData)
    {
        if (eventData.Cue == null || eventData.Cue.CueType != GameplayCueType.MONOLOGUE)
        {
            return;
        }

        if (eventData.Cue is not MonologueCueAsset cue)
        {
            Debug.LogWarning("MONOLOGUEにはMonologueCueAssetを使用してください。", this);
            return;
        }

        switch (eventData.RequestType)
        {
            case GameplayCueRequestType.START:
                RequestStart(cue);
                break;
            case GameplayCueRequestType.FINISH:
                RequestFinish(cue);
                break;
            default:
                Debug.LogWarning($"未対応の独り言Cue要求: {eventData.RequestType}", this);
                break;
        }
    }

    /// <summary>
    /// 独り言Cueの再生を要求します。
    /// </summary>
    /// <param name="cue">再生する独り言Cue。</param>
    private void RequestStart(MonologueCueAsset cue)
    {
        if (!isActiveAndEnabled || cue == null)
        {
            return;
        }

        // 同一アセットの重複発火は再生中・保留中とも無視する
        if (cue == m_currentCue || cue == m_pendingCue)
        {
            return;
        }

        if (m_view == null || !m_view.IsReady || m_settings == null)
        {
            Debug.LogWarning("独り言CueのViewまたは共通設定が未設定・無効です。", this);
            return;
        }

        if (!cue.TryValidate(out string error))
        {
            Debug.LogWarning($"{cue.name}: {error}", cue);
            return;
        }

        // 別アセットは現在のCueをフェードアウトさせ、最新の要求に切り替える
        m_pendingCue = cue;
        if (m_currentCue != null)
        {
            m_stopRequested = true;
        }

        if (!m_isRunning)
        {
            m_isRunning = true;
            int runVersion = ++m_runVersion;
            StartCoroutine(RunCues(runVersion));
        }
    }

    /// <summary>
    /// 指定した独り言Cueの終了を要求します。
    /// </summary>
    /// <param name="cue">終了する独り言Cue。</param>
    private void RequestFinish(MonologueCueAsset cue)
    {
        if (cue == null)
        {
            return;
        }

        // 保留中なら再生を取り消し、再生中ならフェードアウトへ進める
        if (cue == m_pendingCue)
        {
            m_pendingCue = null;
        }

        if (cue == m_currentCue)
        {
            m_stopRequested = true;
        }
    }

    /// <summary>
    /// 保留中のCueを順次処理し、再生処理を一つに維持します。
    /// </summary>
    private IEnumerator RunCues(int runVersion)
    {
        while (runVersion == m_runVersion && m_pendingCue != null)
        {
            MonologueCueAsset cue = m_pendingCue;
            m_pendingCue = null;
            m_currentCue = cue;
            m_stopRequested = false;
            m_view.ResetView();

            // 待機時間を含むCueのライフサイクルを開始する
            NotifyCueChanged(cue, GameplayCueEventType.STARTED);
            if (runVersion != m_runVersion)
            {
                yield break;
            }

            yield return PlayCue(cue);
            if (runVersion != m_runVersion)
            {
                yield break;
            }

            // 中断時も自然終了時も現在の透過率からフェードアウトする
            yield return FadeTo(0.0f, m_settings.FadeOutDuration, false);
            if (runVersion != m_runVersion)
            {
                yield break;
            }

            m_view.ResetView();
            m_currentCue = null;
            m_stopRequested = false;
            NotifyCueChanged(cue, GameplayCueEventType.FINISHED);
        }

        if (runVersion == m_runVersion)
        {
            m_isRunning = false;
        }
    }

    /// <summary>
    /// 出現待ち、背景表示、連続ページの再生を行います。
    /// </summary>
    private IEnumerator PlayCue(MonologueCueAsset cue)
    {
        yield return WaitDuration(m_settings.AppearanceDelay);
        if (m_stopRequested)
        {
            yield break;
        }

        yield return FadeTo(1.0f, m_settings.FadeInDuration, true);
        if (m_stopRequested)
        {
            yield break;
        }

        // ページ間は背景を維持し、文字だけを入れ替える
        foreach (MonologueCuePage page in cue.Pages)
        {
            if (m_stopRequested)
            {
                yield break;
            }

            if (!m_view.TryPrepareText(page.Text, out int characterCount, out string error))
            {
                Debug.LogWarning($"{cue.name}: {error}", cue);
                yield break;
            }

            yield return RevealText(characterCount);
            if (m_stopRequested)
            {
                yield break;
            }

            // 全文表示を終えてから指定秒数を計測する
            yield return WaitDuration(page.DisplayDuration);
        }
    }

    /// <summary>
    /// 現在の透過率から指定した透過率へ変化させます。
    /// </summary>
    private IEnumerator FadeTo(float targetAlpha, float duration, bool canInterrupt)
    {
        float startAlpha = m_view.Alpha;
        if (canInterrupt && m_stopRequested)
        {
            yield break;
        }

        if (duration <= 0.0f || Mathf.Approximately(startAlpha, targetAlpha))
        {
            m_view.SetAlpha(targetAlpha);
            yield break;
        }

        float elapsedTime = 0.0f;
        while (elapsedTime < duration)
        {
            yield return null;
            if (canInterrupt && m_stopRequested)
            {
                yield break;
            }

            elapsedTime += DeltaTime;
            m_view.SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, elapsedTime / duration));
        }

        m_view.SetAlpha(targetAlpha);
    }

    /// <summary>
    /// TMPの表示文字数を増やして文字送りを行います。
    /// </summary>
    private IEnumerator RevealText(int characterCount)
    {
        float revealedCount = 0.0f;
        float charactersPerSecond = m_settings.CharactersPerSecond;
        int visibleCount = 0;
        while (visibleCount < characterCount && !m_stopRequested)
        {
            yield return null;
            if (m_stopRequested)
            {
                yield break;
            }

            // フレーム落ち時にも経過時間に応じた文字数を表示する
            revealedCount += charactersPerSecond * DeltaTime;
            int nextCount = Mathf.Min(characterCount, Mathf.FloorToInt(revealedCount));
            if (nextCount != visibleCount)
            {
                visibleCount = nextCount;
                m_view.SetVisibleCharacterCount(visibleCount);
            }
        }
    }

    /// <summary>
    /// 指定秒数だけ待機します。終了要求があれば中断します。
    /// </summary>
    private IEnumerator WaitDuration(float duration)
    {
        float elapsedTime = 0.0f;
        while (elapsedTime < duration && !m_stopRequested)
        {
            yield return null;
            elapsedTime += DeltaTime;
        }
    }

    /// <summary>
    /// 既存のCue状態変更データを通知します。
    /// </summary>
    private void NotifyCueChanged(MonologueCueAsset cue, GameplayCueEventType eventType)
    {
        if (m_changedEvent == null)
        {
            return;
        }

        GameplayCueChangedEventData eventData =
            new GameplayCueChangedEventData(cue, eventType);

        m_changedEvent.Raise(eventData);
    }
}

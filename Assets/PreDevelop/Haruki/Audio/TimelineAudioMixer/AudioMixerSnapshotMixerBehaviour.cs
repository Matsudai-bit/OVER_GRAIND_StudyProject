using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;

/// <summary>
/// 複数のスナップショットクリップをブレンドして AudioMixer に適用するミキサーです。
/// </summary>
public class AudioMixerSnapshotMixerBehaviour : PlayableBehaviour
{
    // 即座にスナップショットを反映させるための遷移時間定数
    private const float INSTANT_TRANSITION_TIME = 0.0f;

    // 計算対象とする最小ウェイトの閾値定数
    private const float MIN_WEIGHT_THRESHOLD = 0.0001f;

    // ブレンド対象のスナップショット格納用リスト
    private List<AudioMixerSnapshot> m_activeSnapshots = new List<AudioMixerSnapshot>();

    // ブレンド対象のウェイト格納用リスト
    private List<float> m_activeWeights = new List<float>();

    /// <summary>
    /// フレームごとに各クリップのウェイトを計算し、スナップショットをブレンドします。
    /// </summary>
    /// <param name="playable">自身の Playable。</param>
    /// <param name="info">フレーム情報。</param>
    /// <param name="playerData">トラックにバインドされた AudioMixer。</param>
    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        // バインドされたオブジェクトを AudioMixer として取得
        AudioMixer boundMixer = playerData as AudioMixer;
        if (boundMixer == null)
        {
            return;
        }

        // トラック上のクリップ数を取得
        int inputCount = playable.GetInputCount();
        if (inputCount == 0)
        {
            return;
        }

        // 前フレームのリストをクリア
        m_activeSnapshots.Clear();
        m_activeWeights.Clear();

        // 現在再生中（ウェイトが閾値より大きい）のクリップを収集
        for (int i = 0; i < inputCount; i++)
        {
            float inputWeight = playable.GetInputWeight(i);
            if (inputWeight <= MIN_WEIGHT_THRESHOLD)
            {
                continue;
            }

            // クリップから Behaviour を取得
            var inputPlayable = (ScriptPlayable<AudioMixerSnapshotBehaviour>)playable.GetInput(i);
            AudioMixerSnapshotBehaviour behaviour = inputPlayable.GetBehaviour();

            // スナップショットの null チェックおよび対象ミキサーの一致確認
            if (behaviour != null && behaviour.Snapshot != null)
            {
                if (behaviour.Snapshot.audioMixer == boundMixer)
                {
                    m_activeSnapshots.Add(behaviour.Snapshot);
                    m_activeWeights.Add(inputWeight);
                }
            }
        }

        // 有効なスナップショットが存在する場合のみミキサーへブレンドを適用
        if (m_activeSnapshots.Count > 0)
        {
            // Timeline 側で毎フレームのウェイト補間を行うため、遷移時間は 0 秒を指定
            boundMixer.TransitionToSnapshots(
                m_activeSnapshots.ToArray(),
                m_activeWeights.ToArray(),
                INSTANT_TRANSITION_TIME
            );
        }
    }
}
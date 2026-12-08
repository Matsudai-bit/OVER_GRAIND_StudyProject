using UnityEngine;
using UnityEngine.Playables;

namespace ControllerRumbleSystem
{
    /// <summary>
    /// Timelineのクリップ時刻から振動を評価します。物理出力は行いません。
    /// </summary>
    public sealed class ControllerRumbleBehaviour : PlayableBehaviour
    {
        // 評価対象の振動パターンです。
        private ControllerRumblePattern m_pattern;
        // クリップ固有の強度倍率です。
        private float m_strengthMultiplier;
        // 距離減衰を使用するかどうかです。
        private bool m_useDistanceAttenuation;
        // 距離減衰の基準となる発生源Transformです。
        private Transform m_followTarget;
        // クリップ長に対する再生時間モードです。
        private ControllerRumbleClipTimeMode m_timeMode;
        // 1周期の基準長さ（秒）です。
        private float m_cycleDuration;
        // 配置されたクリップ長に基準周期を自動一致させるかどうかです。
        private bool m_autoSyncDurationWithClip;

        /// <summary>
        /// クリップの評価に必要なパラメータを初期化します。
        /// </summary>
        /// <param name="pattern">評価する振動パターン。</param>
        /// <param name="strengthMultiplier">強度倍率（0～1）。</param>
        /// <param name="useDistanceAttenuation">距離減衰を使用するか。</param>
        /// <param name="followTarget">振動発生源のTransform。</param>
        /// <param name="timeMode">クリップ長に対する時間モード。</param>
        /// <param name="cycleDuration">1周期の基準時間（秒）。</param>
        /// <param name="autoSyncDurationWithClip">クリップ長に基準周期を自動同期するか。</param>
        internal void Initialize(
            ControllerRumblePattern pattern,
            float strengthMultiplier,
            bool useDistanceAttenuation,
            Transform followTarget,
            ControllerRumbleClipTimeMode timeMode = ControllerRumbleClipTimeMode.STRETCH_TO_CLIP,
            float cycleDuration = 0.2f,
            bool autoSyncDurationWithClip = false)
        {
            m_pattern = pattern;
            m_strengthMultiplier = Mathf.Clamp01(strengthMultiplier);
            m_useDistanceAttenuation = useDistanceAttenuation;
            m_followTarget = followTarget;
            m_timeMode = timeMode;
            m_cycleDuration = Mathf.Max(ControllerRumblePreset.MIN_DURATION, cycleDuration);
            m_autoSyncDurationWithClip = autoSyncDurationWithClip;
        }

        /// <summary>
        /// クリップ内時刻から当フレームの振動サンプルを評価します。
        /// </summary>
        /// <param name="localTime">クリップ内の経過時間（秒）。</param>
        /// <param name="duration">Timeline上のクリップ長（秒）。</param>
        /// <param name="weight">Timelineのブレンド重み（0～1）。</param>
        /// <param name="listener">3D振動の受信位置Transform。</param>
        /// <param name="sample">評価された振動サンプル。</param>
        /// <returns>
        /// true：有効な振動サンプルの評価に成功しました。
        /// false：再生範囲外、または必要な参照が不足しているため評価できません。
        /// </returns>
        internal bool TryEvaluate(
            double localTime,
            double duration,
            float weight,
            Transform listener,
            out ControllerRumbleTimelineSample sample)
        {
            sample = default;
            if (m_pattern == null || duration <= 0.0 || weight <= 0f || localTime < 0.0 || localTime >= duration)
            {
                return false;
            }

            // 自動調整が有効な場合はTimeline上の配置長を基準周期として扱います。
            float activeCycleDuration = m_autoSyncDurationWithClip
                ? Mathf.Max(ControllerRumblePreset.MIN_DURATION, (float)duration)
                : Mathf.Max(ControllerRumblePreset.MIN_DURATION, m_cycleDuration);

            // 時間モードに応じて正規化進行度（0～1）を算出します。
            float progress;
            switch (m_timeMode)
            {
                case ControllerRumbleClipTimeMode.REPEAT_BY_DURATION:
                    progress = Mathf.Repeat((float)localTime, activeCycleDuration) / activeCycleDuration;
                    break;

                case ControllerRumbleClipTimeMode.CLAMP_BY_DURATION:
                    if (localTime >= activeCycleDuration)
                    {
                        return false;
                    }
                    progress = (float)(localTime / activeCycleDuration);
                    break;

                default:
                    progress = (float)(localTime / duration);
                    break;
            }

            // 3D距離減衰が有効な場合はListenerとの距離から減衰率を求めます。
            float attenuation = 1f;
            if (m_useDistanceAttenuation)
            {
                if (listener == null || m_followTarget == null)
                {
                    return false;
                }
                attenuation = m_pattern.EvaluateDistance(Vector3.Distance(listener.position, m_followTarget.position));
            }

            Vector2 motors = m_pattern.Evaluate(progress) * (Mathf.Clamp01(weight) * m_strengthMultiplier * attenuation);
            sample = new ControllerRumbleTimelineSample(motors, m_pattern.Priority, Time.frameCount);
            return true;
        }
    }
}
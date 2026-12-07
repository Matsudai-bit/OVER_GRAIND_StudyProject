using UnityEngine;
using UnityEngine.Playables;

namespace ControllerRumbleSystem
{
    /// <summary>Timelineのクリップ時刻から振動を評価します。物理出力は行いません。</summary>
    public sealed class ControllerRumbleBehaviour : PlayableBehaviour
    {
        private ControllerRumblePattern m_pattern;
        private float m_strengthMultiplier;
        private bool m_useDistanceAttenuation;
        private Transform m_followTarget;

        internal void Initialize(ControllerRumblePattern pattern, float strengthMultiplier,
            bool useDistanceAttenuation, Transform followTarget)
        {
            m_pattern = pattern;
            m_strengthMultiplier = Mathf.Clamp01(strengthMultiplier);
            m_useDistanceAttenuation = useDistanceAttenuation;
            m_followTarget = followTarget;
        }

        internal bool TryEvaluate(double localTime, double duration, float weight, Transform listener,
            out ControllerRumbleTimelineSample sample)
        {
            sample = default;
            if (m_pattern == null || duration <= 0.0 || weight <= 0f || localTime < 0.0 || localTime >= duration)
                return false;
            float attenuation = 1f;
            if (m_useDistanceAttenuation)
            {
                if (listener == null || m_followTarget == null) return false;
                attenuation = m_pattern.EvaluateDistance(Vector3.Distance(listener.position, m_followTarget.position));
            }
            // プリセット長ではなくTimeline上のクリップ長を1周期として扱います。
            Vector2 motors = m_pattern.Evaluate((float)(localTime / duration))
                * (Mathf.Clamp01(weight) * m_strengthMultiplier * attenuation);
            sample = new ControllerRumbleTimelineSample(motors, m_pattern.Priority, Time.frameCount);
            return true;
        }
    }
}

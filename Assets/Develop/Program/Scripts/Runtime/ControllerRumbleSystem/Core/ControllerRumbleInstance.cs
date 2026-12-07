using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>個別の再生状態を保持し、時間・距離減衰を評価します。</summary>
    internal sealed class ControllerRumbleInstance
    {
        private readonly ControllerRumbleRequest m_request;
        private readonly float m_duration;
        private readonly bool m_loop;
        private float m_elapsedTime;
        private float m_strengthMultiplier;

        internal bool IsPlaying { get; private set; } = true;
        internal Transform Target => m_request.Target;
        internal ControllerRumbleSpace Space => m_request.Space;
        internal int Priority => m_request.Preset.Pattern.Priority;

        internal ControllerRumbleInstance(ControllerRumbleRequest request)
        {
            m_request = request;
            m_duration = request.Preset.Duration;
            m_loop = request.LoopOverride ?? request.Preset.Loop;
            m_strengthMultiplier = request.StrengthMultiplier;
        }

        internal void SetStrengthMultiplier(float strength) => m_strengthMultiplier = Mathf.Clamp01(strength);
        internal void Stop() => IsPlaying = false;

        // 先に現在の時刻を評価するため、初回はカーブの0地点から始まります。
        internal bool TryEvaluate(Transform listener, out Vector2 motors)
        {
            motors = Vector2.zero;
            if (!IsPlaying || m_request.Preset == null || m_request.Preset.Pattern == null)
            {
                Stop();
                return false;
            }
            if (Space == ControllerRumbleSpace.FOLLOW_TARGET && Target == null)
            {
                Stop();
                return false;
            }

            float attenuation = 1f;
            if (Space != ControllerRumbleSpace.TWO_DIMENSIONAL)
            {
                // リスナーが一時的に不在でも時間は進行させます。
                if (listener == null) return false;
                Vector3 position = Space == ControllerRumbleSpace.FOLLOW_TARGET
                    ? Target.position : m_request.Position;
                attenuation = m_request.Preset.Pattern.EvaluateDistance(Vector3.Distance(listener.position, position));
            }
            motors = m_request.Preset.Pattern.Evaluate(m_elapsedTime / m_duration)
                * (attenuation * m_strengthMultiplier);
            return true;
        }

        internal void Advance(float deltaTime)
        {
            if (!IsPlaying) return;
            m_elapsedTime += Mathf.Max(0f, deltaTime);
            if (m_loop) m_elapsedTime = Mathf.Repeat(m_elapsedTime, m_duration);
            else if (m_elapsedTime >= m_duration) Stop();
        }
    }
}

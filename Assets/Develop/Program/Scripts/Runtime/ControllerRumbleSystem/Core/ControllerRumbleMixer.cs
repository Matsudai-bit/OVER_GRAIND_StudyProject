using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>複数の振動を物理モーター2系統の出力に集約します。</summary>
    public sealed class ControllerRumbleMixer
    {
        private ControllerRumbleBlendMode m_mode;
        private Vector2 m_motors;
        private int m_bestPriority;
        private float m_bestStrength;
        private bool m_hasSample;

        /// <summary>新しい合成処理を開始します。</summary>
        public void Begin(ControllerRumbleBlendMode mode)
        {
            m_mode = mode;
            m_motors = Vector2.zero;
            m_bestPriority = int.MinValue;
            m_bestStrength = 0f;
            m_hasSample = false;
        }

        // 距離・時刻・個別倍率を適用済みのサンプルを評価します。
        /// <summary>評価済みの振動を合成します。</summary>
        public void Add(Vector2 motors, int priority)
        {
            motors = new Vector2(Mathf.Clamp01(motors.x), Mathf.Clamp01(motors.y));
            if (motors.x <= 0f && motors.y <= 0f) return;
            switch (m_mode)
            {
                case ControllerRumbleBlendMode.PRIORITY:
                    if (!m_hasSample || priority > m_bestPriority)
                    {
                        m_bestPriority = priority;
                        m_motors = motors;
                    }
                    else if (priority == m_bestPriority) m_motors = Vector2.Max(m_motors, motors);
                    break;
                case ControllerRumbleBlendMode.STRONGEST:
                    float strength = motors.x + motors.y;
                    if (!m_hasSample || strength > m_bestStrength)
                    {
                        m_bestStrength = strength;
                        m_motors = motors;
                    }
                    else if (strength == m_bestStrength) m_motors = Vector2.Max(m_motors, motors);
                    break;
                case ControllerRumbleBlendMode.ADDITIVE:
                    m_motors += motors;
                    break;
                default:
                    m_motors = Vector2.Max(m_motors, motors);
                    break;
            }
            m_hasSample = true;
        }

        /// <summary>合成結果に全体倍率を適用します。</summary>
        public Vector2 GetOutput(float masterStrength)
        {
            // マスター倍率は合成・飽和の後で適用します。
            return new Vector2(Mathf.Clamp01(m_motors.x), Mathf.Clamp01(m_motors.y))
                * Mathf.Clamp01(masterStrength);
        }
    }
}

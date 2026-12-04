using System;
using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>左右のモーターと距離減衰の共通設定です。</summary>
    [Serializable]
    public sealed class ControllerRumblePattern
    {
        [Header("低周波モーター（通常は左）")]
        [SerializeField, Range(0f, 1f)] private float m_lowStrength = 0.5f;
        [SerializeField] private AnimationCurve m_lowCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [Header("高周波モーター（通常は右）")]
        [SerializeField, Range(0f, 1f)] private float m_highStrength = 0.5f;
        [SerializeField] private AnimationCurve m_highCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [Header("競合制御")]
        [SerializeField] private int m_priority = 0;
        [Header("距離減衰（3D再生時のみ）")]
        [SerializeField, Min(0f)] private float m_minDistance = 2f;
        [SerializeField, Min(0f)] private float m_maxDistance = 20f;
        [SerializeField] private AnimationCurve m_distanceCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        /// <summary>優先度を取得します。大きいほど優先されます。</summary>
        public int Priority => m_priority;

        /// <summary>正規化時刻から左右の振動を評価します。</summary>
        /// <param name="progress">再生位置（0～1）。</param>
        /// <returns>低周波・高周波の出力。</returns>
        public Vector2 Evaluate(float progress)
        {
            progress = Mathf.Clamp01(progress);
            return new Vector2(
                Mathf.Clamp01(m_lowStrength) * EvaluateCurve(m_lowCurve, progress),
                Mathf.Clamp01(m_highStrength) * EvaluateCurve(m_highCurve, progress));
        }

        /// <summary>距離から振動の減衰倍率を取得します。</summary>
        /// <param name="distance">発生源と受信位置の距離。</param>
        /// <returns>減衰倍率（0～1）。</returns>
        public float EvaluateDistance(float distance)
        {
            // 不正な距離設定でもゼロ除算しないようにします。
            float minDistance = Mathf.Max(0f, m_minDistance);
            float maxDistance = Mathf.Max(minDistance, m_maxDistance);
            if (distance <= minDistance) return 1f;
            if (distance >= maxDistance) return 0f;
            return EvaluateCurve(m_distanceCurve, (distance - minDistance) / (maxDistance - minDistance));
        }

        private static float EvaluateCurve(AnimationCurve curve, float progress)
        {
            return Mathf.Clamp01(curve == null ? 1f : curve.Evaluate(progress));
        }
    }
}

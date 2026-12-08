using System;
using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>
    /// 左右のモーター波形、全体質感、優先度、距離減衰の共通設定です。
    /// </summary>
    [Serializable]
    public sealed class ControllerRumblePattern
    {
        // 初撃アタック時間割合の最小値と最大値です。
        private const float MIN_PUNCH_DURATION = 0.01f;
        private const float MAX_PUNCH_DURATION = 0.30f;

        [Header("全体質感・初撃アタック")]
        // 低周波（重み: -1）と高周波（鋭さ: +1）の出力バランスです。
        [SerializeField, Range(-1f, 1f)] private float m_toneBalance = 0f;
        // 再生開始直後に付加する初撃アタック（立ち上がり強調）の強度です。
        [SerializeField, Range(0f, 1f)] private float m_punchStrength = 0f;
        // 初撃アタックが持続する時間割合です。
        [SerializeField, Range(MIN_PUNCH_DURATION, MAX_PUNCH_DURATION)] private float m_punchDuration = 0.06f;

        [Header("低周波モーター（通常は左：重み・衝撃）")]
        // 低周波モーターの基本強度です。
        [SerializeField, Range(0f, 1f)] private float m_lowStrength = 0.5f;
        // 低周波モーターのカスタム時間変化カーブです。
        [SerializeField] private AnimationCurve m_lowCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        // 低周波モーターの詳細エンベロープ・パルス変調プロファイルです。
        [SerializeField] private ControllerRumbleMotorProfile m_lowProfile = new ControllerRumbleMotorProfile();

        [Header("高周波モーター（通常は右：鋭さ・振動）")]
        // 高周波モーターの基本強度です。
        [SerializeField, Range(0f, 1f)] private float m_highStrength = 0.5f;
        // 高周波モーターのカスタム時間変化カーブです。
        [SerializeField] private AnimationCurve m_highCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        // 高周波モーターの詳細エンベロープ・パルス変調プロファイルです。
        [SerializeField] private ControllerRumbleMotorProfile m_highProfile = new ControllerRumbleMotorProfile();

        [Header("競合制御")]
        // 複数振動が競合した際の優先度です。
        [SerializeField] private int m_priority = 0;

        [Header("距離減衰（3D再生時のみ）")]
        // 減衰が始まる最小距離（これ以内は100%出力）です。
        [SerializeField, Min(0f)] private float m_minDistance = 2f;
        // 振動が0になる最大距離です。
        [SerializeField, Min(0f)] private float m_maxDistance = 20f;
        // 最小距離から最大距離までの減衰カーブです。
        [SerializeField] private AnimationCurve m_distanceCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        /// <summary>優先度を取得します。大きいほど優先されます。</summary>
        public int Priority => m_priority;

        /// <summary>低周波モーターの詳細設定プロファイルを取得します。</summary>
        public ControllerRumbleMotorProfile LowProfile => m_lowProfile;

        /// <summary>高周波モーターの詳細設定プロファイルを取得します。</summary>
        public ControllerRumbleMotorProfile HighProfile => m_highProfile;

        /// <summary>
        /// 正規化時刻から左右のモーター出力を評価します。
        /// </summary>
        /// <param name="progress">再生位置（0～1）。</param>
        /// <returns>低周波（x）・高周波（y）の評価済み出力。</returns>
        public Vector2 Evaluate(float progress)
        {
            progress = Mathf.Clamp01(progress);

            // 左右それぞれのモータープロファイルから基本波形を評価します。
            float lowOutput = m_lowProfile != null
                ? m_lowProfile.EvaluateMotor(progress, m_lowStrength, m_lowCurve)
                : Mathf.Clamp01(m_lowStrength) * EvaluateCurve(m_lowCurve, progress);

            float highOutput = m_highProfile != null
                ? m_highProfile.EvaluateMotor(progress, m_highStrength, m_highCurve)
                : Mathf.Clamp01(m_highStrength) * EvaluateCurve(m_highCurve, progress);

            // 初撃アタック強調が設定されている場合は開始直後の立ち上がりをブーストします。
            if (m_punchStrength > 0f)
            {
                float safePunchDuration = Mathf.Clamp(m_punchDuration, MIN_PUNCH_DURATION, MAX_PUNCH_DURATION);
                if (progress < safePunchDuration)
                {
                    float punchProgress = progress / safePunchDuration;
                    float inverse = 1f - punchProgress;
                    float punchBoost = Mathf.Clamp01(m_punchStrength) * (inverse * inverse);

                    if (m_lowStrength > 0f || m_highStrength <= 0f)
                    {
                        lowOutput = Mathf.Clamp01(lowOutput + punchBoost);
                    }
                    if (m_highStrength > 0f || m_lowStrength <= 0f)
                    {
                        highOutput = Mathf.Clamp01(highOutput + punchBoost);
                    }
                }
            }

            // 重み（低周波）と鋭さ（高周波）のトーンバランスを反映します。
            float balance = Mathf.Clamp(m_toneBalance, -1f, 1f);
            float lowBalanceScale = balance > 0f ? (1f - balance) : 1f;
            float highBalanceScale = balance < 0f ? (1f + balance) : 1f;

            return new Vector2(
                Mathf.Clamp01(lowOutput * lowBalanceScale),
                Mathf.Clamp01(highOutput * highBalanceScale));
        }

        /// <summary>
        /// 距離から振動の減衰倍率を取得します。
        /// </summary>
        /// <param name="distance">発生源と受信位置の距離。</param>
        /// <returns>減衰倍率（0～1）。</returns>
        public float EvaluateDistance(float distance)
        {
            // 不正な距離設定でもゼロ除算しないようにします。
            float minDistance = Mathf.Max(0f, m_minDistance);
            float maxDistance = Mathf.Max(minDistance, m_maxDistance);
            if (distance <= minDistance)
            {
                return 1f;
            }
            if (distance >= maxDistance)
            {
                return 0f;
            }
            return EvaluateCurve(m_distanceCurve, (distance - minDistance) / (maxDistance - minDistance));
        }

        /// <summary>
        /// 別の振動パターンからすべての設定値をディープコピーします。
        /// </summary>
        /// <param name="source">コピー元の振動パターン。</param>
        public void CopyFrom(ControllerRumblePattern source)
        {
            if (source == null)
            {
                return;
            }
            m_toneBalance = source.m_toneBalance;
            m_punchStrength = source.m_punchStrength;
            m_punchDuration = source.m_punchDuration;
            m_lowStrength = source.m_lowStrength;
            m_lowCurve = CloneCurve(source.m_lowCurve);
            m_lowProfile.CopyFrom(source.m_lowProfile);
            m_highStrength = source.m_highStrength;
            m_highCurve = CloneCurve(source.m_highCurve);
            m_highProfile.CopyFrom(source.m_highProfile);
            m_priority = source.m_priority;
            m_minDistance = source.m_minDistance;
            m_maxDistance = source.m_maxDistance;
            m_distanceCurve = CloneCurve(source.m_distanceCurve);
        }

        /// <summary>
        /// 指定したクイックテンプレートのパラメータをこのパターンへ適用します。
        /// </summary>
        /// <param name="template">適用するテンプレート種別。</param>
        public void ApplyQuickTemplate(ControllerRumbleQuickTemplate template)
        {
            m_toneBalance = 0f;
            m_lowProfile = m_lowProfile ?? new ControllerRumbleMotorProfile();
            m_highProfile = m_highProfile ?? new ControllerRumbleMotorProfile();

            switch (template)
            {
                case ControllerRumbleQuickTemplate.HEAVY_IMPACT:
                    // 高周波で瞬間的なアタックを作り、低周波で太く重い減衰を残します。
                    m_punchStrength = 0.35f;
                    m_punchDuration = 0.06f;
                    m_lowStrength = 0.95f;
                    m_lowProfile.SetTimeWindow(0f, 1f);
                    m_lowProfile.ConfigureImpact(0.02f, 0.14f, 2.2f, 0f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.NONE);
                    m_highStrength = 0.65f;
                    m_highProfile.SetTimeWindow(0f, 0.45f);
                    m_highProfile.ConfigureImpact(0f, 0.05f, 3.8f, 0f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.NONE);
                    break;

                case ControllerRumbleQuickTemplate.SHARP_HIT:
                    // 高周波主体でキレのある短い打撃感を作ります。
                    m_punchStrength = 0.45f;
                    m_punchDuration = 0.04f;
                    m_lowStrength = 0.45f;
                    m_lowProfile.SetTimeWindow(0f, 0.55f);
                    m_lowProfile.ConfigureImpact(0f, 0.04f, 4.0f, 0f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.NONE);
                    m_highStrength = 0.95f;
                    m_highProfile.SetTimeWindow(0f, 0.85f);
                    m_highProfile.ConfigureImpact(0f, 0.08f, 3.2f, 0f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.NONE);
                    break;

                case ControllerRumbleQuickTemplate.EXPLOSION:
                    // 強烈な初撃の後、低周波の長い揺れと高周波の減速パルスで余韻を表現します。
                    m_punchStrength = 0.60f;
                    m_punchDuration = 0.08f;
                    m_lowStrength = 1.0f;
                    m_lowProfile.SetTimeWindow(0f, 1f);
                    m_lowProfile.ConfigureImpact(0.03f, 0.18f, 1.6f, 0.05f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.SINE, 5f, 0.35f, 0.5f, -0.45f, 0f);
                    m_highStrength = 0.85f;
                    m_highProfile.SetTimeWindow(0f, 0.9f);
                    m_highProfile.ConfigureImpact(0f, 0.10f, 2.4f, 0f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.TRIANGLE, 9f, 0.65f, 0.2f, -0.55f, 0f);
                    break;

                case ControllerRumbleQuickTemplate.RAPID_PULSE:
                    // 矩形パルスでハッキリと刻む連打・連射振動を作ります。
                    m_punchStrength = 0f;
                    m_punchDuration = 0.05f;
                    m_lowStrength = 0.65f;
                    m_lowProfile.SetTimeWindow(0f, 1f);
                    m_lowProfile.ConfigureAdsr(0.02f, 0.1f, 0.9f, 0.1f, 0f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.PULSE, 6f, 1f, 0.45f, 0f, 0f);
                    m_highStrength = 0.90f;
                    m_highProfile.SetTimeWindow(0f, 1f);
                    m_highProfile.ConfigureAdsr(0.01f, 0.1f, 1.0f, 0.08f, 0f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.PULSE, 6f, 1f, 0.35f, 0f, 0f);
                    break;

                case ControllerRumbleQuickTemplate.CONTINUOUS_TREMOR:
                    // 左右で位相をずらしたサイン波で、手元が揺さぶられる持続振動を作ります。
                    m_punchStrength = 0.15f;
                    m_punchDuration = 0.05f;
                    m_lowStrength = 0.80f;
                    m_lowProfile.SetTimeWindow(0f, 1f);
                    m_lowProfile.ConfigureAdsr(0.12f, 0.15f, 0.85f, 0.25f, 0.2f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.SINE, 6f, 0.55f, 0.5f, 0f, 0f);
                    m_highStrength = 0.50f;
                    m_highProfile.SetTimeWindow(0f, 1f);
                    m_highProfile.ConfigureAdsr(0.15f, 0.15f, 0.75f, 0.25f, 0.2f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.SINE, 12f, 0.65f, 0.5f, 0f, 0.5f);
                    break;

                case ControllerRumbleQuickTemplate.CHARGE_UP:
                    // 強度が二次関数的に上昇しながらパルス密度も加速するチャージ演出を作ります。
                    m_punchStrength = 0f;
                    m_punchDuration = 0.05f;
                    m_lowStrength = 0.85f;
                    m_lowProfile.SetTimeWindow(0.1f, 1f);
                    m_lowProfile.ConfigureRamp(0.05f, 1.0f, 2.2f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.SINE, 8f, 0.45f, 0.5f, 0.65f, 0f);
                    m_highStrength = 0.95f;
                    m_highProfile.SetTimeWindow(0f, 1f);
                    m_highProfile.ConfigureRamp(0.15f, 1.0f, 1.6f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.TRIANGLE, 12f, 0.70f, 0.35f, 0.75f, 0f);
                    break;

                case ControllerRumbleQuickTemplate.HEARTBEAT:
                    // 「ドクン、ドクン」という二段鼓動波形を作ります。
                    m_punchStrength = 0f;
                    m_punchDuration = 0.05f;
                    m_lowStrength = 0.90f;
                    m_lowProfile.SetTimeWindow(0f, 1f);
                    m_lowProfile.ConfigureAdsr(0.01f, 0.05f, 1.0f, 0.05f, 0f);
                    m_lowProfile.ConfigureWave(ControllerRumbleWaveType.HEARTBEAT, 2f, 1f, 0.5f, 0f, 0f);
                    m_highStrength = 0.40f;
                    m_highProfile.SetTimeWindow(0f, 1f);
                    m_highProfile.ConfigureAdsr(0.01f, 0.05f, 1.0f, 0.05f, 0f);
                    m_highProfile.ConfigureWave(ControllerRumbleWaveType.HEARTBEAT, 2f, 1f, 0.45f, 0f, 0f);
                    break;
            }
        }

        /// <summary>
        /// AnimationCurveを安全に評価して0～1の値を返します。
        /// </summary>
        private static float EvaluateCurve(AnimationCurve curve, float progress)
        {
            return Mathf.Clamp01(curve == null ? 1f : curve.Evaluate(progress));
        }

        /// <summary>
        /// AnimationCurveのキーフレームを複製して新しいインスタンスを返します。
        /// </summary>
        private static AnimationCurve CloneCurve(AnimationCurve source)
        {
            if (source == null)
            {
                return AnimationCurve.Linear(0f, 1f, 1f, 0f);
            }
            return new AnimationCurve(source.keys)
            {
                preWrapMode = source.preWrapMode,
                postWrapMode = source.postWrapMode
            };
        }
    }
}
using System;
using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>
    /// 単一モーターの時間範囲、エンベロープ形状、パルス変調を保持し評価します。
    /// </summary>
    [Serializable]
    public sealed class ControllerRumbleMotorProfile
    {
        // 区間計算時のゼロ除算を防ぐ最小幅です。
        private const float MIN_TIME_SPAN = 0.0001f;
        // 減衰指数の最小値と最大値です。
        private const float MIN_STEEPNESS = 0.2f;
        private const float MAX_STEEPNESS = 8.0f;
        // スウェル指数の最小値と最大値です。
        private const float MIN_EXPONENT = 0.2f;
        private const float MAX_EXPONENT = 5.0f;
        // パルス周期数の最小値と最大値です。
        private const float MIN_CYCLE_COUNT = 0.5f;
        private const float MAX_CYCLE_COUNT = 40.0f;
        // デューティ比の最小値と最大値です。
        private const float MIN_DUTY_CYCLE = 0.05f;
        private const float MAX_DUTY_CYCLE = 0.95f;
        // 周波数シフトの制限範囲と係数です。
        private const float MAX_FREQUENCY_SHIFT = 0.9f;
        private const float FREQUENCY_SHIFT_FACTOR = 0.75f;
        // ADSRカーブ曲率の底です。
        private const float TENSION_BASE = 3.0f;
        // 鼓動波形の区間定義定数です。
        private const float HEARTBEAT_FIRST_END = 0.18f;
        private const float HEARTBEAT_SECOND_START = 0.24f;
        private const float HEARTBEAT_SECOND_END = 0.48f;
        private const float HEARTBEAT_FIRST_PEAK = 0.75f;

        // シリアライズ未初期化時のゼロ潰れを防止するフラグです。
        [SerializeField, HideInInspector] private bool m_isInitialized = true;

        // 1周期内でのモーター稼働開始位置（0～1）です。
        [SerializeField, Range(0f, 1f)] private float m_startTime = 0f;
        // 1周期内でのモーター稼働終了位置（0～1）です。
        [SerializeField, Range(0f, 1f)] private float m_endTime = 1f;

        // 時間変化のエンベロープ生成モードです。
        [SerializeField] private ControllerRumbleEnvelopeMode m_envelopeMode = ControllerRumbleEnvelopeMode.CUSTOM_CURVE;
        // カスタムカーブ以外のモードでもカーブを乗算フィルタとして適用するかどうかです。
        [SerializeField] private bool m_useCurveAsFilter = false;

        // 立ち上がり時間割合（Impact / ADSR共通）です。
        [SerializeField, Range(0f, 1f)] private float m_attackTime = 0.02f;
        // 最大強度の維持時間割合（Impact用）です。
        [SerializeField, Range(0f, 1f)] private float m_holdTime = 0.08f;
        // 減衰カーブの鋭さ指数（Impact用）です。
        [SerializeField, Range(MIN_STEEPNESS, MAX_STEEPNESS)] private float m_decaySteepness = 2.5f;
        // 減衰後に残る余韻フロア強度（Impact用）です。
        [SerializeField, Range(0f, 1f)] private float m_tailFloor = 0f;

        // 最大強度からSustainへ減衰する時間割合（ADSR用）です。
        [SerializeField, Range(0f, 1f)] private float m_decayTime = 0.2f;
        // 維持区間の強度レベル（ADSR用）です。
        [SerializeField, Range(0f, 1f)] private float m_sustainLevel = 0.5f;
        // 消え際の減衰時間割合（ADSR用）です。
        [SerializeField, Range(0f, 1f)] private float m_releaseTime = 0.3f;
        // 各区間のスロープ曲率（ADSR用：負でイーズイン、正でイーズアウト）です。
        [SerializeField, Range(-1f, 1f)] private float m_curveTension = 0f;

        // スウェル開始時の強度レベル（Ramp用）です。
        [SerializeField, Range(0f, 1f)] private float m_rampStartLevel = 0f;
        // スウェル終了時の強度レベル（Ramp用）です。
        [SerializeField, Range(0f, 1f)] private float m_rampEndLevel = 1f;
        // スウェル変化の加速指数（Ramp用）です。
        [SerializeField, Range(MIN_EXPONENT, MAX_EXPONENT)] private float m_rampExponent = 2.0f;

        // 周期変調（振動・パルス）の波形種類です。
        [SerializeField] private ControllerRumbleWaveType m_waveType = ControllerRumbleWaveType.NONE;
        // 1周期あたりのパルス・波の反復回数です。
        [SerializeField, Range(MIN_CYCLE_COUNT, MAX_CYCLE_COUNT)] private float m_cycleCount = 4f;
        // 変調の深さ（1で完全断続、中間値でトレモロ効果）です。
        [SerializeField, Range(0f, 1f)] private float m_modulationDepth = 1f;
        // パルス幅（ON時間の割合）または三角波の頂点位置です。
        [SerializeField, Range(MIN_DUTY_CYCLE, MAX_DUTY_CYCLE)] private float m_dutyCycle = 0.5f;
        // 時間経過に伴う振動テンポの加減速（負で減速、正で加速）です。
        [SerializeField, Range(-MAX_FREQUENCY_SHIFT, MAX_FREQUENCY_SHIFT)] private float m_frequencyShift = 0f;
        // 波形の開始位相オフセット（左右でずらすと交互振動になります）です。
        [SerializeField, Range(0f, 1f)] private float m_phaseOffset = 0f;

        /// <summary>モーターの稼働開始位置（0～1）を取得します。</summary>
        public float StartTime => m_startTime;

        /// <summary>モーターの稼働終了位置（0～1）を取得します。</summary>
        public float EndTime => m_endTime;

        /// <summary>エンベロープの生成モードを取得します。</summary>
        public ControllerRumbleEnvelopeMode EnvelopeMode => m_envelopeMode;

        /// <summary>周期変調の波形種類を取得します。</summary>
        public ControllerRumbleWaveType WaveType => m_waveType;

        /// <summary>
        /// 正規化時刻からこのモーターの出力値を評価します。
        /// </summary>
        /// <param name="progress">全体周期の再生位置（0～1）。</param>
        /// <param name="baseStrength">モーターの基本強度（0～1）。</param>
        /// <param name="customCurve">カスタム時間変化カーブ。</param>
        /// <returns>評価済みのモーター出力（0～1）。</returns>
        public float EvaluateMotor(float progress, float baseStrength, AnimationCurve customCurve)
        {
            EnsureInitialized();
            baseStrength = Mathf.Clamp01(baseStrength);
            if (baseStrength <= 0f)
            {
                return 0f;
            }

            // 稼働時間ウィンドウの範囲外なら出力を0にします。
            float start = Mathf.Clamp01(m_startTime);
            float end = Mathf.Clamp(m_endTime, start, 1f);
            if (progress < start || progress > end || (end <= start && progress > start))
            {
                return 0f;
            }

            // モーター稼働ウィンドウ内のローカル進行度（0～1）へ変換します。
            float windowLength = Mathf.Max(MIN_TIME_SPAN, end - start);
            float localProgress = Mathf.Clamp01((progress - start) / windowLength);

            // エンベロープと周期パルス変調を掛け合わせて出力を算出します。
            float envelope = EvaluateEnvelope(localProgress, customCurve);
            float modulation = EvaluateWaveModulation(localProgress);
            return Mathf.Clamp01(baseStrength * envelope * modulation);
        }

        /// <summary>
        /// 別のモータープロファイルから設定値をすべてコピーします。
        /// </summary>
        /// <param name="source">コピー元のプロファイル。</param>
        public void CopyFrom(ControllerRumbleMotorProfile source)
        {
            if (source == null)
            {
                return;
            }
            source.EnsureInitialized();
            m_isInitialized = true;
            m_startTime = source.m_startTime;
            m_endTime = source.m_endTime;
            m_envelopeMode = source.m_envelopeMode;
            m_useCurveAsFilter = source.m_useCurveAsFilter;
            m_attackTime = source.m_attackTime;
            m_holdTime = source.m_holdTime;
            m_decaySteepness = source.m_decaySteepness;
            m_tailFloor = source.m_tailFloor;
            m_decayTime = source.m_decayTime;
            m_sustainLevel = source.m_sustainLevel;
            m_releaseTime = source.m_releaseTime;
            m_curveTension = source.m_curveTension;
            m_rampStartLevel = source.m_rampStartLevel;
            m_rampEndLevel = source.m_rampEndLevel;
            m_rampExponent = source.m_rampExponent;
            m_waveType = source.m_waveType;
            m_cycleCount = source.m_cycleCount;
            m_modulationDepth = source.m_modulationDepth;
            m_dutyCycle = source.m_dutyCycle;
            m_frequencyShift = source.m_frequencyShift;
            m_phaseOffset = source.m_phaseOffset;
        }

        /// <summary>
        /// モーターの稼働時間ウィンドウを設定します。
        /// </summary>
        /// <param name="startTime">開始位置（0～1）。</param>
        /// <param name="endTime">終了位置（0～1）。</param>
        public void SetTimeWindow(float startTime, float endTime)
        {
            EnsureInitialized();
            m_startTime = Mathf.Clamp01(startTime);
            m_endTime = Mathf.Clamp(endTime, m_startTime, 1f);
        }

        /// <summary>
        /// 衝撃・減衰（IMPACT）モードとしてパラメータを設定します。
        /// </summary>
        /// <param name="attackTime">立ち上がり時間割合。</param>
        /// <param name="holdTime">ピーク維持時間割合。</param>
        /// <param name="decaySteepness">減衰の鋭さ指数。</param>
        /// <param name="tailFloor">余韻の最低強度。</param>
        public void ConfigureImpact(float attackTime, float holdTime, float decaySteepness, float tailFloor = 0f)
        {
            EnsureInitialized();
            m_envelopeMode = ControllerRumbleEnvelopeMode.IMPACT;
            m_useCurveAsFilter = false;
            m_attackTime = Mathf.Clamp01(attackTime);
            m_holdTime = Mathf.Clamp01(holdTime);
            m_decaySteepness = Mathf.Clamp(decaySteepness, MIN_STEEPNESS, MAX_STEEPNESS);
            m_tailFloor = Mathf.Clamp01(tailFloor);
        }

        /// <summary>
        /// ADSRエンベロープモードとしてパラメータを設定します。
        /// </summary>
        /// <param name="attackTime">立ち上がり時間割合。</param>
        /// <param name="decayTime">減衰時間割合。</param>
        /// <param name="sustainLevel">維持強度レベル。</param>
        /// <param name="releaseTime">消え際時間割合。</param>
        /// <param name="curveTension">スロープ曲率。</param>
        public void ConfigureAdsr(float attackTime, float decayTime, float sustainLevel, float releaseTime, float curveTension = 0f)
        {
            EnsureInitialized();
            m_envelopeMode = ControllerRumbleEnvelopeMode.ADSR;
            m_useCurveAsFilter = false;
            m_attackTime = Mathf.Clamp01(attackTime);
            m_decayTime = Mathf.Clamp01(decayTime);
            m_sustainLevel = Mathf.Clamp01(sustainLevel);
            m_releaseTime = Mathf.Clamp01(releaseTime);
            m_curveTension = Mathf.Clamp(curveTension, -1f, 1f);
        }

        /// <summary>
        /// 上昇・下降スウェル（RAMP）モードとしてパラメータを設定します。
        /// </summary>
        /// <param name="startLevel">開始強度レベル。</param>
        /// <param name="endLevel">終了強度レベル。</param>
        /// <param name="exponent">加速カーブ指数。</param>
        public void ConfigureRamp(float startLevel, float endLevel, float exponent)
        {
            EnsureInitialized();
            m_envelopeMode = ControllerRumbleEnvelopeMode.RAMP;
            m_useCurveAsFilter = false;
            m_rampStartLevel = Mathf.Clamp01(startLevel);
            m_rampEndLevel = Mathf.Clamp01(endLevel);
            m_rampExponent = Mathf.Clamp(exponent, MIN_EXPONENT, MAX_EXPONENT);
        }

        /// <summary>
        /// 周期的な振動・パルス変調を設定します。
        /// </summary>
        /// <param name="waveType">変調波形の種類。</param>
        /// <param name="cycleCount">1周期内の反復回数。</param>
        /// <param name="modulationDepth">変調の深さ。</param>
        /// <param name="dutyCycle">パルス幅または形状比。</param>
        /// <param name="frequencyShift">テンポの加減速。</param>
        /// <param name="phaseOffset">位相オフセット。</param>
        public void ConfigureWave(ControllerRumbleWaveType waveType, float cycleCount = 4f, float modulationDepth = 1f,
            float dutyCycle = 0.5f, float frequencyShift = 0f, float phaseOffset = 0f)
        {
            EnsureInitialized();
            m_waveType = waveType;
            m_cycleCount = Mathf.Clamp(cycleCount, MIN_CYCLE_COUNT, MAX_CYCLE_COUNT);
            m_modulationDepth = Mathf.Clamp01(modulationDepth);
            m_dutyCycle = Mathf.Clamp(dutyCycle, MIN_DUTY_CYCLE, MAX_DUTY_CYCLE);
            m_frequencyShift = Mathf.Clamp(frequencyShift, -MAX_FREQUENCY_SHIFT, MAX_FREQUENCY_SHIFT);
            m_phaseOffset = Mathf.Clamp01(phaseOffset);
        }

        /// <summary>
        /// 既存アセットのデシリアライズ時に未初期化フィールドがゼロ埋めされるのを防ぎます。
        /// </summary>
        private void EnsureInitialized()
        {
            if (m_isInitialized && (m_endTime > 0f || m_startTime > 0f))
            {
                return;
            }
            m_isInitialized = true;
            m_startTime = 0f;
            m_endTime = 1f;
            if (m_decaySteepness <= 0f)
            {
                m_decaySteepness = 2.5f;
            }
            if (m_rampExponent <= 0f)
            {
                m_rampExponent = 2.0f;
            }
            if (m_cycleCount <= 0f)
            {
                m_cycleCount = 4f;
            }
            if (m_dutyCycle <= 0f)
            {
                m_dutyCycle = 0.5f;
            }
        }

        /// <summary>
        /// 選択されたエンベロープ方式に基づいてローカル進行度の強度倍率を評価します。
        /// </summary>
        private float EvaluateEnvelope(float localProgress, AnimationCurve customCurve)
        {
            float curveValue = Mathf.Clamp01(customCurve == null ? 1f : customCurve.Evaluate(localProgress));
            if (m_envelopeMode == ControllerRumbleEnvelopeMode.CUSTOM_CURVE)
            {
                return curveValue;
            }

            float envelope = 1f;
            switch (m_envelopeMode)
            {
                case ControllerRumbleEnvelopeMode.IMPACT:
                    envelope = EvaluateImpactEnvelope(localProgress);
                    break;
                case ControllerRumbleEnvelopeMode.ADSR:
                    envelope = EvaluateAdsrEnvelope(localProgress);
                    break;
                case ControllerRumbleEnvelopeMode.RAMP:
                    envelope = EvaluateRampEnvelope(localProgress);
                    break;
            }

            // フィルタオプションが有効な場合はカスタムカーブを乗算します。
            if (m_useCurveAsFilter)
            {
                envelope *= curveValue;
            }
            return Mathf.Clamp01(envelope);
        }

        /// <summary>
        /// 衝撃・減衰（IMPACT）エンベロープを評価します。
        /// </summary>
        private float EvaluateImpactEnvelope(float localProgress)
        {
            float attack = Mathf.Clamp01(m_attackTime);
            float hold = Mathf.Clamp(m_holdTime, 0f, 1f - attack);

            // 立ち上がり区間（素早いイーズアウトでピークへ到達します）。
            if (attack > MIN_TIME_SPAN && localProgress < attack)
            {
                float attackRatio = localProgress / attack;
                float inverse = 1f - attackRatio;
                return 1f - (inverse * inverse);
            }

            // ピーク維持区間。
            float decayStart = attack + hold;
            if (localProgress <= decayStart)
            {
                return 1f;
            }

            // 減衰区間（指数カーブで余韻フロア強度へ減衰します）。
            float decayDuration = Mathf.Max(MIN_TIME_SPAN, 1f - decayStart);
            float decayProgress = Mathf.Clamp01((localProgress - decayStart) / decayDuration);
            float steepness = Mathf.Clamp(m_decaySteepness, MIN_STEEPNESS, MAX_STEEPNESS);
            float decayFactor = Mathf.Pow(1f - decayProgress, steepness);
            return Mathf.Lerp(Mathf.Clamp01(m_tailFloor), 1f, decayFactor);
        }

        /// <summary>
        /// Attack / Decay / Sustain / Release（ADSR）エンベロープを評価します。
        /// </summary>
        private float EvaluateAdsrEnvelope(float localProgress)
        {
            float attack = Mathf.Max(0f, m_attackTime);
            float decay = Mathf.Max(0f, m_decayTime);
            float release = Mathf.Max(0f, m_releaseTime);

            // 合計が1を超える場合は比率を保ったまま正規化します。
            float totalAdr = attack + decay + release;
            float scale = totalAdr > 1f ? (1f / totalAdr) : 1f;
            attack *= scale;
            decay *= scale;
            release *= scale;
            float sustainDuration = Mathf.Max(0f, 1f - (attack + decay + release));
            float sustain = Mathf.Clamp01(m_sustainLevel);
            float tensionExponent = Mathf.Pow(TENSION_BASE, -Mathf.Clamp(m_curveTension, -1f, 1f));

            // Attack区間（0から1へ上昇）。
            if (attack > MIN_TIME_SPAN && localProgress < attack)
            {
                float ratio = Mathf.Pow(Mathf.Clamp01(localProgress / attack), tensionExponent);
                return ratio;
            }

            // Decay区間（1からSustainレベルへ減衰）。
            float decayEnd = attack + decay;
            if (decay > MIN_TIME_SPAN && localProgress < decayEnd)
            {
                float ratio = Mathf.Pow(Mathf.Clamp01((localProgress - attack) / decay), tensionExponent);
                return Mathf.Lerp(1f, sustain, ratio);
            }

            // Sustain区間（一定レベルを維持）。
            float sustainEnd = decayEnd + sustainDuration;
            if (localProgress <= sustainEnd || release <= MIN_TIME_SPAN)
            {
                return sustain;
            }

            // Release区間（Sustainレベルから0へ減衰）。
            float releaseRatio = Mathf.Pow(Mathf.Clamp01((localProgress - sustainEnd) / release), tensionExponent);
            return Mathf.Lerp(sustain, 0f, releaseRatio);
        }

        /// <summary>
        /// 上昇・下降スウェル（RAMP）エンベロープを評価します。
        /// </summary>
        private float EvaluateRampEnvelope(float localProgress)
        {
            float exponent = Mathf.Clamp(m_rampExponent, MIN_EXPONENT, MAX_EXPONENT);
            float curvedProgress = Mathf.Pow(Mathf.Clamp01(localProgress), exponent);
            return Mathf.Lerp(Mathf.Clamp01(m_rampStartLevel), Mathf.Clamp01(m_rampEndLevel), curvedProgress);
        }

        /// <summary>
        /// 周期的な振動・パルス変調の倍率（0～1）を評価します。
        /// </summary>
        private float EvaluateWaveModulation(float localProgress)
        {
            if (m_waveType == ControllerRumbleWaveType.NONE || m_modulationDepth <= 0f)
            {
                return 1f;
            }

            // 周波数シフトを適用して時間軸の進行密度を伸縮させます。
            float shift = Mathf.Clamp(m_frequencyShift, -MAX_FREQUENCY_SHIFT, MAX_FREQUENCY_SHIFT);
            float timeExponent = shift >= 0f
                ? 1f / (1f - (FREQUENCY_SHIFT_FACTOR * shift))
                : 1f + (FREQUENCY_SHIFT_FACTOR * (-shift));
            float warpedProgress = Mathf.Pow(Mathf.Clamp01(localProgress), timeExponent);

            // 現在のサイクル内位相（0～1）を算出します。
            float cycles = Mathf.Clamp(m_cycleCount, MIN_CYCLE_COUNT, MAX_CYCLE_COUNT);
            float phase = Mathf.Repeat((warpedProgress * cycles) + m_phaseOffset, 1f);
            float duty = Mathf.Clamp(m_dutyCycle, MIN_DUTY_CYCLE, MAX_DUTY_CYCLE);

            float waveValue = 1f;
            switch (m_waveType)
            {
                case ControllerRumbleWaveType.PULSE:
                    waveValue = phase < duty ? 1f : 0f;
                    break;
                case ControllerRumbleWaveType.SINE:
                    // 開始直後から振動が立ち上がるようコサイン波で1→0→1の周期を作ります。
                    waveValue = 0.5f + (0.5f * Mathf.Cos(phase * Mathf.PI * 2f));
                    break;
                case ControllerRumbleWaveType.TRIANGLE:
                    // デューティ比を頂点位置として非対称ノコギリ波～三角波を作ります。
                    waveValue = phase < duty
                        ? (phase / duty)
                        : ((1f - phase) / Mathf.Max(MIN_TIME_SPAN, 1f - duty));
                    break;
                case ControllerRumbleWaveType.HEARTBEAT:
                    waveValue = EvaluateHeartbeatWave(phase, duty);
                    break;
            }

            return Mathf.Lerp(1f, Mathf.Clamp01(waveValue), Mathf.Clamp01(m_modulationDepth));
        }

        /// <summary>
        /// 1周期内に「ド・クン」の二段拍動を持つ鼓動波形を評価します。
        /// </summary>
        private static float EvaluateHeartbeatWave(float phase, float dutyCycle)
        {
            // デューティ比に応じて拍動区間の広がりを調整します。
            float scale = Mathf.Lerp(0.6f, 1.4f, dutyCycle);
            float scaledPhase = phase / scale;
            if (scaledPhase <= HEARTBEAT_FIRST_END)
            {
                float firstRatio = scaledPhase / HEARTBEAT_FIRST_END;
                return Mathf.Sin(firstRatio * Mathf.PI) * HEARTBEAT_FIRST_PEAK;
            }
            if (scaledPhase >= HEARTBEAT_SECOND_START && scaledPhase <= HEARTBEAT_SECOND_END)
            {
                float secondRatio = (scaledPhase - HEARTBEAT_SECOND_START) / (HEARTBEAT_SECOND_END - HEARTBEAT_SECOND_START);
                return Mathf.Sin(secondRatio * Mathf.PI);
            }
            return 0f;
        }
    }
}
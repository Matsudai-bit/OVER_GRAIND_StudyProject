using UnityEngine;
using System;

/// <summary>
/// Vゲージの現在値、ブーストへの引き継ぎ量と消費中の残量を保持します。
/// UIやStateを参照せず、更新タイミングは呼び出し元が決定します。
/// </summary>
[DisallowMultipleComponent]
public class VGaugePlaceModel : MonoBehaviour
{
    [SerializeField, Min(1)]
    private int m_maxGauge = 100;

    [SerializeField, Min(0)]
    private int m_currentGauge;

    [SerializeField, Tooltip("ブーストランクが変わった時だけConsoleへ記録します。")]
    private bool m_logBoostRankChanges = true;

    public event Action<float> OnGaugeRateChanged;
    public event Action<PlayerBoostRank> OnBoostRankChanged;
    public event Action OnRankGaugeRatesChanged;

    private PlayerBoostChargingParameterAsset m_boostRankParameters;
    private bool m_isCharging;
    private float m_chargingRate;
    private PlayerBoostRank m_currentBoostRank;
    private readonly float[] m_rankGaugeRates = new float[3];

    /// <summary>指定ランクの独立したゲージ充填率を取得します。</summary>
    /// <param name="rank">ランク1から3。</param>
    /// <returns>0から1までの充填率。</returns>
    public float GetRankGaugeRate(PlayerBoostRank rank)
    {
        int index = (int)rank - 1;
        return index >= 0 && index < m_rankGaugeRates.Length ? m_rankGaugeRates[index] : 0.0f;
    }

    /// <summary>チャージ中の3本のゲージを合計した割合です。</summary>
    public float ChargingRate => m_chargingRate;

    /// <summary>現在のブーストランクです。チャージ中は蓄積量、解放後は残量で更新します。</summary>
    public PlayerBoostRank CurrentBoostRank => m_currentBoostRank;

    /// <summary>ランク別ゲージの設定アセットです。</summary>
    public PlayerBoostChargingParameterAsset BoostRankParameters => m_boostRankParameters;

    /// <summary>ランク設定を渡します。</summary>
    public void ConfigureBoostRanks(PlayerBoostChargingParameterAsset parameters)
    {
        m_boostRankParameters = parameters;
        UpdateRankGaugeRates(m_suspendedBoostGaugeRate);
        UpdateBoostRank();
    }

    /// <summary>チャージ中の蓄積量をランク判定へ渡します。</summary>
    public void SetChargingRate(float rate)
    {
        m_isCharging = true;
        m_chargingRate = Mathf.Clamp01(rate);
        UpdateRankGaugeRates(m_chargingRate);
        UpdateBoostRank();
    }

    /// <summary>ランク1から順に各ゲージへチャージ量を蓄積します。</summary>
    /// <param name="amount">追加するチャージ量。</param>
    public void AddChargingAmount(float amount)
    {
        if (!m_isCharging || m_boostRankParameters == null) return;
        float remaining = Mathf.Max(0.0f, amount);
        bool changed = false;
        for (int index = 0; index < m_rankGaugeRates.Length && remaining > 0.0f; index++)
        {
            float required = m_boostRankParameters.GetRequiredCharge((PlayerBoostRank)(index + 1));
            float added = Mathf.Min(remaining, (1.0f - m_rankGaugeRates[index]) * required);
            if (added <= 0.0f) continue;
            m_rankGaugeRates[index] = Mathf.Clamp01(m_rankGaugeRates[index] + added / required);
            remaining -= added;
            changed = true;
        }
        if (!changed) return;
        m_chargingRate = GetTotalRankGaugeRate();
        OnRankGaugeRatesChanged?.Invoke();
        UpdateBoostRank();
    }

    /// <summary>各ゲージの蓄積量から合計割合を計算します。</summary>
    private float GetTotalRankGaugeRate()
    {
        if (m_boostRankParameters == null) return 0.0f;
        float amount = 0.0f;
        for (int index = 0; index < m_rankGaugeRates.Length; index++)
            amount += m_rankGaugeRates[index] *
                m_boostRankParameters.GetRequiredCharge((PlayerBoostRank)(index + 1));
        return Mathf.Clamp01(amount / m_boostRankParameters.TotalRequiredCharge);
    }

    /// <summary>チャージを終え、以後はブースト残量からランクを計算します。</summary>
    public void EndCharging()
    {
        m_isCharging = false;
        UpdateRankGaugeRates(m_suspendedBoostGaugeRate);
        UpdateBoostRank();
    }

    /// <summary>合計チャージ割合を3本のゲージへ順番に配分します。</summary>
    private void UpdateRankGaugeRates(float totalRate)
    {
        if (m_boostRankParameters == null) return;
        float remainingAmount = Mathf.Clamp01(totalRate) * m_boostRankParameters.TotalRequiredCharge;
        bool changed = false;
        for (int index = 0; index < m_rankGaugeRates.Length; index++)
        {
            float required = m_boostRankParameters.GetRequiredCharge((PlayerBoostRank)(index + 1));
            float gaugeRate = Mathf.Clamp01(remainingAmount / required);
            remainingAmount = Mathf.Max(0.0f, remainingAmount - required);
            if (Mathf.Approximately(m_rankGaugeRates[index], gaugeRate)) continue;
            m_rankGaugeRates[index] = gaugeRate;
            changed = true;
        }
        if (changed) OnRankGaugeRatesChanged?.Invoke();
    }

    /// <summary>有効な割合からランクを更新し、変更時だけ通知します。</summary>
    private void UpdateBoostRank()
    {
        float rate = m_isCharging ? m_chargingRate : m_suspendedBoostGaugeRate;
        PlayerBoostRank rank = m_boostRankParameters != null
            ? m_boostRankParameters.GetBoostRank(rate) : PlayerBoostRank.NONE;
        if (rank == m_currentBoostRank) return;
        PlayerBoostRank previousRank = m_currentBoostRank;
        m_currentBoostRank = rank;
        if (m_logBoostRankChanges)
        {
            Debug.Log(
                $"[BoostRank] {(int)previousRank} → {(int)rank} " +
                $"({(m_isCharging ? "チャージ中" : "解放後の残量")}, 合計={rate:P2}, " +
                $"L1={m_rankGaugeRates[0]:P1}, L2={m_rankGaugeRates[1]:P1}, L3={m_rankGaugeRates[2]:P1})",
                this);
        }
        OnBoostRankChanged?.Invoke(rank);
    }

    // 引き継ぎ量・残量は丸めず保持し、従来のブースト持続時間を維持します。
    private float m_carriedBoostGaugeRate;
    private float m_suspendedBoostGaugeRate;
    private float m_boostGaugeDepletionRatePerSecond;

    /// <summary>現在のチャージ量を取得・設定します。</summary>
    public int Gauge
    {
        get => m_currentGauge;
        set
        {
            int clampedValue = Mathf.Clamp(value, 0, MaxGauge);
            // 値が実際に変化した時のみ通知を飛ばす
            if (m_currentGauge != clampedValue)
            {
                m_currentGauge = clampedValue;
                OnGaugeRateChanged?.Invoke(GaugeRate);
            }
        }
    }

    /// <summary>ゲージの最大値を取得・設定します。</summary>
    public int MaxGauge
    {
        get => Mathf.Max(1, m_maxGauge);
        set
        {
            m_maxGauge = Mathf.Max(1, value);
            Gauge = m_currentGauge;
        }
    }

    /// <summary>現在のチャージ割合を取得・設定します。表示用の整数単位に丸めます。</summary>
    public float GaugeRate
    {
        get => Gauge / (float)MaxGauge;
        set => Gauge = Mathf.RoundToInt(Mathf.Clamp01(value) * MaxGauge);
    }

    /// <summary>チャージ終了時にブーストへ渡す割合を取得・設定します。</summary>
    public float CarriedBoostGaugeRate
    {
        get => m_carriedBoostGaugeRate;
        set => m_carriedBoostGaugeRate = Mathf.Clamp01(value);
    }

    /// <summary>ブースト中・中断中の残量を取得・設定します。</summary>
    public float SuspendedBoostGaugeRate
    {
        get => m_suspendedBoostGaugeRate;
        set
        {
            m_suspendedBoostGaugeRate = Mathf.Clamp01(value);
            if (!m_isCharging)
            {
                UpdateRankGaugeRates(m_suspendedBoostGaugeRate);
                UpdateBoostRank();
            }
        }
    }

    /// <summary>ゲージの最大値を設定します。</summary>
    /// <param name="maxGauge">最大値。1未満は1として扱います。</param>
    public void SetMaxGauge(int maxGauge) => MaxGauge = maxGauge;

    /// <summary>現在のチャージ量を取得します。</summary>
    /// <returns>0から最大値までのチャージ量。</returns>
    public int GetGauge() => Gauge;

    /// <summary>現在のチャージ量を設定します。</summary>
    /// <param name="value">設定するチャージ量。</param>
    public void SetGauge(int value) => Gauge = value;

    /// <summary>現在のチャージ割合を設定します。</summary>
    /// <param name="rate">0から1までの割合。範囲外は制限します。</param>
    public void SetGaugeRate(float rate) => GaugeRate = rate;

    /// <summary>現在のチャージ割合を取得します。</summary>
    /// <returns>0から1までのチャージ割合。</returns>
    public float GetGaugeRate() => GaugeRate;

    /// <summary>チャージ量を増減します。</summary>
    /// <param name="amount">増減量。</param>
    public void AddGauge(int amount) => Gauge += amount;

    /// <summary>ブースト中に1秒当たり消費する割合を設定します。</summary>
    /// <param name="ratePerSecond">1秒当たりの消費割合。</param>
    public void SetBoostGaugeDepletionRate(float ratePerSecond)
    {
        m_boostGaugeDepletionRatePerSecond = Mathf.Max(0.0f, ratePerSecond);
    }

    /// <summary>ブースト残量を消費し、現在のゲージ値へ反映します。</summary>
    /// <param name="deltaTime">消費を進める秒数。</param>
    public void ConsumeBoostGauge(float deltaTime)
    {
        if (m_boostRankParameters == null) return;
        float remaining = m_boostGaugeDepletionRatePerSecond *
            m_boostRankParameters.TotalRequiredCharge * Mathf.Max(0.0f, deltaTime);
        bool changed = false;
        for (int index = m_rankGaugeRates.Length - 1; index >= 0 && remaining > 0.0f; index--)
        {
            float required = m_boostRankParameters.GetRequiredCharge((PlayerBoostRank)(index + 1));
            float consumed = Mathf.Min(remaining, m_rankGaugeRates[index] * required);
            if (consumed <= 0.0f) continue;
            m_rankGaugeRates[index] = Mathf.Clamp01(m_rankGaugeRates[index] - consumed / required);
            remaining -= consumed;
            changed = true;
        }
        if (changed) OnRankGaugeRatesChanged?.Invoke();
        m_suspendedBoostGaugeRate = GetTotalRankGaugeRate();
        UpdateBoostRank();
        GaugeRate = SuspendedBoostGaugeRate;
    }

    /// <summary>ゲージの実行時データを初期化します。最大値の設定は維持します。</summary>
    public void ResetGauge()
    {
        m_isCharging = false;
        m_chargingRate = 0.0f;
        Gauge = 0;
        CarriedBoostGaugeRate = 0.0f;
        SuspendedBoostGaugeRate = 0.0f;
        m_boostGaugeDepletionRatePerSecond = 0.0f;
    }

    /// <summary>Inspectorから入力された値を有効範囲へ制限します。</summary>
    private void OnValidate()
    {
        MaxGauge = m_maxGauge;
    }
}

namespace ControllerRumbleSystem
{
    /// <summary>
    /// モーター出力の時間変化（エンベロープ）を作成する方式です。
    /// </summary>
    public enum ControllerRumbleEnvelopeMode
    {
        /// <summary>AnimationCurveで自由に波形を定義します。</summary>
        CUSTOM_CURVE,
        /// <summary>立ち上がりと減衰の鋭さを指定して打撃や爆発の衝撃を作ります。</summary>
        IMPACT,
        /// <summary>Attack / Decay / Sustain / Releaseの4区間で直感的に制御します。</summary>
        ADSR,
        /// <summary>開始強度から終了強度へ滑らかに上昇・下降させます。</summary>
        RAMP
    }
}
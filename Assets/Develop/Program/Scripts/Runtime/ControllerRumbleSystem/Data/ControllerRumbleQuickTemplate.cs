namespace ControllerRumbleSystem
{
    /// <summary>
    /// 直感的に振動のベースを作成するためのクイックテンプレート種別です。
    /// </summary>
    public enum ControllerRumbleQuickTemplate
    {
        /// <summary>重く芯のある単発衝撃（強攻撃・着地・衝突）。</summary>
        HEAVY_IMPACT,
        /// <summary>鋭くキレのある短時間ヒット（斬撃・小ダメージ・UI決定）。</summary>
        SHARP_HIT,
        /// <summary>強烈な初撃と長い余韻・破片パルス（爆発・崩壊）。</summary>
        EXPLOSION,
        /// <summary>一定間隔で刻む連続パルス（連射・多段ヒット）。</summary>
        RAPID_PULSE,
        /// <summary>うねりを伴う持続振動（咆哮・地震・重機）。</summary>
        CONTINUOUS_TREMOR,
        /// <summary>徐々に強度と振動テンポが上がる溜め演出（チャージ・予兆）。</summary>
        CHARGE_UP,
        /// <summary>二段拍動を繰り返す鼓動演出（心音・ピンチ状態）。</summary>
        HEARTBEAT
    }
}
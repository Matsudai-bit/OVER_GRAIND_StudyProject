namespace ControllerRumbleSystem
{
    /// <summary>
    /// エンベロープに掛け合わせる周期的な振動・パルス変調の種類です。
    /// </summary>
    public enum ControllerRumbleWaveType
    {
        /// <summary>周期変調を行わず、エンベロープのまま滑らかに出力します。</summary>
        NONE,
        /// <summary>ON/OFFを繰り返す矩形パルス（連打・マシンガン・電撃）です。</summary>
        PULSE,
        /// <summary>滑らかに強弱を繰り返すサイン波（揺れ・地響き・エンジン）です。</summary>
        SINE,
        /// <summary>直線的に昇降する三角波・ノコギリ波（エッジのある反復振動）です。</summary>
        TRIANGLE,
        /// <summary>1周期に大小2回の拍動を発生させる鼓動波形（心音・緊迫演出）です。</summary>
        HEARTBEAT
    }
}
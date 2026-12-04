namespace ControllerRumbleSystem
{
    /// <summary>同時再生中の振動から最終出力を決定する方式です。</summary>
    public enum ControllerRumbleBlendMode
    {
        PRIORITY,   // 最高優先度。同順位はモーターごとの最大値。
        STRONGEST,  // 左右合計が最大。同値はモーターごとの最大値。
        MAXIMUM,    // 全振動からモーターごとの最大値。
        ADDITIVE    // 全振動を加算して0～1に制限。
    }
}

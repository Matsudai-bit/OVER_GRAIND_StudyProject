namespace ControllerRumbleSystem
{
    /// <summary>
    /// Timeline上のクリップ長に対する振動波形の再生時間モードです。
    /// </summary>
    public enum ControllerRumbleClipTimeMode
    {
        /// <summary>Timelineのクリップ全体の長さを1周期として波形を伸縮します。</summary>
        STRETCH_TO_CLIP,
        /// <summary>設定した基準周期ごとにクリップの終わりまでループ反復します。</summary>
        REPEAT_BY_DURATION,
        /// <summary>設定した基準周期で1回だけ再生し、残りのクリップ区間は無振動にします。</summary>
        CLAMP_BY_DURATION
    }
}
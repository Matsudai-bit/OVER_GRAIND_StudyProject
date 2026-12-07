namespace ControllerRumbleSystem
{
    /// <summary>個別に再生した振動を操作するハンドルです。</summary>
    public sealed class ControllerRumbleHandle
    {
        private readonly ControllerRumbleInstance m_instance;
        internal ControllerRumbleHandle(ControllerRumbleInstance instance) => m_instance = instance;

        /// <summary>振動の再生状態を取得します。競合で出力されない状態も含みます。</summary>
        public bool IsPlaying => m_instance.IsPlaying;

        /// <summary>この振動だけを停止します。</summary>
        public void Stop() => m_instance.Stop();

        /// <summary>この振動の強度倍率を変更します。</summary>
        /// <param name="strength">強度倍率（0～1）。</param>
        public void SetStrengthMultiplier(float strength)
        {
            if (IsPlaying) m_instance.SetStrengthMultiplier(strength);
        }
    }
}

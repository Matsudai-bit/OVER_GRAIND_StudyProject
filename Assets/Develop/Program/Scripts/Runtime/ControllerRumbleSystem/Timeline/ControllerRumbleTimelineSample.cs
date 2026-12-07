using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>Timelineが当フレームに評価した振動です。</summary>
    public readonly struct ControllerRumbleTimelineSample
    {
        /// <summary>低周波・高周波の評価済み出力。</summary>
        public Vector2 Motors { get; }
        /// <summary>振動の優先度。</summary>
        public int Priority { get; }
        internal int Frame { get; }

        internal ControllerRumbleTimelineSample(Vector2 motors, int priority, int frame)
        {
            Motors = motors;
            Priority = priority;
            Frame = frame;
        }
    }
}

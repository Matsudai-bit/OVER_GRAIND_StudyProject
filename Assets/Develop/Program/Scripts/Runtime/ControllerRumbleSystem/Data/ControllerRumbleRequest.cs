using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>1回の振動再生に必要な情報です。</summary>
    public readonly struct ControllerRumbleRequest
    {
        /// <summary>再生するプリセット。</summary>
        public ControllerRumblePreset Preset { get; }
        /// <summary>発生位置の扱い。</summary>
        public ControllerRumbleSpace Space { get; }
        /// <summary>固定発生座標。</summary>
        public Vector3 Position { get; }
        /// <summary>追従先。</summary>
        public Transform Target { get; }
        /// <summary>今回だけのループ指定。nullはプリセット準拠。</summary>
        public bool? LoopOverride { get; }
        /// <summary>今回だけの強度倍率。</summary>
        public float StrengthMultiplier { get; }

        private ControllerRumbleRequest(ControllerRumblePreset preset, ControllerRumbleSpace space,
            Vector3 position, Transform target, bool? loopOverride, float strengthMultiplier)
        {
            Preset = preset;
            Space = space;
            Position = position;
            Target = target;
            LoopOverride = loopOverride;
            StrengthMultiplier = Mathf.Clamp01(strengthMultiplier);
        }

        /// <summary>距離減衰なしの再生要求を生成します。</summary>
        public static ControllerRumbleRequest Create2D(ControllerRumblePreset preset,
            bool? loopOverride = null, float strengthMultiplier = 1f)
            => new ControllerRumbleRequest(preset, ControllerRumbleSpace.TWO_DIMENSIONAL,
                Vector3.zero, null, loopOverride, strengthMultiplier);

        /// <summary>固定座標での再生要求を生成します。</summary>
        public static ControllerRumbleRequest Create3DAtPosition(ControllerRumblePreset preset,
            Vector3 position, bool? loopOverride = null, float strengthMultiplier = 1f)
            => new ControllerRumbleRequest(preset, ControllerRumbleSpace.WORLD_POSITION,
                position, null, loopOverride, strengthMultiplier);

        /// <summary>追従型の再生要求を生成します。</summary>
        public static ControllerRumbleRequest Create3DFollowing(ControllerRumblePreset preset,
            Transform target, bool? loopOverride = null, float strengthMultiplier = 1f)
            => new ControllerRumbleRequest(preset, ControllerRumbleSpace.FOLLOW_TARGET,
                Vector3.zero, target, loopOverride, strengthMultiplier);
    }
}

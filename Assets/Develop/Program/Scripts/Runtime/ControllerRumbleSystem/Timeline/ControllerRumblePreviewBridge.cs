#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace ControllerRumbleSystem
{
    /// <summary>RuntimeのTimeline評価とEditorの出力処理を仲介します。</summary>
    public static class ControllerRumblePreviewBridge
    {
        /// <summary>指定グラフがEditorで再生されているか確認します。</summary>
        public static Func<PlayableGraph, bool> CanPreview { get; set; }

        /// <summary>Preview用の距離減衰基準を取得します。</summary>
        public static Func<Transform> GetListener { get; set; }

        /// <summary>評価済みの振動をEditorへ通知します。</summary>
        public static Action<object, PlayableGraph, IReadOnlyList<ControllerRumbleTimelineSample>> Submit { get; set; }

        /// <summary>指定トラックの振動入力を取り下げます。</summary>
        public static Action<object> Remove { get; set; }
    }
}
#endif

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// カスタムカーブの編集状態、キーのコピペ、4点階段パルス波スタンプ生成、相対強度調整のロジックを管理します。
    /// </summary>
    internal static class ControllerRumbleCurveOperations
    {
        // 水平ズーム時の最小表示割合（0.02 = 最大50倍ズーム）です。
        internal const float MIN_VIEW_SPAN = 0.02f;

        /// <summary>マウスドラッグの操作対象を表す列挙型です。</summary>
        internal enum DragMode
        {
            DRAG_NONE,
            DRAG_KEY_MOVE,
            DRAG_BOX_SELECT,
            DRAG_LEFT_TANGENT,
            DRAG_RIGHT_TANGENT,
            DRAG_PLAYHEAD_SCRUB,
            DRAG_VIEW_PAN
        }

        /// <summary>波形スタンプの種別を表す列挙型です。</summary>
        internal enum WaveStampType
        {
            STAMP_IMPACT,
            STAMP_PULSE,
            STAMP_SWELL
        }

        /// <summary>スタンプ生成用のキー予約データを保持する構造体です。</summary>
        private readonly struct PendingStampKey
        {
            // キーの正規化時刻（0～1）です。
            internal readonly float m_time;
            // キーの強度値（0～1）です。
            internal readonly float m_value;
            // 適用する接線補間モードです。
            internal readonly AnimationUtility.TangentMode m_tangentMode;

            internal PendingStampKey(float time, float value, AnimationUtility.TangentMode tangentMode)
            {
                m_time = time;
                m_value = value;
                m_tangentMode = tangentMode;
            }
        }

        /// <summary>コピーされた単一キーの相対時間・強度・接線情報を保持する構造体です。</summary>
        private readonly struct CopiedKeyData
        {
            // 先頭キーからの正規化相対時間です。
            internal readonly float m_relativeTime;
            // キーの強度（0～1）です。
            internal readonly float m_value;
            // 入りの接線傾きです。
            internal readonly float m_inTangent;
            // 出の接線傾きです。
            internal readonly float m_outTangent;
            // 左側の接線モードです。
            internal readonly AnimationUtility.TangentMode m_leftMode;
            // 右側の接線モードです。
            internal readonly AnimationUtility.TangentMode m_rightMode;
            // 左右の接線が独立（Broken）しているかどうかです。
            internal readonly bool m_isBroken;

            internal CopiedKeyData(
                float relativeTime,
                float value,
                float inTangent,
                float outTangent,
                AnimationUtility.TangentMode leftMode,
                AnimationUtility.TangentMode rightMode,
                bool isBroken)
            {
                m_relativeTime = relativeTime;
                m_value = value;
                m_inTangent = inTangent;
                m_outTangent = outTangent;
                m_leftMode = leftMode;
                m_rightMode = rightMode;
                m_isBroken = isBroken;
            }
        }

        /// <summary>各カーブプロパティごとの選択状態・ズーム範囲・スタンプ設定を保持するクラスです。</summary>
        internal sealed class CurveEditState
        {
            // 複数選択されているキーのインデックスリストです。
            internal readonly List<int> m_selectedIndices = new List<int>();
            // 操作の基準となる代表選択キーのインデックス（未選択時は-1）です。
            internal int m_primaryKeyIndex = -1;
            // 現在のドラッグ操作モードです。
            internal DragMode m_dragMode = DragMode.DRAG_NONE;
            // 矩形まとめ選択の開始スクリーン座標です。
            internal Vector2 m_boxStartPos;
            // 矩形まとめ選択の現在スクリーン座標です。
            internal Vector2 m_boxCurrentPos;
            // 複数キードラッグ開始時点のマウス正規化座標です。
            internal Vector2 m_dragStartNorm;
            // 複数キードラッグ開始時点の全キー配列スナップショットです。
            internal Keyframe[] m_dragStartKeys;
            // 水平ズームの表示開始位置（0～1）です。
            internal float m_viewStart = 0f;
            // 水平ズームの表示終了位置（0～1）です。
            internal float m_viewEnd = 1f;
            // パン操作開始時のマウスX座標です。
            internal float m_panStartMouseX;
            // パン操作開始時の表示開始位置と終了位置です。
            internal float m_panStartViewMin;
            internal float m_panStartViewMax;
            // キー移動時に整数フレームへスナップするかどうかです。
            internal bool m_snapToFrame = true;
            // キー移動時に強度（縦軸）を5%刻みでスナップするかどうかです。
            internal bool m_snapValue = false;
            // 波形スタンプ挿入時の長さ（フレーム数）です。
            internal float m_stampLengthFrames = 12f;
            // 波形スタンプ挿入時の最大強度（0～1）です。
            internal float m_stampStrength = 1.0f;
            // パルス波スタンプ挿入時のパルス回数です。
            internal int m_stampPulseCount = 3;
            // カーブ形状プリセットバーを展開表示するかどうかです。
            internal bool m_showShapePresets = false;
        }

        // キーのコピー＆ペースト用共有クリップボードです。
        private static readonly List<CopiedKeyData> m_keyClipboard = new List<CopiedKeyData>();

        /// <summary>クリップボードにコピー済みのキー数を取得します。</summary>
        internal static int ClipboardCount => m_keyClipboard.Count;

        /// <summary>
        /// 指定した正規化開始時刻から設定フレーム長・強度の波形スタンプを配列再構築方式で確実に挿入します。
        /// </summary>
        /// <param name="curve">対象のAnimationCurve。</param>
        /// <param name="state">現在のカーブ編集状態。</param>
        /// <param name="startTimeNorm">挿入起点の正規化時刻（0～1）。</param>
        /// <param name="totalWindowFrames">対象区間の総フレーム数。</param>
        /// <param name="stampType">挿入する波形スタンプの種類。</param>
        internal static void InsertWaveformStampAtTime(
            AnimationCurve curve,
            CurveEditState state,
            float startTimeNorm,
            float totalWindowFrames,
            WaveStampType stampType)
        {
            startTimeNorm = Mathf.Clamp(startTimeNorm, 0f, 0.98f);
            float durationNorm = Mathf.Clamp(state.m_stampLengthFrames / Mathf.Max(1f, totalWindowFrames), 0.01f, 1f - startTimeNorm);
            float endTimeNorm = Mathf.Clamp01(startTimeNorm + durationNorm);

            if (state.m_snapToFrame && totalWindowFrames > 1f)
            {
                float snappedEnd = ControllerRumbleTimelineSync.SnapNormalizedToFrame(endTimeNorm, totalWindowFrames);
                if (snappedEnd > startTimeNorm + 0.001f)
                {
                    endTimeNorm = Mathf.Clamp01(snappedEnd);
                    durationNorm = endTimeNorm - startTimeNorm;
                }
            }

            float peakStrength = Mathf.Clamp01(state.m_stampStrength);
            List<PendingStampKey> stampKeys = new List<PendingStampKey>();

            switch (stampType)
            {
                case WaveStampType.STAMP_IMPACT:
                    // 0から即座にピークへ立ち上がり、急減衰して0へ収束する4点キーを予約します。
                    float attackT = startTimeNorm + (durationNorm * 0.10f);
                    float kneeT = startTimeNorm + (durationNorm * 0.38f);
                    stampKeys.Add(new PendingStampKey(startTimeNorm, 0f, AnimationUtility.TangentMode.ClampedAuto));
                    stampKeys.Add(new PendingStampKey(attackT, peakStrength, AnimationUtility.TangentMode.ClampedAuto));
                    stampKeys.Add(new PendingStampKey(kneeT, peakStrength * 0.32f, AnimationUtility.TangentMode.ClampedAuto));
                    stampKeys.Add(new PendingStampKey(endTimeNorm, 0f, AnimationUtility.TangentMode.ClampedAuto));
                    break;

                case WaveStampType.STAMP_PULSE:
                    // 1パルスあたり4つの点 (0, 強度, 強度, 0) を階段補間（Constant）で配置し、四角の波形を作ります。
                    int pulseCount = Mathf.Clamp(state.m_stampPulseCount, 1, 20);
                    float cycleSpan = durationNorm / pulseCount;

                    for (int i = 0; i < pulseCount; ++i)
                    {
                        float cycleStart = startTimeNorm + (i * cycleSpan);
                        float t1 = cycleStart;
                        float t2 = cycleStart + (cycleSpan * 0.15f);
                        float t3 = cycleStart + (cycleSpan * 0.65f);
                        float t4 = (i == pulseCount - 1)
                            ? endTimeNorm
                            : (cycleStart + (cycleSpan * 0.88f));

                        stampKeys.Add(new PendingStampKey(t1, 0f, AnimationUtility.TangentMode.Constant));
                        stampKeys.Add(new PendingStampKey(t2, peakStrength, AnimationUtility.TangentMode.Constant));
                        stampKeys.Add(new PendingStampKey(t3, peakStrength, AnimationUtility.TangentMode.Constant));
                        stampKeys.Add(new PendingStampKey(t4, 0f, AnimationUtility.TangentMode.Constant));
                    }
                    break;

                case WaveStampType.STAMP_SWELL:
                    // 中央でピークを迎える滑らかな山型3点キーを予約します。
                    float midT = startTimeNorm + (durationNorm * 0.5f);
                    stampKeys.Add(new PendingStampKey(startTimeNorm, 0f, AnimationUtility.TangentMode.ClampedAuto));
                    stampKeys.Add(new PendingStampKey(midT, peakStrength, AnimationUtility.TangentMode.ClampedAuto));
                    stampKeys.Add(new PendingStampKey(endTimeNorm, 0f, AnimationUtility.TangentMode.ClampedAuto));
                    break;
            }

            ApplyPendingStampKeysToCurve(curve, state, stampKeys, startTimeNorm, endTimeNorm);
        }

        /// <summary>
        /// 既存の区間外キーを保持したまま、予約されたスタンプキー群を時刻衝突なしに一括適用し補間モードを設定します。
        /// </summary>
        private static void ApplyPendingStampKeysToCurve(
            AnimationCurve curve,
            CurveEditState state,
            List<PendingStampKey> stampKeys,
            float rangeStart,
            float rangeEnd)
        {
            if (stampKeys.Count == 0)
            {
                return;
            }

            Keyframe[] oldKeys = curve.keys;
            List<Keyframe> mergedKeys = new List<Keyframe>(oldKeys.Length + stampKeys.Count);
            List<AnimationUtility.TangentMode> leftModes = new List<AnimationUtility.TangentMode>();
            List<AnimationUtility.TangentMode> rightModes = new List<AnimationUtility.TangentMode>();
            List<bool> brokenFlags = new List<bool>();
            List<bool> isNewStampFlags = new List<bool>();

            for (int i = 0; i < oldKeys.Length; ++i)
            {
                float t = oldKeys[i].time;
                if (t < rangeStart - 0.0002f || t > rangeEnd + 0.0002f)
                {
                    mergedKeys.Add(oldKeys[i]);
                    leftModes.Add(AnimationUtility.GetKeyLeftTangentMode(curve, i));
                    rightModes.Add(AnimationUtility.GetKeyRightTangentMode(curve, i));
                    brokenFlags.Add(AnimationUtility.GetKeyBroken(curve, i));
                    isNewStampFlags.Add(false);
                }
            }

            float prevTime = rangeStart - 0.0005f;
            for (int i = 0; i < stampKeys.Count; ++i)
            {
                PendingStampKey sk = stampKeys[i];
                float safeTime = Mathf.Clamp01(Mathf.Max(sk.m_time, prevTime + 0.0002f));
                prevTime = safeTime;

                float tangentVal = sk.m_tangentMode == AnimationUtility.TangentMode.Constant ? float.PositiveInfinity : 0f;
                mergedKeys.Add(new Keyframe(safeTime, Mathf.Clamp01(sk.m_value), tangentVal, tangentVal));
                leftModes.Add(sk.m_tangentMode);
                rightModes.Add(sk.m_tangentMode);
                brokenFlags.Add(sk.m_tangentMode == AnimationUtility.TangentMode.Constant);
                isNewStampFlags.Add(true);
            }

            List<int> sortOrder = new List<int>(mergedKeys.Count);
            for (int i = 0; i < mergedKeys.Count; ++i)
            {
                sortOrder.Add(i);
            }
            sortOrder.Sort((a, b) => mergedKeys[a].time.CompareTo(mergedKeys[b].time));

            Keyframe[] finalKeyArray = new Keyframe[sortOrder.Count];
            for (int i = 0; i < sortOrder.Count; ++i)
            {
                finalKeyArray[i] = mergedKeys[sortOrder[i]];
            }
            curve.keys = finalKeyArray;

            state.m_selectedIndices.Clear();
            for (int i = 0; i < sortOrder.Count && i < curve.length; ++i)
            {
                int origIdx = sortOrder[i];
                AnimationUtility.SetKeyBroken(curve, i, brokenFlags[origIdx]);
                AnimationUtility.SetKeyLeftTangentMode(curve, i, leftModes[origIdx]);
                AnimationUtility.SetKeyRightTangentMode(curve, i, rightModes[origIdx]);

                if (isNewStampFlags[origIdx])
                {
                    state.m_selectedIndices.Add(i);
                }
            }

            state.m_primaryKeyIndex = state.m_selectedIndices.Count > 0 ? state.m_selectedIndices[0] : -1;
        }

        /// <summary>
        /// 選択中のキー群を先頭キーからの相対時間とともに共有クリップボードへコピーします。
        /// </summary>
        internal static void CopySelectedKeysToClipboard(AnimationCurve curve, CurveEditState state)
        {
            SanitizeSelection(state, curve.length);
            if (state.m_selectedIndices.Count == 0)
            {
                return;
            }

            state.m_selectedIndices.Sort();
            m_keyClipboard.Clear();

            Keyframe[] keys = curve.keys;
            float baseTime = keys[state.m_selectedIndices[0]].time;

            for (int i = 0; i < state.m_selectedIndices.Count; ++i)
            {
                int idx = state.m_selectedIndices[i];
                Keyframe k = keys[idx];
                m_keyClipboard.Add(new CopiedKeyData(
                    Mathf.Max(0f, k.time - baseTime),
                    k.value,
                    k.inTangent,
                    k.outTangent,
                    AnimationUtility.GetKeyLeftTangentMode(curve, idx),
                    AnimationUtility.GetKeyRightTangentMode(curve, idx),
                    AnimationUtility.GetKeyBroken(curve, idx)));
            }
        }

        /// <summary>
        /// 共有クリップボードのキー群を現在の再生バー位置を起点として一括ペーストします。
        /// </summary>
        internal static void PasteKeysFromClipboard(
            AnimationCurve curve,
            CurveEditState state,
            float motorLocalProgress,
            float totalWindowFrames)
        {
            if (m_keyClipboard.Count == 0)
            {
                return;
            }

            float pasteBaseTime = Mathf.Clamp01(motorLocalProgress);
            if (state.m_snapToFrame)
            {
                pasteBaseTime = ControllerRumbleTimelineSync.SnapNormalizedToFrame(pasteBaseTime, totalWindowFrames);
            }

            float maxRelTime = m_keyClipboard[m_keyClipboard.Count - 1].m_relativeTime;
            float pasteEndTime = Mathf.Clamp01(pasteBaseTime + maxRelTime);

            Keyframe[] oldKeys = curve.keys;
            List<Keyframe> mergedKeys = new List<Keyframe>(oldKeys.Length + m_keyClipboard.Count);
            List<AnimationUtility.TangentMode> leftModes = new List<AnimationUtility.TangentMode>();
            List<AnimationUtility.TangentMode> rightModes = new List<AnimationUtility.TangentMode>();
            List<bool> brokenFlags = new List<bool>();
            List<bool> isPastedFlags = new List<bool>();

            for (int i = 0; i < oldKeys.Length; ++i)
            {
                float t = oldKeys[i].time;
                bool isOverwritten = m_keyClipboard.Count > 1
                    ? (t >= pasteBaseTime - 0.0002f && t <= pasteEndTime + 0.0002f)
                    : (Mathf.Abs(t - pasteBaseTime) < 0.0002f);

                if (!isOverwritten)
                {
                    mergedKeys.Add(oldKeys[i]);
                    leftModes.Add(AnimationUtility.GetKeyLeftTangentMode(curve, i));
                    rightModes.Add(AnimationUtility.GetKeyRightTangentMode(curve, i));
                    brokenFlags.Add(AnimationUtility.GetKeyBroken(curve, i));
                    isPastedFlags.Add(false);
                }
            }

            float prevTime = pasteBaseTime - 0.0005f;
            for (int i = 0; i < m_keyClipboard.Count; ++i)
            {
                CopiedKeyData item = m_keyClipboard[i];
                float targetTime = Mathf.Clamp01(Mathf.Max(pasteBaseTime + item.m_relativeTime, prevTime + 0.0002f));
                prevTime = targetTime;

                mergedKeys.Add(new Keyframe(targetTime, Mathf.Clamp01(item.m_value), item.m_inTangent, item.m_outTangent));
                leftModes.Add(item.m_leftMode);
                rightModes.Add(item.m_rightMode);
                brokenFlags.Add(item.m_isBroken);
                isPastedFlags.Add(true);
            }

            List<int> sortOrder = new List<int>(mergedKeys.Count);
            for (int i = 0; i < mergedKeys.Count; ++i)
            {
                sortOrder.Add(i);
            }
            sortOrder.Sort((a, b) => mergedKeys[a].time.CompareTo(mergedKeys[b].time));

            Keyframe[] finalKeyArray = new Keyframe[sortOrder.Count];
            for (int i = 0; i < sortOrder.Count; ++i)
            {
                finalKeyArray[i] = mergedKeys[sortOrder[i]];
            }
            curve.keys = finalKeyArray;

            state.m_selectedIndices.Clear();
            for (int i = 0; i < sortOrder.Count && i < curve.length; ++i)
            {
                int origIdx = sortOrder[i];
                AnimationUtility.SetKeyBroken(curve, i, brokenFlags[origIdx]);
                AnimationUtility.SetKeyLeftTangentMode(curve, i, leftModes[origIdx]);
                AnimationUtility.SetKeyRightTangentMode(curve, i, rightModes[origIdx]);

                if (isPastedFlags[origIdx])
                {
                    state.m_selectedIndices.Add(i);
                }
            }
            state.m_primaryKeyIndex = state.m_selectedIndices.Count > 0 ? state.m_selectedIndices[0] : -1;
        }

        /// <summary>
        /// 選択中の単一または複数のキーをドラッグ移動量に応じてまとめて移動します。
        /// </summary>
        /// <returns>
        /// true：キーの位置が更新されました。
        /// false：移動対象がないため更新されませんでした。
        /// </returns>
        internal static bool MoveSelectedKeysByDrag(
            AnimationCurve curve,
            CurveEditState state,
            Vector2 currentNorm,
            float totalWindowFrames)
        {
            if (state.m_dragStartKeys == null || state.m_selectedIndices.Count == 0 ||
                state.m_dragStartKeys.Length != curve.length)
            {
                return false;
            }

            float deltaTime = currentNorm.x - state.m_dragStartNorm.x;
            float deltaValue = currentNorm.y - state.m_dragStartNorm.y;

            state.m_selectedIndices.Sort();
            int firstSel = state.m_selectedIndices[0];
            int lastSel = state.m_selectedIndices[state.m_selectedIndices.Count - 1];

            int refIdx = state.m_primaryKeyIndex >= 0 && state.m_selectedIndices.Contains(state.m_primaryKeyIndex)
                ? state.m_primaryKeyIndex
                : firstSel;

            if (state.m_snapToFrame && totalWindowFrames > 0.001f)
            {
                float snappedRefTime = ControllerRumbleTimelineSync.SnapNormalizedToFrame(
                    state.m_dragStartKeys[refIdx].time + deltaTime,
                    totalWindowFrames);
                deltaTime = snappedRefTime - state.m_dragStartKeys[refIdx].time;
            }
            if (state.m_snapValue)
            {
                float snappedRefVal = Mathf.Round((state.m_dragStartKeys[refIdx].value + deltaValue) * 20f) / 20f;
                deltaValue = snappedRefVal - state.m_dragStartKeys[refIdx].value;
            }

            float minAllowedTime = firstSel > 0 ? state.m_dragStartKeys[firstSel - 1].time + 0.0005f : 0f;
            float maxAllowedTime = lastSel < state.m_dragStartKeys.Length - 1 ? state.m_dragStartKeys[lastSel + 1].time - 0.0005f : 1f;
            float minDelta = minAllowedTime - state.m_dragStartKeys[firstSel].time;
            float maxDelta = maxAllowedTime - state.m_dragStartKeys[lastSel].time;
            deltaTime = Mathf.Clamp(deltaTime, minDelta, maxDelta);

            Keyframe[] updatedKeys = (Keyframe[])state.m_dragStartKeys.Clone();
            for (int i = 0; i < state.m_selectedIndices.Count; ++i)
            {
                int idx = state.m_selectedIndices[i];
                if (idx >= 0 && idx < updatedKeys.Length)
                {
                    updatedKeys[idx].time = Mathf.Clamp01(state.m_dragStartKeys[idx].time + deltaTime);
                    updatedKeys[idx].value = Mathf.Clamp01(state.m_dragStartKeys[idx].value + deltaValue);
                }
            }

            curve.keys = updatedKeys;
            return true;
        }

        /// <summary>
        /// 選択中のすべてのキーに対して相対的な強度変化量（delta）を加算します。
        /// </summary>
        internal static void ApplyRelativeStrengthDelta(AnimationCurve curve, CurveEditState state, float delta)
        {
            Keyframe[] allKeys = curve.keys;
            for (int i = 0; i < state.m_selectedIndices.Count; ++i)
            {
                int idx = state.m_selectedIndices[i];
                if (idx >= 0 && idx < allKeys.Length)
                {
                    allKeys[idx].value = Mathf.Clamp01(allKeys[idx].value + delta);
                }
            }
            curve.keys = allKeys;
        }

        /// <summary>
        /// 選択中のすべてのキーの強度を指定した値に統一します。
        /// </summary>
        internal static void UniformSelectedKeysStrength(AnimationCurve curve, CurveEditState state, float targetValue)
        {
            Keyframe[] allKeys = curve.keys;
            targetValue = Mathf.Clamp01(targetValue);
            for (int i = 0; i < state.m_selectedIndices.Count; ++i)
            {
                int idx = state.m_selectedIndices[i];
                if (idx >= 0 && idx < allKeys.Length)
                {
                    allKeys[idx].value = targetValue;
                }
            }
            curve.keys = allKeys;
        }

        /// <summary>
        /// 選択中の全キーを指定フレーム数だけ左右にシフトします。
        /// </summary>
        internal static void ShiftSelectedKeysByFrame(
            AnimationCurve curve,
            CurveEditState state,
            float frameDelta,
            float totalWindowFrames)
        {
            if (state.m_selectedIndices.Count == 0 || totalWindowFrames <= 0.001f)
            {
                return;
            }

            Keyframe[] keys = curve.keys;
            state.m_selectedIndices.Sort();
            int firstSel = state.m_selectedIndices[0];
            int lastSel = state.m_selectedIndices[state.m_selectedIndices.Count - 1];

            float timeDelta = frameDelta / totalWindowFrames;
            float minAllowedTime = firstSel > 0 ? keys[firstSel - 1].time + 0.0005f : 0f;
            float maxAllowedTime = lastSel < keys.Length - 1 ? keys[lastSel + 1].time - 0.0005f : 1f;
            timeDelta = Mathf.Clamp(timeDelta, minAllowedTime - keys[firstSel].time, maxAllowedTime - keys[lastSel].time);

            for (int i = 0; i < state.m_selectedIndices.Count; ++i)
            {
                int idx = state.m_selectedIndices[i];
                if (idx >= 0 && idx < keys.Length)
                {
                    keys[idx].time = Mathf.Clamp01(keys[idx].time + timeDelta);
                }
            }
            curve.keys = keys;
        }

        /// <summary>
        /// 選択中のキーをまとめて削除します（最低1つのキーは残します）。
        /// </summary>
        internal static void RemoveSelectedKeys(AnimationCurve curve, CurveEditState state)
        {
            state.m_selectedIndices.Sort();
            for (int i = state.m_selectedIndices.Count - 1; i >= 0; --i)
            {
                if (curve.length <= 1)
                {
                    break;
                }
                int idx = state.m_selectedIndices[i];
                if (idx >= 0 && idx < curve.length)
                {
                    curve.RemoveKey(idx);
                }
            }
            SelectSingleKey(state, Mathf.Clamp(state.m_primaryKeyIndex - 1, 0, curve.length - 1));
        }

        /// <summary>
        /// 選択中の全キーに対して指定したタンジェント補間モードを一括適用します。
        /// </summary>
        internal static void SetSelectedKeysTangentPreset(
            AnimationCurve curve,
            CurveEditState state,
            AnimationUtility.TangentMode mode,
            bool flatZeroSlope)
        {
            for (int i = 0; i < state.m_selectedIndices.Count; ++i)
            {
                int index = state.m_selectedIndices[i];
                if (index < 0 || index >= curve.length)
                {
                    continue;
                }
                AnimationUtility.SetKeyBroken(curve, index, flatZeroSlope || mode == AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyLeftTangentMode(curve, index, mode);
                AnimationUtility.SetKeyRightTangentMode(curve, index, mode);
                if (flatZeroSlope)
                {
                    Keyframe key = curve[index];
                    key.inTangent = 0f;
                    key.outTangent = 0f;
                    curve.MoveKey(index, key);
                }
            }
        }

        /// <summary>
        /// 指定した正規化時刻に既存キーがあれば値を更新し、なければ新規キーを挿入します。
        /// </summary>
        internal static int InsertOrMoveKey(AnimationCurve curve, float time, float value)
        {
            time = Mathf.Clamp01(time);
            value = Mathf.Clamp01(value);
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; ++i)
            {
                if (Mathf.Abs(keys[i].time - time) < 0.0002f)
                {
                    Keyframe existing = keys[i];
                    existing.value = value;
                    return curve.MoveKey(i, existing);
                }
            }
            int newIndex = curve.AddKey(new Keyframe(time, value));
            if (newIndex >= 0)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, newIndex, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, newIndex, AnimationUtility.TangentMode.ClampedAuto);
            }
            return newIndex;
        }

        /// <summary>
        /// キー移動時に前後のキーを追い越して順序が壊れないよう時間をクランプします。
        /// </summary>
        internal static float ClampKeyTimeBetweenNeighbors(AnimationCurve curve, int keyIndex, float targetTime)
        {
            float minTime = keyIndex > 0 ? curve[keyIndex - 1].time + 0.0005f : 0f;
            float maxTime = keyIndex < curve.length - 1 ? curve[keyIndex + 1].time - 0.0005f : 1f;
            if (minTime > maxTime)
            {
                return curve[keyIndex].time;
            }
            return Mathf.Clamp(targetTime, minTime, maxTime);
        }

        /// <summary>
        /// 指定した正規化位置（pivot）を基準に水平表示範囲を拡大または縮小します。
        /// </summary>
        internal static void ApplyZoomAtPivot(CurveEditState state, float pivotNormalized, float spanMultiplier)
        {
            float currentSpan = Mathf.Max(MIN_VIEW_SPAN, state.m_viewEnd - state.m_viewStart);
            float newSpan = Mathf.Clamp(currentSpan * spanMultiplier, MIN_VIEW_SPAN, 1f);
            float pivotRatio = Mathf.Clamp01(Mathf.InverseLerp(state.m_viewStart, state.m_viewEnd, pivotNormalized));

            float newStart = Mathf.Clamp(pivotNormalized - (pivotRatio * newSpan), 0f, 1f - newSpan);
            state.m_viewStart = newStart;
            state.m_viewEnd = Mathf.Clamp01(newStart + newSpan);
        }

        /// <summary>
        /// エンベロープ設定の評価結果をカスタムカーブへキーとして焼き込みます。
        /// </summary>
        internal static AnimationCurve BakeEnvelopeToCurve(ControllerRumbleMotorProfile motorProfileInstance, int sampleKeyCount = 9)
        {
            sampleKeyCount = Mathf.Clamp(sampleKeyCount, 3, 25);
            Keyframe[] keys = new Keyframe[sampleKeyCount];
            AnimationCurve dummyCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);

            float start = motorProfileInstance.StartTime;
            float end = Mathf.Max(start + 0.0001f, motorProfileInstance.EndTime);

            for (int i = 0; i < sampleKeyCount; ++i)
            {
                float localT = i / (float)(sampleKeyCount - 1);
                float globalT = Mathf.Lerp(start, end, localT);
                float evaluated = motorProfileInstance.EvaluateMotor(globalT, 1f, dummyCurve);
                keys[i] = new Keyframe(localT, Mathf.Clamp01(evaluated));
            }

            AnimationCurve baked = new AnimationCurve(keys);
            for (int i = 0; i < baked.length; ++i)
            {
                AnimationUtility.SetKeyLeftTangentMode(baked, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(baked, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            return baked;
        }

        /// <summary>カーブの全キーを指定したキー配列で置き換えます。</summary>
        internal static void ReplaceCurveKeys(AnimationCurve curve, params Keyframe[] newKeys)
        {
            curve.keys = newKeys;
            for (int i = 0; i < curve.length; ++i)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
        }

        /// <summary>カーブの時間軸（左右）を反転します。</summary>
        internal static void ReverseCurveTime(AnimationCurve curve)
        {
            Keyframe[] oldKeys = curve.keys;
            Keyframe[] newKeys = new Keyframe[oldKeys.Length];
            for (int i = 0; i < oldKeys.Length; ++i)
            {
                Keyframe src = oldKeys[oldKeys.Length - 1 - i];
                newKeys[i] = new Keyframe(1f - src.time, src.value, -src.outTangent, -src.inTangent);
            }
            curve.keys = newKeys;
        }

        /// <summary>カーブの強度軸（上下）を反転します。</summary>
        internal static void InvertCurveValue(AnimationCurve curve)
        {
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; ++i)
            {
                keys[i].value = 1f - Mathf.Clamp01(keys[i].value);
                keys[i].inTangent = -keys[i].inTangent;
                keys[i].outTangent = -keys[i].outTangent;
            }
            curve.keys = keys;
        }

        /// <summary>単一キーのみを選択状態にします。</summary>
        internal static void SelectSingleKey(CurveEditState state, int keyIndex)
        {
            state.m_selectedIndices.Clear();
            if (keyIndex >= 0)
            {
                state.m_selectedIndices.Add(keyIndex);
            }
            state.m_primaryKeyIndex = keyIndex;
        }

        /// <summary>指定したキーの選択状態をトグル（追加または解除）します。</summary>
        internal static void ToggleKeySelection(CurveEditState state, int keyIndex)
        {
            if (state.m_selectedIndices.Contains(keyIndex))
            {
                state.m_selectedIndices.Remove(keyIndex);
                state.m_primaryKeyIndex = state.m_selectedIndices.Count > 0
                    ? state.m_selectedIndices[state.m_selectedIndices.Count - 1]
                    : -1;
            }
            else
            {
                state.m_selectedIndices.Add(keyIndex);
                state.m_primaryKeyIndex = keyIndex;
            }
        }

        /// <summary>すべてのキーを選択状態にします。</summary>
        internal static void SelectAllKeys(CurveEditState state, int keyCount)
        {
            state.m_selectedIndices.Clear();
            for (int i = 0; i < keyCount; ++i)
            {
                state.m_selectedIndices.Add(i);
            }
            state.m_primaryKeyIndex = keyCount > 0 ? 0 : -1;
        }

        /// <summary>キー選択をすべて解除します。</summary>
        internal static void ClearSelection(CurveEditState state)
        {
            state.m_selectedIndices.Clear();
            state.m_primaryKeyIndex = -1;
        }

        /// <summary>範囲外のインデックスを選択リストから除外します。</summary>
        internal static void SanitizeSelection(CurveEditState state, int keyCount)
        {
            for (int i = state.m_selectedIndices.Count - 1; i >= 0; --i)
            {
                if (state.m_selectedIndices[i] < 0 || state.m_selectedIndices[i] >= keyCount)
                {
                    state.m_selectedIndices.RemoveAt(i);
                }
            }
            if (state.m_primaryKeyIndex < 0 || state.m_primaryKeyIndex >= keyCount)
            {
                state.m_primaryKeyIndex = state.m_selectedIndices.Count > 0 ? state.m_selectedIndices[0] : -1;
            }
        }
    }
}
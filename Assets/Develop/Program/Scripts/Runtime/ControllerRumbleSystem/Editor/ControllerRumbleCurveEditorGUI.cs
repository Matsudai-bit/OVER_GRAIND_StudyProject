using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// Timeline同期、60fps目盛り、矩形まとめ選択、レスポンシブUIを備えたカスタムカーブエディタを提供します。
    /// </summary>
    internal static class ControllerRumbleCurveEditorGUI
    {
        // キャンバス全体の高さと内部マージン定数です（端のキーが切れず選べるよう余白を確保します）。
        private const float CANVAS_HEIGHT = 172f;
        private const float RULER_HEIGHT = 20f;
        private const float LEFT_AXIS_WIDTH = 30f;
        private const float PLOT_PAD_LEFT = 8f;
        private const float PLOT_PAD_RIGHT = 12f;
        private const float PLOT_PAD_TOP = 8f;
        private const float PLOT_PAD_BOTTOM = 10f;
        // キーポイントおよび接線ハンドルのヒット判定半径と描画サイズです。
        private const float KEY_HIT_RADIUS = 11f;
        private const float KEY_DRAW_SIZE = 7f;
        private const float HANDLE_LENGTH = 36f;
        private const float HANDLE_HIT_RADIUS = 8f;
        private const float HANDLE_DRAW_SIZE = 5f;
        // カーブ曲線描画のサンプリング数です。
        private const int CURVE_SAMPLE_COUNT = 129;

        /// <summary>マウスドラッグの操作対象を表す列挙型です。</summary>
        private enum DragMode
        {
            DRAG_NONE,
            DRAG_KEY_MOVE,
            DRAG_BOX_SELECT,
            DRAG_LEFT_TANGENT,
            DRAG_RIGHT_TANGENT,
            DRAG_PLAYHEAD_SCRUB
        }

        /// <summary>各カーブプロパティごとの選択状態・ドラッグ状態を保持する内部クラスです。</summary>
        private sealed class CurveEditState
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
            // キー移動時に整数フレームへスナップするかどうかです。
            internal bool m_snapToFrame = true;
            // キー移動時に強度（縦軸）を5%刻みでスナップするかどうかです。
            internal bool m_snapValue = false;
            // カーブ形状プリセットバーを展開表示するかどうかです。
            internal bool m_showShapePresets = true;
        }

        // プロパティパスごとのカーブ編集状態キャッシュです。
        private static readonly Dictionary<string, CurveEditState> m_states = new Dictionary<string, CurveEditState>();
        // ポリライン描画用の頂点配列キャッシュです。
        private static readonly Vector3[] m_curvePoints = new Vector3[CURVE_SAMPLE_COUNT];

        // エディタ描画用の配色定義です。
        private static readonly Color m_bgColor = new Color(0.12f, 0.12f, 0.13f);
        private static readonly Color m_rulerBgColor = new Color(0.18f, 0.18f, 0.20f);
        private static readonly Color m_subFrameGridColor = new Color(0.22f, 0.22f, 0.24f);
        private static readonly Color m_majorGridColor = new Color(0.33f, 0.33f, 0.36f);
        private static readonly Color m_playheadColor = new Color(0.25f, 0.95f, 1.0f);
        private static readonly Color m_keyNormalColor = new Color(0.92f, 0.92f, 0.92f);
        private static readonly Color m_keySelectedColor = new Color(1.0f, 0.88f, 0.25f);
        private static readonly Color m_tangentColor = new Color(0.75f, 0.85f, 1.0f, 0.85f);
        private static readonly Color m_marqueeFillColor = new Color(0.30f, 0.65f, 1.0f, 0.22f);
        private static readonly Color m_marqueeBorderColor = new Color(0.45f, 0.80f, 1.0f, 0.85f);
        private static readonly Rect m_curveRange = new Rect(0f, 0f, 1f, 1f);

        /// <summary>
        /// Timeline同期機能付きのインタラクティブ・カスタムカーブエディタを描画します。
        /// </summary>
        /// <param name="curveProp">対象のAnimationCurveプロパティ。</param>
        /// <param name="label">カーブの表示ラベル。</param>
        /// <param name="curveColor">カーブのテーマカラー。</param>
        /// <param name="syncContext">現在のTimeline同期コンテキスト。</param>
        /// <param name="windowStart">モーター稼働開始位置（0～1）。</param>
        /// <param name="windowEnd">モーター稼働終了位置（0～1）。</param>
        internal static void DrawTimelineSyncedCurve(
            SerializedProperty curveProp,
            string label,
            Color curveColor,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart = 0f,
            float windowEnd = 1f)
        {
            if (curveProp == null)
            {
                return;
            }

            string stateKey = $"{curveProp.serializedObject.targetObject.GetInstanceID()}_{curveProp.propertyPath}";
            if (!m_states.TryGetValue(stateKey, out CurveEditState state))
            {
                state = new CurveEditState();
                m_states.Add(stateKey, state);
            }

            windowStart = Mathf.Clamp01(windowStart);
            windowEnd = Mathf.Clamp(windowEnd, windowStart, 1f);
            float windowRatio = Mathf.Max(0.0001f, windowEnd - windowStart);
            float totalWindowFrames = Mathf.Max(1f, syncContext.TotalCycleFrames * windowRatio);
            float startFrameOffset = syncContext.TotalCycleFrames * windowStart;

            bool isPlayheadInMotor = ControllerRumbleTimelineSync.TryGetMotorLocalProgress(
                syncContext.CycleProgress,
                windowStart,
                windowEnd,
                out float motorLocalProgress);

            AnimationCurve curve = curveProp.animationCurveValue ?? AnimationCurve.Linear(0f, 1f, 1f, 0f);
            SanitizeSelection(state, curve.length);

            // 上部ヘッダー（ポップアップCurveFieldとスナップ・全選択バーを狭い幅でも収まるよう2段で配置します）。
            EditorGUI.BeginChangeCheck();
            AnimationCurve fieldCurve = EditorGUILayout.CurveField(
                new GUIContent(label, "下のキャンバスで直接キー選択・ドラッグまとめ選択・フレーム合わせができます。"),
                curve,
                curveColor,
                m_curveRange);
            if (EditorGUI.EndChangeCheck())
            {
                curve = fieldCurve;
                curveProp.animationCurveValue = curve;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                state.m_snapToFrame = GUILayout.Toggle(
                    state.m_snapToFrame,
                    new GUIContent($"1F吸着 ({syncContext.FrameRate:0}fps)", "キー移動時に1フレーム単位へ吸着させます。"),
                    EditorStyles.miniButtonLeft);

                state.m_snapValue = GUILayout.Toggle(
                    state.m_snapValue,
                    new GUIContent("強度5%刻み", "キー移動時に縦軸の強度を0.05単位に吸着させます。"),
                    EditorStyles.miniButtonMid);

                if (GUILayout.Button(new GUIContent("全キー選択", "カーブ上のすべてのキーをまとめて選択します。"), EditorStyles.miniButtonRight))
                {
                    SelectAllKeys(state, curve.length);
                }
            }

            // インタラクティブ・カーブキャンバス本体を描画します。
            Rect canvasRect = EditorGUILayout.GetControlRect(false, CANVAS_HEIGHT);
            bool curveChanged = DrawInteractiveCanvas(
                canvasRect,
                curve,
                state,
                curveColor,
                syncContext,
                windowStart,
                windowEnd,
                totalWindowFrames,
                startFrameOffset,
                isPlayheadInMotor,
                motorLocalProgress);

            // Timeline再生バー位置からのキー操作UI（狭い幅でも折り返してまとまります）。
            if (DrawPlayheadKeyToolbar(curve, state, syncContext, isPlayheadInMotor, motorLocalProgress, totalWindowFrames, startFrameOffset))
            {
                curveChanged = true;
            }

            // 選択中キー（単一・複数対応）の編集パネルを描画します。
            if (DrawSelectedKeysInspector(curve, state, totalWindowFrames, startFrameOffset, syncContext.FrameRate))
            {
                curveChanged = true;
            }

            // カーブ形状プリセットバー（レスポンシブ自動折り返しグリッド）を描画します。
            if (DrawCurveShapePresetsBar(curve, state))
            {
                curveChanged = true;
            }

            if (curveChanged)
            {
                curveProp.animationCurveValue = curve;
            }
        }

        /// <summary>
        /// エンベロープ設定（IMPACT / ADSR / RAMP）の評価結果をカスタムカーブへキーとして焼き込みます。
        /// </summary>
        /// <param name="motorProfileInstance">評価元のモータープロファイル。</param>
        /// <param name="sampleKeyCount">生成するキーの数。</param>
        /// <returns>波形が焼き込まれたAnimationCurve。</returns>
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

        /// <summary>
        /// カーブキャンバスの描画とマウス入力処理を行います。
        /// </summary>
        /// <returns>
        /// true：カーブのキーまたは接線が変更されました。
        /// false：カーブの変更はありません。
        /// </returns>
        private static bool DrawInteractiveCanvas(
            Rect canvasRect,
            AnimationCurve curve,
            CurveEditState state,
            Color curveColor,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd,
            float totalWindowFrames,
            float startFrameOffset,
            bool isPlayheadInMotor,
            float motorLocalProgress)
        {
            // 端のポイント（time=0, time=1, value=0, value=1）も内側に入って選びやすいようパディングを設けます。
            Rect rulerRect = new Rect(
                canvasRect.x + LEFT_AXIS_WIDTH + PLOT_PAD_LEFT,
                canvasRect.y,
                Mathf.Max(10f, canvasRect.width - LEFT_AXIS_WIDTH - PLOT_PAD_LEFT - PLOT_PAD_RIGHT),
                RULER_HEIGHT);

            Rect plotRect = new Rect(
                rulerRect.x,
                rulerRect.yMax + PLOT_PAD_TOP,
                rulerRect.width,
                Mathf.Max(10f, canvasRect.height - RULER_HEIGHT - PLOT_PAD_TOP - PLOT_PAD_BOTTOM));

            bool changed = HandleCanvasMouseInput(
                canvasRect,
                rulerRect,
                plotRect,
                curve,
                state,
                syncContext,
                windowStart,
                windowEnd,
                totalWindowFrames);

            if (Event.current.type == EventType.Repaint)
            {
                DrawCanvasBackgroundAndGrid(canvasRect, rulerRect, plotRect, totalWindowFrames, startFrameOffset, syncContext.FrameRate);
                DrawCurveLine(plotRect, curve, curveColor);
                DrawPlayheadLine(rulerRect, plotRect, syncContext, isPlayheadInMotor, motorLocalProgress, totalWindowFrames, startFrameOffset);
                DrawKeysAndTangents(plotRect, curve, state);
                DrawBoxSelectionMarquee(state);
            }

            return changed;
        }

        /// <summary>
        /// 背景、60fpsフレーム目盛りルーラー、グリッド線を描画します。
        /// </summary>
        private static void DrawCanvasBackgroundAndGrid(
            Rect canvasRect,
            Rect rulerRect,
            Rect plotRect,
            float totalWindowFrames,
            float startFrameOffset,
            float frameRate)
        {
            EditorGUI.DrawRect(canvasRect, m_bgColor);
            EditorGUI.DrawRect(new Rect(canvasRect.x, canvasRect.y, canvasRect.width, RULER_HEIGHT), m_rulerBgColor);

            Color oldContentColor = GUI.contentColor;
            GUI.contentColor = new Color(0.8f, 0.8f, 0.8f);
            for (int i = 0; i <= 4; ++i)
            {
                float ratio = i / 4f;
                float y = Mathf.Lerp(plotRect.yMax, plotRect.yMin, ratio);
                EditorGUI.DrawRect(new Rect(plotRect.xMin, y, plotRect.width, 1f), i % 2 == 0 ? m_majorGridColor : m_subFrameGridColor);
                if (i % 2 == 0)
                {
                    GUI.Label(new Rect(canvasRect.x + 2f, y - 7f, LEFT_AXIS_WIDTH, 14f), $"{ratio:F1}", EditorStyles.miniLabel);
                }
            }

            int roundedTotalFrames = Mathf.Max(1, Mathf.RoundToInt(totalWindowFrames));
            int majorFrameStep = CalculateMajorFrameStep(roundedTotalFrames);

            float pixelsPerFrame = plotRect.width / Mathf.Max(1f, totalWindowFrames);
            if (pixelsPerFrame >= 4.5f)
            {
                for (int f = 1; f < roundedTotalFrames; ++f)
                {
                    if (f % majorFrameStep == 0)
                    {
                        continue;
                    }
                    float t = f / totalWindowFrames;
                    float x = Mathf.Lerp(plotRect.xMin, plotRect.xMax, t);
                    EditorGUI.DrawRect(new Rect(x, plotRect.yMin, 1f, plotRect.height), m_subFrameGridColor);
                    EditorGUI.DrawRect(new Rect(x, rulerRect.yMax - 4f, 1f, 4f), m_majorGridColor);
                }
            }

            for (int f = 0; f <= roundedTotalFrames; f += majorFrameStep)
            {
                float t = Mathf.Clamp01(f / totalWindowFrames);
                float x = Mathf.Lerp(plotRect.xMin, plotRect.xMax, t);
                EditorGUI.DrawRect(new Rect(x, plotRect.yMin, 1f, plotRect.height), m_majorGridColor);
                EditorGUI.DrawRect(new Rect(x, rulerRect.yMax - 8f, 1f, 8f), Color.gray);

                float displayFrame = startFrameOffset + f;
                float labelX = Mathf.Clamp(x - 10f, rulerRect.xMin, rulerRect.xMax - 24f);
                GUI.Label(new Rect(labelX, rulerRect.y + 1f, 34f, 14f), $"{displayFrame:0}F", EditorStyles.miniLabel);
            }

            EditorGUI.DrawRect(new Rect(plotRect.xMax, plotRect.yMin, 1f, plotRect.height), m_majorGridColor);
            GUI.Label(new Rect(canvasRect.x + 2f, rulerRect.y + 1f, LEFT_AXIS_WIDTH + 6f, 14f), $"{frameRate:0}fps", EditorStyles.miniLabel);
            GUI.contentColor = oldContentColor;
        }

        /// <summary>
        /// 総フレーム数から見やすい主要フレーム目盛り間隔を算出します。
        /// </summary>
        private static int CalculateMajorFrameStep(int totalFrames)
        {
            if (totalFrames <= 10) return 1;
            if (totalFrames <= 20) return 2;
            if (totalFrames <= 45) return 5;
            if (totalFrames <= 90) return 10;
            if (totalFrames <= 180) return 15;
            if (totalFrames <= 360) return 30;
            return 60;
        }

        /// <summary>
        /// AnimationCurveの波形曲線を描画します。
        /// </summary>
        private static void DrawCurveLine(Rect plotRect, AnimationCurve curve, Color curveColor)
        {
            for (int i = 0; i < CURVE_SAMPLE_COUNT; ++i)
            {
                float t = i / (float)(CURVE_SAMPLE_COUNT - 1);
                float v = Mathf.Clamp01(curve.Evaluate(t));
                m_curvePoints[i] = new Vector3(
                    Mathf.Lerp(plotRect.xMin, plotRect.xMax, t),
                    Mathf.Lerp(plotRect.yMax, plotRect.yMin, v),
                    0f);
            }

            Handles.BeginGUI();
            Color prevColor = Handles.color;
            Handles.color = curveColor;
            Handles.DrawAAPolyLine(2.2f, m_curvePoints);
            Handles.color = prevColor;
            Handles.EndGUI();
        }

        /// <summary>
        /// Timelineと同期した再生バー（プレイヘッド）と現在フレームバッジを描画します。
        /// </summary>
        private static void DrawPlayheadLine(
            Rect rulerRect,
            Rect plotRect,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            bool isPlayheadInMotor,
            float motorLocalProgress,
            float totalWindowFrames,
            float startFrameOffset)
        {
            if (!syncContext.HasTimelineClip)
            {
                return;
            }

            float clampedProgress = Mathf.Clamp01(motorLocalProgress);
            float playheadX = Mathf.Lerp(plotRect.xMin, plotRect.xMax, clampedProgress);
            Color lineColor = (syncContext.IsPlayheadInsideClip && isPlayheadInMotor)
                ? m_playheadColor
                : new Color(m_playheadColor.r, m_playheadColor.g, m_playheadColor.b, 0.35f);

            EditorGUI.DrawRect(new Rect(playheadX - 1f, rulerRect.yMin, 2f, (plotRect.yMax - rulerRect.yMin) + 4f), lineColor);

            float currentFrame = startFrameOffset + (clampedProgress * totalWindowFrames);
            Rect headBadge = new Rect(Mathf.Clamp(playheadX - 18f, rulerRect.xMin, rulerRect.xMax - 36f), rulerRect.yMin + 1f, 36f, 13f);
            EditorGUI.DrawRect(headBadge, new Color(0.08f, 0.28f, 0.35f, 0.92f));

            Color prevContent = GUI.contentColor;
            GUI.contentColor = m_playheadColor;
            GUI.Label(headBadge, $"{currentFrame:0.0}F", EditorStyles.miniLabel);
            GUI.contentColor = prevContent;
        }

        /// <summary>
        /// カーブ上のすべてのキーポイントと、代表選択キーの左右接線ハンドルを描画します。
        /// </summary>
        private static void DrawKeysAndTangents(Rect plotRect, AnimationCurve curve, CurveEditState state)
        {
            Keyframe[] keys = curve.keys;

            // 単一選択または代表キーの接線ハンドルを描画します。
            if (state.m_primaryKeyIndex >= 0 && state.m_primaryKeyIndex < keys.Length)
            {
                Keyframe primaryKey = keys[state.m_primaryKeyIndex];
                Vector2 keyPos = ConvertNormalizedToScreen(plotRect, primaryKey.time, primaryKey.value);

                Handles.BeginGUI();
                Color prevColor = Handles.color;
                Handles.color = m_tangentColor;

                if (state.m_primaryKeyIndex > 0 && !float.IsInfinity(primaryKey.inTangent))
                {
                    Vector2 leftHandle = GetTangentHandlePosition(plotRect, keyPos, primaryKey.inTangent, true);
                    Handles.DrawLine(keyPos, leftHandle);
                    EditorGUI.DrawRect(new Rect(leftHandle.x - (HANDLE_DRAW_SIZE * 0.5f), leftHandle.y - (HANDLE_DRAW_SIZE * 0.5f), HANDLE_DRAW_SIZE, HANDLE_DRAW_SIZE), m_tangentColor);
                }

                if (state.m_primaryKeyIndex < keys.Length - 1 && !float.IsInfinity(primaryKey.outTangent))
                {
                    Vector2 rightHandle = GetTangentHandlePosition(plotRect, keyPos, primaryKey.outTangent, false);
                    Handles.DrawLine(keyPos, rightHandle);
                    EditorGUI.DrawRect(new Rect(rightHandle.x - (HANDLE_DRAW_SIZE * 0.5f), rightHandle.y - (HANDLE_DRAW_SIZE * 0.5f), HANDLE_DRAW_SIZE, HANDLE_DRAW_SIZE), m_tangentColor);
                }

                Handles.color = prevColor;
                Handles.EndGUI();
            }

            // 各キーポイントを描画します（選択されているキーは大きく黄色で強調表示します）。
            for (int i = 0; i < keys.Length; ++i)
            {
                Vector2 pos = ConvertNormalizedToScreen(plotRect, keys[i].time, keys[i].value);
                bool isSelected = state.m_selectedIndices.Contains(i);
                float size = isSelected ? KEY_DRAW_SIZE + 2f : KEY_DRAW_SIZE;
                Color keyColor = isSelected ? m_keySelectedColor : m_keyNormalColor;

                EditorGUI.DrawRect(new Rect(pos.x - (size * 0.5f) - 1f, pos.y - (size * 0.5f) - 1f, size + 2f, size + 2f), Color.black);
                EditorGUI.DrawRect(new Rect(pos.x - (size * 0.5f), pos.y - (size * 0.5f), size, size), keyColor);
            }
        }

        /// <summary>
        /// ドラッグによる矩形まとめ選択（ボックス選択）の半透明枠を描画します。
        /// </summary>
        private static void DrawBoxSelectionMarquee(CurveEditState state)
        {
            if (state.m_dragMode != DragMode.DRAG_BOX_SELECT)
            {
                return;
            }
            Rect box = GetNormalizedRect(state.m_boxStartPos, state.m_boxCurrentPos);
            EditorGUI.DrawRect(box, m_marqueeFillColor);
            EditorGUI.DrawRect(new Rect(box.xMin, box.yMin, box.width, 1f), m_marqueeBorderColor);
            EditorGUI.DrawRect(new Rect(box.xMin, box.yMax - 1f, box.width, 1f), m_marqueeBorderColor);
            EditorGUI.DrawRect(new Rect(box.xMin, box.yMin, 1f, box.height), m_marqueeBorderColor);
            EditorGUI.DrawRect(new Rect(box.xMax - 1f, box.yMin, 1f, box.height), m_marqueeBorderColor);
        }

        /// <summary>
        /// キャンバス内のマウス操作（端のポイント選択、ドラッグまとめ選択、複数キー移動、接線調整、スクラブ）を処理します。
        /// </summary>
        /// <returns>
        /// true：マウス操作によってカーブが変更されました。
        /// false：カーブの変更はありません。
        /// </returns>
        private static bool HandleCanvasMouseInput(
            Rect canvasRect,
            Rect rulerRect,
            Rect plotRect,
            AnimationCurve curve,
            CurveEditState state,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd,
            float totalWindowFrames)
        {
            Event ev = Event.current;
            Vector2 mousePos = ev.mousePosition;
            Keyframe[] keys = curve.keys;
            bool changed = false;

            // 端にあるキーの外周をクリックしても確実に反応するよう、プロット領域を拡張したヒット領域を用意します。
            Rect expandedPlotRect = new Rect(
                plotRect.xMin - KEY_HIT_RADIUS,
                plotRect.yMin - KEY_HIT_RADIUS,
                plotRect.width + (KEY_HIT_RADIUS * 2f),
                plotRect.height + (KEY_HIT_RADIUS * 2f));

            switch (ev.type)
            {
                case EventType.MouseDown:
                    if (!canvasRect.Contains(mousePos))
                    {
                        break;
                    }

                    // 1. まず最優先で接線ハンドルとキーポイント（一番端のポイント含む）のヒット判定を行います。
                    if (ev.button == 0 && expandedPlotRect.Contains(mousePos))
                    {
                        if (TryHitTangentHandle(plotRect, keys, state.m_primaryKeyIndex, mousePos, out DragMode tangentDragMode))
                        {
                            state.m_dragMode = tangentDragMode;
                            ev.Use();
                            break;
                        }

                        int hitKey = FindHoveredKeyIndex(plotRect, keys, mousePos);
                        if (hitKey >= 0)
                        {
                            if (ev.shift)
                            {
                                ToggleKeySelection(state, hitKey);
                            }
                            else if (!state.m_selectedIndices.Contains(hitKey))
                            {
                                SelectSingleKey(state, hitKey);
                            }
                            else
                            {
                                state.m_primaryKeyIndex = hitKey;
                            }

                            state.m_dragMode = DragMode.DRAG_KEY_MOVE;
                            state.m_dragStartNorm = ConvertScreenToNormalized(plotRect, mousePos);
                            state.m_dragStartKeys = curve.keys;
                            ev.Use();
                            break;
                        }
                    }

                    // 2. キーに当たっておらず、上部ルーラー内をクリックした場合はTimeline再生バーをスクラブします。
                    if (ev.button == 0 && mousePos.y <= canvasRect.yMin + RULER_HEIGHT)
                    {
                        state.m_dragMode = DragMode.DRAG_PLAYHEAD_SCRUB;
                        ScrubTimelineFromMouse(plotRect, mousePos.x, syncContext, windowStart, windowEnd, state.m_snapToFrame);
                        ev.Use();
                        break;
                    }

                    // 3. 右クリック時はキー上の場合は削除、空白部の場合は新規キーを追加します。
                    if (ev.button == 1 && expandedPlotRect.Contains(mousePos))
                    {
                        int hitRightKey = FindHoveredKeyIndex(plotRect, keys, mousePos);
                        if (hitRightKey >= 0 && keys.Length > 1)
                        {
                            curve.RemoveKey(hitRightKey);
                            SelectSingleKey(state, Mathf.Clamp(hitRightKey - 1, 0, curve.length - 1));
                            changed = true;
                        }
                        else
                        {
                            Vector2 norm = ConvertScreenToNormalized(plotRect, mousePos);
                            float newTime = state.m_snapToFrame
                                ? ControllerRumbleTimelineSync.SnapNormalizedToFrame(norm.x, totalWindowFrames)
                                : norm.x;
                            int addedIdx = InsertOrMoveKey(curve, newTime, norm.y);
                            SelectSingleKey(state, addedIdx);
                            changed = true;
                        }
                        ev.Use();
                        break;
                    }

                    // 4. 空白部分の左ダブルクリックで新規キー追加、シングルクリック＆ドラッグで矩形まとめ選択を開始します。
                    if (ev.button == 0)
                    {
                        if (ev.clickCount >= 2)
                        {
                            Vector2 norm = ConvertScreenToNormalized(plotRect, mousePos);
                            float newTime = state.m_snapToFrame
                                ? ControllerRumbleTimelineSync.SnapNormalizedToFrame(norm.x, totalWindowFrames)
                                : norm.x;
                            float newValue = state.m_snapValue ? Mathf.Round(norm.y * 20f) / 20f : norm.y;
                            int addedIdx = InsertOrMoveKey(curve, newTime, newValue);
                            SelectSingleKey(state, addedIdx);
                            state.m_dragMode = DragMode.DRAG_KEY_MOVE;
                            state.m_dragStartNorm = ConvertScreenToNormalized(plotRect, mousePos);
                            state.m_dragStartKeys = curve.keys;
                            changed = true;
                        }
                        else
                        {
                            if (!ev.shift)
                            {
                                ClearSelection(state);
                            }
                            state.m_dragMode = DragMode.DRAG_BOX_SELECT;
                            state.m_boxStartPos = mousePos;
                            state.m_boxCurrentPos = mousePos;
                        }
                        ev.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (state.m_dragMode == DragMode.DRAG_NONE)
                    {
                        break;
                    }

                    if (state.m_dragMode == DragMode.DRAG_PLAYHEAD_SCRUB)
                    {
                        ScrubTimelineFromMouse(plotRect, mousePos.x, syncContext, windowStart, windowEnd, state.m_snapToFrame);
                        ev.Use();
                        break;
                    }

                    if (state.m_dragMode == DragMode.DRAG_BOX_SELECT)
                    {
                        state.m_boxCurrentPos = mousePos;
                        UpdateBoxSelection(plotRect, keys, state, ev.shift);
                        HandleUtility.Repaint();
                        ev.Use();
                        break;
                    }

                    if (state.m_dragMode == DragMode.DRAG_KEY_MOVE)
                    {
                        if (MoveSelectedKeysByDrag(plotRect, curve, state, mousePos, totalWindowFrames))
                        {
                            changed = true;
                        }
                        ev.Use();
                        break;
                    }

                    if (state.m_dragMode == DragMode.DRAG_LEFT_TANGENT || state.m_dragMode == DragMode.DRAG_RIGHT_TANGENT)
                    {
                        if (state.m_primaryKeyIndex >= 0 && state.m_primaryKeyIndex < curve.length)
                        {
                            Keyframe tangentKey = curve[state.m_primaryKeyIndex];
                            Vector2 keyScreen = ConvertNormalizedToScreen(plotRect, tangentKey.time, tangentKey.value);
                            float slope = CalculateTangentFromScreen(plotRect, keyScreen, mousePos, state.m_dragMode == DragMode.DRAG_LEFT_TANGENT);

                            AnimationUtility.SetKeyBroken(curve, state.m_primaryKeyIndex, true);
                            if (state.m_dragMode == DragMode.DRAG_LEFT_TANGENT)
                            {
                                AnimationUtility.SetKeyLeftTangentMode(curve, state.m_primaryKeyIndex, AnimationUtility.TangentMode.Free);
                                tangentKey = curve[state.m_primaryKeyIndex];
                                tangentKey.inTangent = slope;
                            }
                            else
                            {
                                AnimationUtility.SetKeyRightTangentMode(curve, state.m_primaryKeyIndex, AnimationUtility.TangentMode.Free);
                                tangentKey = curve[state.m_primaryKeyIndex];
                                tangentKey.outTangent = slope;
                            }

                            state.m_primaryKeyIndex = curve.MoveKey(state.m_primaryKeyIndex, tangentKey);
                            changed = true;
                        }
                        ev.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (state.m_dragMode != DragMode.DRAG_NONE)
                    {
                        state.m_dragMode = DragMode.DRAG_NONE;
                        state.m_dragStartKeys = null;
                        HandleUtility.Repaint();
                        ev.Use();
                    }
                    break;
            }

            return changed;
        }

        /// <summary>
        /// 選択中の単一または複数のキーをドラッグ移動量に応じてまとめて移動します。
        /// </summary>
        /// <returns>
        /// true：キーの位置が更新されました。
        /// false：移動対象がないため更新されませんでした。
        /// </returns>
        private static bool MoveSelectedKeysByDrag(
            Rect plotRect,
            AnimationCurve curve,
            CurveEditState state,
            Vector2 mousePos,
            float totalWindowFrames)
        {
            if (state.m_dragStartKeys == null || state.m_selectedIndices.Count == 0 ||
                state.m_dragStartKeys.Length != curve.length)
            {
                return false;
            }

            Vector2 currentNorm = ConvertScreenToNormalized(plotRect, mousePos);
            float deltaTime = currentNorm.x - state.m_dragStartNorm.x;
            float deltaValue = currentNorm.y - state.m_dragStartNorm.y;

            state.m_selectedIndices.Sort();
            int firstSel = state.m_selectedIndices[0];
            int lastSel = state.m_selectedIndices[state.m_selectedIndices.Count - 1];

            // 代表キーを基準にフレームスナップと強度スナップを適用します。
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

            // 選択グループ全体が非選択の前後キーを追い越さないように移動量（deltaTime）を制限します。
            float minAllowedTime = firstSel > 0 ? state.m_dragStartKeys[firstSel - 1].time + 0.001f : 0f;
            float maxAllowedTime = lastSel < state.m_dragStartKeys.Length - 1 ? state.m_dragStartKeys[lastSel + 1].time - 0.001f : 1f;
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
        /// Timelineの再生バー位置からキーを打刻するUIを、狭いInspectorでもはみ出ない2段レイアウトで描画します。
        /// </summary>
        /// <returns>
        /// true：ボタン操作でキーが追加または更新されました。
        /// false：変更はありません。
        /// </returns>
        private static bool DrawPlayheadKeyToolbar(
            AnimationCurve curve,
            CurveEditState state,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            bool isPlayheadInMotor,
            float motorLocalProgress,
            float totalWindowFrames,
            float startFrameOffset)
        {
            if (!syncContext.HasTimelineClip)
            {
                EditorGUILayout.LabelField("操作: 空白ドラッグで複数まとめ選択 / ダブルクリックで追加 / 右クリックで削除", EditorStyles.wordWrappedMiniLabel);
                return false;
            }

            bool changed = false;
            float snappedLocalProgress = state.m_snapToFrame
                ? ControllerRumbleTimelineSync.SnapNormalizedToFrame(motorLocalProgress, totalWindowFrames)
                : Mathf.Clamp01(motorLocalProgress);
            float displayFrame = startFrameOffset + (snappedLocalProgress * totalWindowFrames);
            float currentCurveValue = Mathf.Clamp01(curve.Evaluate(snappedLocalProgress));

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Timeline再生バー位置: {displayFrame:0.0}F / {startFrameOffset + totalWindowFrames:0.0}F (現在値 {currentCurveValue:P0})",
                    EditorStyles.miniBoldLabel);

                using (new EditorGUI.DisabledScope(!syncContext.IsPlayheadInsideClip || !isPlayheadInMotor))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(new GUIContent("+現在位置にキー", "再生バーのフレーム位置に現在の値でキーを打ちます。"), EditorStyles.miniButtonLeft))
                        {
                            int idx = InsertOrMoveKey(curve, snappedLocalProgress, currentCurveValue);
                            SelectSingleKey(state, idx);
                            changed = true;
                        }
                        if (GUILayout.Button(new GUIContent("最大 (1.0)", "再生バーのフレームに強度100%のピークキーを打ちます。"), EditorStyles.miniButtonMid))
                        {
                            int idx = InsertOrMoveKey(curve, snappedLocalProgress, 1f);
                            SelectSingleKey(state, idx);
                            changed = true;
                        }
                        if (GUILayout.Button(new GUIContent("ゼロ (0.0)", "再生バーのフレームに強度0%のキーを打ちます。"), EditorStyles.miniButtonRight))
                        {
                            int idx = InsertOrMoveKey(curve, snappedLocalProgress, 0f);
                            SelectSingleKey(state, idx);
                            changed = true;
                        }
                    }
                }
            }
            return changed;
        }

        /// <summary>
        /// 選択中のキー（単一または複数まとめ選択）のフレーム移動・強度・補間形状パネルをコンパクトに描画します。
        /// </summary>
        /// <returns>
        /// true：選択キーが編集または削除されました。
        /// false：変更はありません。
        /// </returns>
        private static bool DrawSelectedKeysInspector(
            AnimationCurve curve,
            CurveEditState state,
            float totalWindowFrames,
            float startFrameOffset,
            float frameRate)
        {
            SanitizeSelection(state, curve.length);
            if (state.m_selectedIndices.Count == 0)
            {
                return false;
            }

            bool changed = false;
            int selectedCount = state.m_selectedIndices.Count;
            int primaryIdx = state.m_primaryKeyIndex >= 0 ? state.m_primaryKeyIndex : state.m_selectedIndices[0];
            Keyframe primaryKey = curve[primaryIdx];
            float currentLocalFrame = primaryKey.time * totalWindowFrames;
            float displayFrame = startFrameOffset + currentLocalFrame;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                // 1段目：選択状態ラベルとフレーム移動・削除ボタン（固定ラベル幅を使わず狭い幅でも収めます）。
                using (new EditorGUILayout.HorizontalScope())
                {
                    string title = selectedCount > 1
                        ? $"複数選択 ({selectedCount}個)"
                        : $"キー #{primaryIdx + 1} ({displayFrame / Mathf.Max(1f, frameRate):F2}s)";
                    EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel, GUILayout.Width(102f));

                    if (selectedCount == 1)
                    {
                        GUILayout.Label("位置(F)", EditorStyles.miniLabel, GUILayout.Width(40f));
                        EditorGUI.BeginChangeCheck();
                        float inputFrame = EditorGUILayout.FloatField(displayFrame, GUILayout.Width(46f));
                        if (EditorGUI.EndChangeCheck())
                        {
                            float targetLocalFrame = Mathf.Clamp(inputFrame - startFrameOffset, 0f, totalWindowFrames);
                            primaryKey.time = ClampKeyTimeBetweenNeighbors(curve, primaryIdx, targetLocalFrame / totalWindowFrames);
                            primaryIdx = curve.MoveKey(primaryIdx, primaryKey);
                            SelectSingleKey(state, primaryIdx);
                            changed = true;
                        }
                    }

                    if (GUILayout.Button("-1F", EditorStyles.miniButtonLeft, GUILayout.Width(32f)))
                    {
                        ShiftSelectedKeysByFrame(curve, state, -1f, totalWindowFrames);
                        changed = true;
                    }
                    if (GUILayout.Button("+1F", EditorStyles.miniButtonRight, GUILayout.Width(32f)))
                    {
                        ShiftSelectedKeysByFrame(curve, state, 1f, totalWindowFrames);
                        changed = true;
                    }

                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(curve.length <= 1))
                    {
                        if (GUILayout.Button("削除", EditorStyles.miniButton, GUILayout.Width(42f)))
                        {
                            RemoveSelectedKeys(curve, state);
                            return true;
                        }
                    }
                }

                // 2段目：強度スライダー（複数選択時は選択中の全キーの強度を一括設定します）。
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("強度", EditorStyles.miniLabel, GUILayout.Width(32f));
                    EditorGUI.BeginChangeCheck();
                    float newValue = EditorGUILayout.Slider(primaryKey.value, 0f, 1f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Keyframe[] allKeys = curve.keys;
                        for (int i = 0; i < state.m_selectedIndices.Count; ++i)
                        {
                            int idx = state.m_selectedIndices[i];
                            if (idx >= 0 && idx < allKeys.Length)
                            {
                                allKeys[idx].value = Mathf.Clamp01(newValue);
                            }
                        }
                        curve.keys = allKeys;
                        changed = true;
                    }
                }

                // 3段目：補間形状（Tangent）切替ボタン（選択中の全キーへ一括適用します）。
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("補間", EditorStyles.miniLabel, GUILayout.Width(32f));
                    if (GUILayout.Button("滑らか", EditorStyles.miniButtonLeft))
                    {
                        SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.ClampedAuto, false);
                        changed = true;
                    }
                    if (GUILayout.Button("直線", EditorStyles.miniButtonMid))
                    {
                        SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.Linear, false);
                        changed = true;
                    }
                    if (GUILayout.Button("水平", EditorStyles.miniButtonMid))
                    {
                        SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.Free, true);
                        changed = true;
                    }
                    if (GUILayout.Button("階段", EditorStyles.miniButtonRight))
                    {
                        SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.Constant, false);
                        changed = true;
                    }
                }
            }
            return changed;
        }

        /// <summary>
        /// カーブ形状プリセットと反転ボタンを、Inspectorの幅に合わせて自動折り返しグリッドで描画します。
        /// </summary>
        /// <returns>
        /// true：カーブ形状または反転が適用されました。
        /// false：変更はありません。
        /// </returns>
        private static bool DrawCurveShapePresetsBar(AnimationCurve curve, CurveEditState state)
        {
            bool changed = false;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                state.m_showShapePresets = EditorGUILayout.Foldout(state.m_showShapePresets, "カーブ全体形状プリセット・反転", true);
                if (!state.m_showShapePresets)
                {
                    return false;
                }

                // 狭いウィンドウでも絶対にはみ出ないよう、3列×2段のグリッドで配置します。
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("減衰 (1→0)", EditorStyles.miniButtonLeft))
                    {
                        ReplaceCurveKeys(curve, new Keyframe(0f, 1f, 0f, -2f), new Keyframe(1f, 0f, 0f, 0f));
                        SelectSingleKey(state, 0);
                        changed = true;
                    }
                    if (GUILayout.Button("上昇 (0→1)", EditorStyles.miniButtonMid))
                    {
                        ReplaceCurveKeys(curve, new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 0f));
                        SelectSingleKey(state, 1);
                        changed = true;
                    }
                    if (GUILayout.Button("山型 (0→1→0)", EditorStyles.miniButtonRight))
                    {
                        ReplaceCurveKeys(curve, new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
                        SelectSingleKey(state, 1);
                        changed = true;
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("一定 (1.0)", EditorStyles.miniButtonLeft))
                    {
                        ReplaceCurveKeys(curve, new Keyframe(0f, 1f), new Keyframe(1f, 1f));
                        SelectSingleKey(state, 0);
                        changed = true;
                    }
                    if (GUILayout.Button("時間反転 (左右)", EditorStyles.miniButtonMid))
                    {
                        ReverseCurveTime(curve);
                        changed = true;
                    }
                    if (GUILayout.Button("強度反転 (上下)", EditorStyles.miniButtonRight))
                    {
                        InvertCurveValue(curve);
                        changed = true;
                    }
                }
            }
            return changed;
        }

        /// <summary>
        /// ドラッグした矩形ボックス内にあるすべてのキーをまとめて選択します。
        /// </summary>
        private static void UpdateBoxSelection(Rect plotRect, Keyframe[] keys, CurveEditState state, bool additive)
        {
            if (!additive)
            {
                state.m_selectedIndices.Clear();
            }

            Rect selectionBox = GetNormalizedRect(state.m_boxStartPos, state.m_boxCurrentPos);
            for (int i = 0; i < keys.Length; ++i)
            {
                Vector2 keyScreenPos = ConvertNormalizedToScreen(plotRect, keys[i].time, keys[i].value);
                if (selectionBox.Contains(keyScreenPos) && !state.m_selectedIndices.Contains(i))
                {
                    state.m_selectedIndices.Add(i);
                }
            }

            state.m_primaryKeyIndex = state.m_selectedIndices.Count > 0
                ? state.m_selectedIndices[state.m_selectedIndices.Count - 1]
                : -1;
        }

        /// <summary>
        /// 2点から左上を起点とする正規化Rectを生成します。
        /// </summary>
        private static Rect GetNormalizedRect(Vector2 a, Vector2 b)
        {
            float xMin = Mathf.Min(a.x, b.x);
            float yMin = Mathf.Min(a.y, b.y);
            float width = Mathf.Abs(a.x - b.x);
            float height = Mathf.Abs(a.y - b.y);
            return new Rect(xMin, yMin, width, height);
        }

        /// <summary>
        /// 代表選択キーの接線ハンドルにマウスがヒットしているか判定します。
        /// </summary>
        /// <returns>
        /// true：左または右の接線ハンドルにヒットしました。
        /// false：接線ハンドルにはヒットしていません。
        /// </returns>
        private static bool TryHitTangentHandle(
            Rect plotRect,
            Keyframe[] keys,
            int primaryIndex,
            Vector2 mousePos,
            out DragMode dragMode)
        {
            dragMode = DragMode.DRAG_NONE;
            if (primaryIndex < 0 || primaryIndex >= keys.Length)
            {
                return false;
            }

            Keyframe selKey = keys[primaryIndex];
            Vector2 keyScreenPos = ConvertNormalizedToScreen(plotRect, selKey.time, selKey.value);

            if (primaryIndex > 0 && !float.IsInfinity(selKey.inTangent))
            {
                Vector2 leftHandle = GetTangentHandlePosition(plotRect, keyScreenPos, selKey.inTangent, true);
                if (Vector2.Distance(mousePos, leftHandle) <= HANDLE_HIT_RADIUS)
                {
                    dragMode = DragMode.DRAG_LEFT_TANGENT;
                    return true;
                }
            }

            if (primaryIndex < keys.Length - 1 && !float.IsInfinity(selKey.outTangent))
            {
                Vector2 rightHandle = GetTangentHandlePosition(plotRect, keyScreenPos, selKey.outTangent, false);
                if (Vector2.Distance(mousePos, rightHandle) <= HANDLE_HIT_RADIUS)
                {
                    dragMode = DragMode.DRAG_RIGHT_TANGENT;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 選択中の全キーを指定フレーム数だけ左右にシフトします。
        /// </summary>
        private static void ShiftSelectedKeysByFrame(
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
            float minAllowedTime = firstSel > 0 ? keys[firstSel - 1].time + 0.001f : 0f;
            float maxAllowedTime = lastSel < keys.Length - 1 ? keys[lastSel + 1].time - 0.001f : 1f;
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
        private static void RemoveSelectedKeys(AnimationCurve curve, CurveEditState state)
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
        private static void SetSelectedKeysTangentPreset(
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
                AnimationUtility.SetKeyBroken(curve, index, flatZeroSlope);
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

        /// <summary>単一キーのみを選択状態にします。</summary>
        private static void SelectSingleKey(CurveEditState state, int keyIndex)
        {
            state.m_selectedIndices.Clear();
            if (keyIndex >= 0)
            {
                state.m_selectedIndices.Add(keyIndex);
            }
            state.m_primaryKeyIndex = keyIndex;
        }

        /// <summary>指定したキーの選択状態をトグル（追加または解除）します。</summary>
        private static void ToggleKeySelection(CurveEditState state, int keyIndex)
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
        private static void SelectAllKeys(CurveEditState state, int keyCount)
        {
            state.m_selectedIndices.Clear();
            for (int i = 0; i < keyCount; ++i)
            {
                state.m_selectedIndices.Add(i);
            }
            state.m_primaryKeyIndex = keyCount > 0 ? 0 : -1;
        }

        /// <summary>キー選択をすべて解除します。</summary>
        private static void ClearSelection(CurveEditState state)
        {
            state.m_selectedIndices.Clear();
            state.m_primaryKeyIndex = -1;
        }

        /// <summary>範囲外のインデックスを選択リストから除外します。</summary>
        private static void SanitizeSelection(CurveEditState state, int keyCount)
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

        /// <summary>
        /// マウスX座標からTimelineの再生ヘッドを双方向スクラブします。
        /// </summary>
        private static void ScrubTimelineFromMouse(
            Rect plotRect,
            float mouseX,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd,
            bool snapToFrame)
        {
            float localNorm = Mathf.Clamp01(Mathf.InverseLerp(plotRect.xMin, plotRect.xMax, mouseX));
            float cycleProgress = Mathf.Lerp(windowStart, windowEnd, localNorm);
            ControllerRumbleTimelineSync.SeekTimelineToProgress(syncContext, cycleProgress, snapToFrame);
        }

        /// <summary>
        /// 指定した正規化時刻に既存キーがあれば更新し、なければ新規キーを挿入します。
        /// </summary>
        private static int InsertOrMoveKey(AnimationCurve curve, float time, float value)
        {
            time = Mathf.Clamp01(time);
            value = Mathf.Clamp01(value);
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; ++i)
            {
                if (Mathf.Abs(keys[i].time - time) < 0.002f)
                {
                    Keyframe existing = keys[i];
                    existing.time = time;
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
        private static float ClampKeyTimeBetweenNeighbors(AnimationCurve curve, int keyIndex, float targetTime)
        {
            float minTime = keyIndex > 0 ? curve[keyIndex - 1].time + 0.001f : 0f;
            float maxTime = keyIndex < curve.length - 1 ? curve[keyIndex + 1].time - 0.001f : 1f;
            if (minTime > maxTime)
            {
                return curve[keyIndex].time;
            }
            return Mathf.Clamp(targetTime, minTime, maxTime);
        }

        /// <summary>
        /// カーブの全キーを指定したキー配列で置き換えます。
        /// </summary>
        private static void ReplaceCurveKeys(AnimationCurve curve, params Keyframe[] newKeys)
        {
            curve.keys = newKeys;
            for (int i = 0; i < curve.length; ++i)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
        }

        /// <summary>
        /// カーブの時間軸（左右）を反転します。
        /// </summary>
        private static void ReverseCurveTime(AnimationCurve curve)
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

        /// <summary>
        /// カーブの強度軸（上下）を反転します。
        /// </summary>
        private static void InvertCurveValue(AnimationCurve curve)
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

        /// <summary>
        /// マウス座標の近くにあるキーのインデックスを検索します。
        /// </summary>
        private static int FindHoveredKeyIndex(Rect plotRect, Keyframe[] keys, Vector2 mousePos)
        {
            int bestIndex = -1;
            float bestDist = KEY_HIT_RADIUS;
            for (int i = 0; i < keys.Length; ++i)
            {
                Vector2 keyPos = ConvertNormalizedToScreen(plotRect, keys[i].time, keys[i].value);
                float dist = Vector2.Distance(mousePos, keyPos);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    bestIndex = i;
                }
            }
            return bestIndex;
        }

        /// <summary>
        /// 正規化座標（0～1）をプロット領域内のスクリーン座標へ変換します。
        /// </summary>
        private static Vector2 ConvertNormalizedToScreen(Rect plotRect, float time, float value)
        {
            return new Vector2(
                Mathf.Lerp(plotRect.xMin, plotRect.xMax, Mathf.Clamp01(time)),
                Mathf.Lerp(plotRect.yMax, plotRect.yMin, Mathf.Clamp01(value)));
        }

        /// <summary>
        /// プロット領域内のスクリーン座標を正規化座標（0～1）へ変換します。
        /// </summary>
        private static Vector2 ConvertScreenToNormalized(Rect plotRect, Vector2 screenPos)
        {
            return new Vector2(
                Mathf.Clamp01(Mathf.InverseLerp(plotRect.xMin, plotRect.xMax, screenPos.x)),
                Mathf.Clamp01(Mathf.InverseLerp(plotRect.yMax, plotRect.yMin, screenPos.y)));
        }

        /// <summary>
        /// キーの傾き（tangent）からスクリーン上の接線ハンドル描画位置を算出します。
        /// </summary>
        private static Vector2 GetTangentHandlePosition(Rect plotRect, Vector2 keyScreenPos, float tangent, bool isLeft)
        {
            Vector2 dir = new Vector2(plotRect.width, -tangent * plotRect.height).normalized;
            if (isLeft)
            {
                dir = -dir;
            }
            return keyScreenPos + (dir * HANDLE_LENGTH);
        }

        /// <summary>
        /// マウス位置からキーの接線傾き（tangent）を算出します。
        /// </summary>
        private static float CalculateTangentFromScreen(Rect plotRect, Vector2 keyScreenPos, Vector2 mousePos, bool isLeft)
        {
            Vector2 delta = mousePos - keyScreenPos;
            if (isLeft)
            {
                delta = -delta;
            }
            float dx = Mathf.Max(0.002f, delta.x / Mathf.Max(1f, plotRect.width));
            float dy = -delta.y / Mathf.Max(1f, plotRect.height);
            return Mathf.Clamp(dy / dx, -30f, 30f);
        }
    }
}
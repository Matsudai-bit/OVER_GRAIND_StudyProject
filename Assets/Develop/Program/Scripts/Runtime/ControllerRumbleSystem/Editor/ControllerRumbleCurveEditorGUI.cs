using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CurveEditState = ControllerRumbleSystem.Editor.ControllerRumbleCurveOperations.CurveEditState;
using DragMode = ControllerRumbleSystem.Editor.ControllerRumbleCurveOperations.DragMode;
using WaveStampType = ControllerRumbleSystem.Editor.ControllerRumbleCurveOperations.WaveStampType;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// Timeline同期、60fps目盛り、ズーム、コピペ、4点階段パルス波スタンプ、相対強度調整のGUI描画を提供します。
    /// </summary>
    internal static class ControllerRumbleCurveEditorGUI
    {
        // キャンバス全体の高さと内部マージン定数です。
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
        // カーブ曲線描画の基本サンプリング数です。
        private const int CURVE_SAMPLE_COUNT = 129;
        // 階段補間の垂直エッジを直角に描画するための微小時間オフセットです。
        private const float STEP_EDGE_EPSILON = 0.00001f;

        // プロパティパスごとのカーブ編集状態キャッシュです。
        private static readonly Dictionary<string, CurveEditState> m_states = new Dictionary<string, CurveEditState>();
        // カーブ描画時のサンプル時刻リストキャッシュです。
        private static readonly List<float> m_sampleTimes = new List<float>(256);
        // カーブ描画時の頂点リストキャッシュです。
        private static readonly List<Vector3> m_curvePointList = new List<Vector3>(256);
        // ショートカット操作の対象となる最後に操作されたカーブの状態キーです。
        private static string m_activeStateKey = string.Empty;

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
        /// Timeline同期・ズーム・コピペ・波形スタンプ機能付きのカスタムカーブエディタを描画します。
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
            if (string.IsNullOrEmpty(m_activeStateKey))
            {
                m_activeStateKey = stateKey;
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

            AnimationCurve curve = curveProp.animationCurveValue;
            if (curve == null || curve.length == 0)
            {
                curve = AnimationCurve.Linear(0f, 0f, 1f, 0f);
                curveProp.animationCurveValue = curve;
            }
            ControllerRumbleCurveOperations.SanitizeSelection(state, curve.length);

            EditorGUI.BeginChangeCheck();
            AnimationCurve fieldCurve = EditorGUILayout.CurveField(
                new GUIContent(label, "ホイールで拡大縮小 / 空白ドラッグで複数選択 / Ctrl+C,Vでキーのコピペ"),
                curve,
                curveColor,
                m_curveRange);
            if (EditorGUI.EndChangeCheck())
            {
                curve = fieldCurve;
                curveProp.animationCurveValue = curve;
            }

            bool curveChanged = DrawTopActionToolbar(curve, state, stateKey, syncContext, motorLocalProgress, totalWindowFrames);

            Rect canvasRect = EditorGUILayout.GetControlRect(false, CANVAS_HEIGHT);
            if (DrawInteractiveCanvas(
                canvasRect,
                curve,
                state,
                stateKey,
                curveColor,
                syncContext,
                windowStart,
                windowEnd,
                totalWindowFrames,
                startFrameOffset,
                isPlayheadInMotor,
                motorLocalProgress))
            {
                curveChanged = true;
            }

            DrawZoomAndScrollBar(state, totalWindowFrames, startFrameOffset, motorLocalProgress);

            if (HandleCurveKeyboardShortcuts(curve, state, stateKey, motorLocalProgress, totalWindowFrames))
            {
                curveChanged = true;
            }

            if (DrawPlayheadAndStampToolbar(curve, state, stateKey, syncContext, isPlayheadInMotor, motorLocalProgress, totalWindowFrames, startFrameOffset))
            {
                curveChanged = true;
            }

            if (DrawSelectedKeysInspector(curve, state, stateKey, totalWindowFrames, startFrameOffset, syncContext.FrameRate))
            {
                curveChanged = true;
            }

            if (DrawCurveShapePresetsBar(curve, state, stateKey))
            {
                curveChanged = true;
            }

            if (curveChanged)
            {
                curveProp.animationCurveValue = curve;
            }
        }

        /// <summary>
        /// エンベロープ設定の評価結果をカスタムカーブへキーとして焼き込みます。
        /// </summary>
        /// <param name="motorProfileInstance">評価元のモータープロファイル。</param>
        /// <param name="sampleKeyCount">生成するキーの数。</param>
        /// <returns>波形が焼き込まれたAnimationCurve。</returns>
        internal static AnimationCurve BakeEnvelopeToCurve(ControllerRumbleMotorProfile motorProfileInstance, int sampleKeyCount = 9)
        {
            return ControllerRumbleCurveOperations.BakeEnvelopeToCurve(motorProfileInstance, sampleKeyCount);
        }

        /// <summary>
        /// スナップ切替、全選択、選択キーのコピー＆ペーストボタンバーを描画します。
        /// </summary>
        /// <returns>
        /// true：ペースト操作によってカーブが変更されました。
        /// false：カーブの変更はありません。
        /// </returns>
        private static bool DrawTopActionToolbar(
            AnimationCurve curve,
            CurveEditState state,
            string stateKey,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float motorLocalProgress,
            float totalWindowFrames)
        {
            bool changed = false;
            using (new EditorGUILayout.HorizontalScope())
            {
                state.m_snapToFrame = GUILayout.Toggle(
                    state.m_snapToFrame,
                    new GUIContent($"1F吸着 ({syncContext.FrameRate:0}fps)", "キー移動やスタンプ挿入時に1フレーム単位へ吸着させます。"),
                    EditorStyles.miniButtonLeft);

                state.m_snapValue = GUILayout.Toggle(
                    state.m_snapValue,
                    new GUIContent("強度5%刻み", "キー移動時に縦軸の強度を0.05単位に吸着させます。"),
                    EditorStyles.miniButtonMid);

                if (GUILayout.Button(new GUIContent("全選択", "カーブ上のすべてのキーを選択します。"), EditorStyles.miniButtonMid))
                {
                    m_activeStateKey = stateKey;
                    ControllerRumbleCurveOperations.SelectAllKeys(state, curve.length);
                    GUI.FocusControl(null);
                }

                using (new EditorGUI.DisabledScope(state.m_selectedIndices.Count == 0))
                {
                    if (GUILayout.Button(new GUIContent("コピー", "選択中のキー（複数可）をコピーします (Ctrl+C)。"), EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.CopySelectedKeysToClipboard(curve, state);
                        GUI.FocusControl(null);
                    }
                }

                int clipCount = ControllerRumbleCurveOperations.ClipboardCount;
                using (new EditorGUI.DisabledScope(clipCount == 0))
                {
                    if (GUILayout.Button(new GUIContent($"ペースト({clipCount})", "コピーしたキーを現在の再生バー位置を起点に貼り付けます (Ctrl+V)。"), EditorStyles.miniButtonRight))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.PasteKeysFromClipboard(curve, state, motorLocalProgress, totalWindowFrames);
                        GUI.FocusControl(null);
                        changed = true;
                    }
                }
            }
            return changed;
        }

        /// <summary>
        /// 長いTimelineでも細かいフレーム編集ができるよう、水平ズーム＆表示範囲スクロールバーを描画します。
        /// </summary>
        private static void DrawZoomAndScrollBar(
            CurveEditState state,
            float totalWindowFrames,
            float startFrameOffset,
            float motorLocalProgress)
        {
            float viewSpan = Mathf.Max(ControllerRumbleCurveOperations.MIN_VIEW_SPAN, state.m_viewEnd - state.m_viewStart);
            float zoomFactor = 1f / viewSpan;
            float visibleStartF = startFrameOffset + (state.m_viewStart * totalWindowFrames);
            float visibleEndF = startFrameOffset + (state.m_viewEnd * totalWindowFrames);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    new GUIContent($"表示: {visibleStartF:0}～{visibleEndF:0}F ({zoomFactor:0.0}x)", "キャンバス上でマウスホイールを回すか、スライダーで拡大・スクロールできます。"),
                    EditorStyles.miniLabel,
                    GUILayout.Width(122f));

                float minView = state.m_viewStart;
                float maxView = state.m_viewEnd;
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.MinMaxSlider(ref minView, ref maxView, 0f, 1f);
                if (EditorGUI.EndChangeCheck())
                {
                    float minSpan = ControllerRumbleCurveOperations.MIN_VIEW_SPAN;
                    if (maxView - minView < minSpan)
                    {
                        float center = (minView + maxView) * 0.5f;
                        minView = Mathf.Clamp(center - (minSpan * 0.5f), 0f, 1f - minSpan);
                        maxView = minView + minSpan;
                    }
                    state.m_viewStart = Mathf.Clamp01(minView);
                    state.m_viewEnd = Mathf.Clamp(maxView, state.m_viewStart + minSpan, 1f);
                }

                if (GUILayout.Button(new GUIContent("+", "再生バー位置（または表示中央）を中心に拡大します。"), EditorStyles.miniButtonLeft, GUILayout.Width(22f)))
                {
                    float center = (motorLocalProgress >= state.m_viewStart && motorLocalProgress <= state.m_viewEnd)
                        ? motorLocalProgress
                        : (state.m_viewStart + state.m_viewEnd) * 0.5f;
                    ControllerRumbleCurveOperations.ApplyZoomAtPivot(state, center, 0.65f);
                }
                if (GUILayout.Button(new GUIContent("-", "表示範囲を縮小して広く表示します。"), EditorStyles.miniButtonMid, GUILayout.Width(22f)))
                {
                    float center = (state.m_viewStart + state.m_viewEnd) * 0.5f;
                    ControllerRumbleCurveOperations.ApplyZoomAtPivot(state, center, 1.5f);
                }
                if (GUILayout.Button(new GUIContent("全体", "ズームをリセットして周期全体（0～100%）を表示します。"), EditorStyles.miniButtonRight, GUILayout.Width(38f)))
                {
                    state.m_viewStart = 0f;
                    state.m_viewEnd = 1f;
                }
            }
        }

        /// <summary>
        /// キーボードの Delete（削除）、Ctrl+C（コピー）、Ctrl+V（ペースト）ショートカットを処理します。
        /// </summary>
        /// <returns>
        /// true：ショートカット操作によってカーブが変更されました。
        /// false：カーブの変更はありません。
        /// </returns>
        private static bool HandleCurveKeyboardShortcuts(
            AnimationCurve curve,
            CurveEditState state,
            string stateKey,
            float motorLocalProgress,
            float totalWindowFrames)
        {
            if (m_activeStateKey != stateKey || EditorGUIUtility.editingTextField)
            {
                return false;
            }

            Event ev = Event.current;
            if (ev.type == EventType.ValidateCommand || ev.type == EventType.ExecuteCommand)
            {
                if (ev.commandName == "Copy" && state.m_selectedIndices.Count > 0)
                {
                    if (ev.type == EventType.ExecuteCommand)
                    {
                        ControllerRumbleCurveOperations.CopySelectedKeysToClipboard(curve, state);
                    }
                    ev.Use();
                    return false;
                }
                if (ev.commandName == "Paste" && ControllerRumbleCurveOperations.ClipboardCount > 0)
                {
                    if (ev.type == EventType.ExecuteCommand)
                    {
                        ControllerRumbleCurveOperations.PasteKeysFromClipboard(curve, state, motorLocalProgress, totalWindowFrames);
                        ev.Use();
                        HandleUtility.Repaint();
                        return true;
                    }
                    ev.Use();
                    return false;
                }
            }

            if (ev.type != EventType.KeyDown)
            {
                return false;
            }

            bool isCtrlOrCmd = ev.control || ev.command;
            if (isCtrlOrCmd && ev.keyCode == KeyCode.C && state.m_selectedIndices.Count > 0)
            {
                ControllerRumbleCurveOperations.CopySelectedKeysToClipboard(curve, state);
                ev.Use();
                return false;
            }

            if (isCtrlOrCmd && ev.keyCode == KeyCode.V && ControllerRumbleCurveOperations.ClipboardCount > 0)
            {
                ControllerRumbleCurveOperations.PasteKeysFromClipboard(curve, state, motorLocalProgress, totalWindowFrames);
                ev.Use();
                HandleUtility.Repaint();
                return true;
            }

            if ((ev.keyCode == KeyCode.Delete || ev.keyCode == KeyCode.Backspace) &&
                state.m_selectedIndices.Count > 0 && curve.length > 1)
            {
                ControllerRumbleCurveOperations.RemoveSelectedKeys(curve, state);
                ev.Use();
                HandleUtility.Repaint();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Timeline再生バー位置への単一キー打刻と、インパクト・4点階段パルス波のワンボタン追加UIを描画します。
        /// </summary>
        /// <returns>
        /// true：キーまたは波形スタンプが追加されました。
        /// false：変更はありません。
        /// </returns>
        private static bool DrawPlayheadAndStampToolbar(
            AnimationCurve curve,
            CurveEditState state,
            string stateKey,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            bool isPlayheadInMotor,
            float motorLocalProgress,
            float totalWindowFrames,
            float startFrameOffset)
        {
            bool changed = false;
            float snappedLocalProgress = state.m_snapToFrame
                ? ControllerRumbleTimelineSync.SnapNormalizedToFrame(motorLocalProgress, totalWindowFrames)
                : Mathf.Clamp01(motorLocalProgress);
            float displayFrame = startFrameOffset + (snappedLocalProgress * totalWindowFrames);
            float currentCurveValue = Mathf.Clamp01(curve.Evaluate(snappedLocalProgress));
            bool canInsertAtBar = !syncContext.HasTimelineClip || (syncContext.IsPlayheadInsideClip && isPlayheadInMotor);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string barTitle = syncContext.HasTimelineClip
                    ? $"現在バー位置: {displayFrame:0.0}F / {startFrameOffset + totalWindowFrames:0.0}F (出力 {currentCurveValue:P0})"
                    : $"挿入起点フレーム: {displayFrame:0.0}F / {totalWindowFrames:0.0}F";
                EditorGUILayout.LabelField(barTitle, EditorStyles.miniBoldLabel);

                using (new EditorGUI.DisabledScope(!canInsertAtBar))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(new GUIContent("+現在値キー", "現在の再生バー位置にその時点の強度でキーを追加します。"), EditorStyles.miniButtonLeft))
                        {
                            m_activeStateKey = stateKey;
                            int idx = ControllerRumbleCurveOperations.InsertOrMoveKey(curve, snappedLocalProgress, currentCurveValue);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, idx);
                            changed = true;
                        }
                        if (GUILayout.Button(new GUIContent("最大 (1.0)", "現在の再生バー位置に強度100%のキーを打ちます。"), EditorStyles.miniButtonMid))
                        {
                            m_activeStateKey = stateKey;
                            int idx = ControllerRumbleCurveOperations.InsertOrMoveKey(curve, snappedLocalProgress, 1f);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, idx);
                            changed = true;
                        }
                        if (GUILayout.Button(new GUIContent("ゼロ (0.0)", "現在の再生バー位置に強度0%のキーを打ちます。"), EditorStyles.miniButtonRight))
                        {
                            m_activeStateKey = stateKey;
                            int idx = ControllerRumbleCurveOperations.InsertOrMoveKey(curve, snappedLocalProgress, 0f);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, idx);
                            changed = true;
                        }
                    }

                    EditorGUILayout.Space(2f);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(new GUIContent("長さ(F)", "追加する波形の長さ（フレーム数）です。"), EditorStyles.miniLabel, GUILayout.Width(42f));
                        state.m_stampLengthFrames = Mathf.Clamp(
                            EditorGUILayout.FloatField(state.m_stampLengthFrames, GUILayout.Width(38f)),
                            1f,
                            Mathf.Max(1f, totalWindowFrames));

                        GUILayout.Label(new GUIContent("強度", "追加する波形のピーク強度（0.05～1.0）です。"), EditorStyles.miniLabel, GUILayout.Width(28f));
                        state.m_stampStrength = Mathf.Clamp(
                            EditorGUILayout.FloatField(state.m_stampStrength, GUILayout.Width(38f)),
                            0.05f,
                            1f);

                        GUILayout.Label(new GUIContent("パルス数", "パルス波を追加する際の四角い波の個数（1～20）です。"), EditorStyles.miniLabel, GUILayout.Width(48f));
                        state.m_stampPulseCount = Mathf.Clamp(
                            EditorGUILayout.IntField(state.m_stampPulseCount, GUILayout.Width(28f)),
                            1,
                            20);
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(new GUIContent("+インパクト追加", "現在のバー位置から指定フレーム長で、鋭い立ち上がりと減衰を持つ衝撃波形を挿入します。"), EditorStyles.miniButtonLeft))
                        {
                            m_activeStateKey = stateKey;
                            ControllerRumbleCurveOperations.InsertWaveformStampAtTime(curve, state, snappedLocalProgress, totalWindowFrames, WaveStampType.STAMP_IMPACT);
                            changed = true;
                        }
                        if (GUILayout.Button(new GUIContent("+パルス波追加", "現在のバー位置から指定フレーム長で、4点(0,強度,強度,0)を階段補間した四角の波形を指定個数挿入します。"), EditorStyles.miniButtonMid))
                        {
                            m_activeStateKey = stateKey;
                            ControllerRumbleCurveOperations.InsertWaveformStampAtTime(curve, state, snappedLocalProgress, totalWindowFrames, WaveStampType.STAMP_PULSE);
                            changed = true;
                        }
                        if (GUILayout.Button(new GUIContent("+山型追加", "現在のバー位置から指定フレーム長で、滑らかに上がって下がる山型波形を挿入します。"), EditorStyles.miniButtonRight))
                        {
                            m_activeStateKey = stateKey;
                            ControllerRumbleCurveOperations.InsertWaveformStampAtTime(curve, state, snappedLocalProgress, totalWindowFrames, WaveStampType.STAMP_SWELL);
                            changed = true;
                        }
                    }
                }
            }
            return changed;
        }

        /// <summary>
        /// 選択中のキー（単一または複数まとめ選択）の編集・相対強度調整パネルを描画します。
        /// </summary>
        /// <returns>
        /// true：選択キーが編集または削除されました。
        /// false：変更はありません。
        /// </returns>
        private static bool DrawSelectedKeysInspector(
            AnimationCurve curve,
            CurveEditState state,
            string stateKey,
            float totalWindowFrames,
            float startFrameOffset,
            float frameRate)
        {
            ControllerRumbleCurveOperations.SanitizeSelection(state, curve.length);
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
                            m_activeStateKey = stateKey;
                            float targetLocalFrame = Mathf.Clamp(inputFrame - startFrameOffset, 0f, totalWindowFrames);
                            primaryKey.time = ControllerRumbleCurveOperations.ClampKeyTimeBetweenNeighbors(curve, primaryIdx, targetLocalFrame / totalWindowFrames);
                            primaryIdx = curve.MoveKey(primaryIdx, primaryKey);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, primaryIdx);
                            changed = true;
                        }
                    }

                    if (GUILayout.Button("-1F", EditorStyles.miniButtonLeft, GUILayout.Width(32f)))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ShiftSelectedKeysByFrame(curve, state, -1f, totalWindowFrames);
                        changed = true;
                    }
                    if (GUILayout.Button("+1F", EditorStyles.miniButtonRight, GUILayout.Width(32f)))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ShiftSelectedKeysByFrame(curve, state, 1f, totalWindowFrames);
                        changed = true;
                    }

                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(curve.length <= 1))
                    {
                        if (GUILayout.Button(new GUIContent("削除", "ショートカット: Deleteキーでも削除できます。"), EditorStyles.miniButton, GUILayout.Width(42f)))
                        {
                            m_activeStateKey = stateKey;
                            ControllerRumbleCurveOperations.RemoveSelectedKeys(curve, state);
                            return true;
                        }
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    string strengthLabel = selectedCount > 1 ? "相対強度" : "強度";
                    GUILayout.Label(
                        new GUIContent(strengthLabel, "複数キー選択時は、波形の形状（高低差）を保ったまま相対的に強度を上げ下げします。"),
                        EditorStyles.miniLabel,
                        GUILayout.Width(50f));

                    EditorGUI.BeginChangeCheck();
                    float newValue = EditorGUILayout.Slider(primaryKey.value, 0f, 1f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        m_activeStateKey = stateKey;
                        float delta = newValue - primaryKey.value;
                        ControllerRumbleCurveOperations.ApplyRelativeStrengthDelta(curve, state, delta);
                        changed = true;
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("相対増減", EditorStyles.miniLabel, GUILayout.Width(50f));
                    if (GUILayout.Button("-10%", EditorStyles.miniButtonLeft))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ApplyRelativeStrengthDelta(curve, state, -0.10f);
                        changed = true;
                    }
                    if (GUILayout.Button("-5%", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ApplyRelativeStrengthDelta(curve, state, -0.05f);
                        changed = true;
                    }
                    if (GUILayout.Button("+5%", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ApplyRelativeStrengthDelta(curve, state, 0.05f);
                        changed = true;
                    }
                    if (GUILayout.Button("+10%", EditorStyles.miniButtonRight))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ApplyRelativeStrengthDelta(curve, state, 0.10f);
                        changed = true;
                    }

                    if (selectedCount > 1)
                    {
                        if (GUILayout.Button(new GUIContent("揃える", "選択中のすべてのキーを代表キーと同じ強度に統一します。"), EditorStyles.miniButton, GUILayout.Width(48f)))
                        {
                            m_activeStateKey = stateKey;
                            ControllerRumbleCurveOperations.UniformSelectedKeysStrength(curve, state, primaryKey.value);
                            changed = true;
                        }
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("補間形状", EditorStyles.miniLabel, GUILayout.Width(50f));
                    if (GUILayout.Button("滑らか", EditorStyles.miniButtonLeft))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.ClampedAuto, false);
                        changed = true;
                    }
                    if (GUILayout.Button("直線", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.Linear, false);
                        changed = true;
                    }
                    if (GUILayout.Button("水平", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.Free, true);
                        changed = true;
                    }
                    if (GUILayout.Button("階段", EditorStyles.miniButtonRight))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.SetSelectedKeysTangentPreset(curve, state, AnimationUtility.TangentMode.Constant, false);
                        changed = true;
                    }
                }
            }
            return changed;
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
            string stateKey,
            Color curveColor,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd,
            float totalWindowFrames,
            float startFrameOffset,
            bool isPlayheadInMotor,
            float motorLocalProgress)
        {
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
                plotRect,
                curve,
                state,
                stateKey,
                syncContext,
                windowStart,
                windowEnd,
                totalWindowFrames);

            if (Event.current.type == EventType.Repaint)
            {
                DrawCanvasBackgroundAndGrid(canvasRect, rulerRect, plotRect, state, totalWindowFrames, startFrameOffset, syncContext.FrameRate);
                DrawCurveLine(plotRect, curve, state, curveColor);
                DrawPlayheadLine(rulerRect, plotRect, state, syncContext, isPlayheadInMotor, motorLocalProgress, totalWindowFrames, startFrameOffset);
                DrawKeysAndTangents(plotRect, curve, state);
                DrawBoxSelectionMarquee(state);
            }

            return changed;
        }

        /// <summary>
        /// 背景、ズーム範囲に応じた60fpsフレーム目盛りルーラー、グリッド線を描画します。
        /// </summary>
        private static void DrawCanvasBackgroundAndGrid(
            Rect canvasRect,
            Rect rulerRect,
            Rect plotRect,
            CurveEditState state,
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

            float viewSpan = Mathf.Max(ControllerRumbleCurveOperations.MIN_VIEW_SPAN, state.m_viewEnd - state.m_viewStart);
            float visibleFrameCount = Mathf.Max(1f, totalWindowFrames * viewSpan);
            int majorFrameStep = CalculateMajorFrameStep(Mathf.RoundToInt(visibleFrameCount));

            int firstFrame = Mathf.Max(0, Mathf.FloorToInt(state.m_viewStart * totalWindowFrames));
            int lastFrame = Mathf.CeilToInt(state.m_viewEnd * totalWindowFrames);
            float pixelsPerFrame = plotRect.width / visibleFrameCount;

            if (pixelsPerFrame >= 4.5f)
            {
                for (int f = firstFrame; f <= lastFrame; ++f)
                {
                    if (f % majorFrameStep == 0)
                    {
                        continue;
                    }
                    float normT = f / totalWindowFrames;
                    if (normT < state.m_viewStart - 0.0001f || normT > state.m_viewEnd + 0.0001f)
                    {
                        continue;
                    }
                    float x = ConvertTimeToScreenX(plotRect, normT, state);
                    EditorGUI.DrawRect(new Rect(x, plotRect.yMin, 1f, plotRect.height), m_subFrameGridColor);
                    EditorGUI.DrawRect(new Rect(x, rulerRect.yMax - 4f, 1f, 4f), m_majorGridColor);
                }
            }

            int firstMajor = (firstFrame / majorFrameStep) * majorFrameStep;
            for (int f = firstMajor; f <= lastFrame; f += majorFrameStep)
            {
                float normT = f / totalWindowFrames;
                if (normT < state.m_viewStart - 0.0001f || normT > state.m_viewEnd + 0.0001f)
                {
                    continue;
                }
                float x = ConvertTimeToScreenX(plotRect, normT, state);
                EditorGUI.DrawRect(new Rect(x, plotRect.yMin, 1f, plotRect.height), m_majorGridColor);
                EditorGUI.DrawRect(new Rect(x, rulerRect.yMax - 8f, 1f, 8f), Color.gray);

                float displayFrame = startFrameOffset + f;
                float labelX = Mathf.Clamp(x - 10f, rulerRect.xMin, rulerRect.xMax - 26f);
                GUI.Label(new Rect(labelX, rulerRect.y + 1f, 36f, 14f), $"{displayFrame:0}F", EditorStyles.miniLabel);
            }

            EditorGUI.DrawRect(new Rect(plotRect.xMin, plotRect.yMin, 1f, plotRect.height), m_majorGridColor);
            EditorGUI.DrawRect(new Rect(plotRect.xMax, plotRect.yMin, 1f, plotRect.height), m_majorGridColor);
            GUI.Label(new Rect(canvasRect.x + 2f, rulerRect.y + 1f, LEFT_AXIS_WIDTH + 6f, 14f), $"{frameRate:0}fps", EditorStyles.miniLabel);
            GUI.contentColor = oldContentColor;
        }

        /// <summary>
        /// 現在表示中のフレーム数から見やすい主要フレーム目盛り間隔を算出します。
        /// </summary>
        private static int CalculateMajorFrameStep(int visibleFrames)
        {
            if (visibleFrames <= 10) return 1;
            if (visibleFrames <= 20) return 2;
            if (visibleFrames <= 45) return 5;
            if (visibleFrames <= 90) return 10;
            if (visibleFrames <= 180) return 15;
            if (visibleFrames <= 360) return 30;
            return 60;
        }

        /// <summary>
        /// 階段補間（Constant）の垂直エッジも含め、表示範囲内のAnimationCurve波形を直角に描画します。
        /// </summary>
        private static void DrawCurveLine(Rect plotRect, AnimationCurve curve, CurveEditState state, Color curveColor)
        {
            m_sampleTimes.Clear();
            for (int i = 0; i < CURVE_SAMPLE_COUNT; ++i)
            {
                float viewRatio = i / (float)(CURVE_SAMPLE_COUNT - 1);
                m_sampleTimes.Add(Mathf.Lerp(state.m_viewStart, state.m_viewEnd, viewRatio));
            }

            // 階段補間による四角い波形の垂直立ち上がり・立ち下がりが直角に描画されるよう、キー直前・直後の時刻を追加します。
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; ++i)
            {
                float kt = keys[i].time;
                if (kt >= state.m_viewStart && kt <= state.m_viewEnd)
                {
                    if (kt - STEP_EDGE_EPSILON >= state.m_viewStart)
                    {
                        m_sampleTimes.Add(kt - STEP_EDGE_EPSILON);
                    }
                    m_sampleTimes.Add(kt);
                    if (kt + STEP_EDGE_EPSILON <= state.m_viewEnd)
                    {
                        m_sampleTimes.Add(kt + STEP_EDGE_EPSILON);
                    }
                }
            }

            m_sampleTimes.Sort();
            m_curvePointList.Clear();

            for (int i = 0; i < m_sampleTimes.Count; ++i)
            {
                float t = m_sampleTimes[i];
                float v = Mathf.Clamp01(curve.Evaluate(t));
                float x = ConvertTimeToScreenX(plotRect, t, state);
                float y = Mathf.Lerp(plotRect.yMax, plotRect.yMin, v);
                m_curvePointList.Add(new Vector3(x, y, 0f));
            }

            Handles.BeginGUI();
            Color prevColor = Handles.color;
            Handles.color = curveColor;
            Handles.DrawAAPolyLine(2.2f, m_curvePointList.ToArray());
            Handles.color = prevColor;
            Handles.EndGUI();
        }

        /// <summary>
        /// Timelineと同期した再生バー（プレイヘッド）と現在フレームバッジを描画します。
        /// </summary>
        private static void DrawPlayheadLine(
            Rect rulerRect,
            Rect plotRect,
            CurveEditState state,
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
            float currentFrame = startFrameOffset + (clampedProgress * totalWindowFrames);

            if (clampedProgress < state.m_viewStart || clampedProgress > state.m_viewEnd)
            {
                bool isLeft = clampedProgress < state.m_viewStart;
                Rect outBadge = new Rect(isLeft ? rulerRect.xMin : rulerRect.xMax - 44f, rulerRect.yMin + 1f, 44f, 13f);
                EditorGUI.DrawRect(outBadge, new Color(0.08f, 0.28f, 0.35f, 0.75f));
                Color oldCol = GUI.contentColor;
                GUI.contentColor = m_playheadColor;
                GUI.Label(outBadge, isLeft ? $"<{currentFrame:0}F" : $"{currentFrame:0}F>", EditorStyles.miniLabel);
                GUI.contentColor = oldCol;
                return;
            }

            float playheadX = ConvertTimeToScreenX(plotRect, clampedProgress, state);
            Color lineColor = (syncContext.IsPlayheadInsideClip && isPlayheadInMotor)
                ? m_playheadColor
                : new Color(m_playheadColor.r, m_playheadColor.g, m_playheadColor.b, 0.35f);

            EditorGUI.DrawRect(new Rect(playheadX - 1f, rulerRect.yMin, 2f, (plotRect.yMax - rulerRect.yMin) + 4f), lineColor);

            Rect headBadge = new Rect(Mathf.Clamp(playheadX - 18f, rulerRect.xMin, rulerRect.xMax - 36f), rulerRect.yMin + 1f, 36f, 13f);
            EditorGUI.DrawRect(headBadge, new Color(0.08f, 0.28f, 0.35f, 0.92f));

            Color prevContent = GUI.contentColor;
            GUI.contentColor = m_playheadColor;
            GUI.Label(headBadge, $"{currentFrame:0.0}F", EditorStyles.miniLabel);
            GUI.contentColor = prevContent;
        }

        /// <summary>
        /// 表示範囲内にあるキーポイントと、代表選択キーの左右接線ハンドルを描画します。
        /// </summary>
        private static void DrawKeysAndTangents(Rect plotRect, AnimationCurve curve, CurveEditState state)
        {
            Keyframe[] keys = curve.keys;
            float viewSpan = Mathf.Max(ControllerRumbleCurveOperations.MIN_VIEW_SPAN, state.m_viewEnd - state.m_viewStart);

            if (state.m_primaryKeyIndex >= 0 && state.m_primaryKeyIndex < keys.Length)
            {
                Keyframe primaryKey = keys[state.m_primaryKeyIndex];
                if (primaryKey.time >= state.m_viewStart - 0.001f && primaryKey.time <= state.m_viewEnd + 0.001f)
                {
                    Vector2 keyPos = ConvertNormalizedToScreen(plotRect, primaryKey.time, primaryKey.value, state);

                    Handles.BeginGUI();
                    Color prevColor = Handles.color;
                    Handles.color = m_tangentColor;

                    if (state.m_primaryKeyIndex > 0 && !float.IsInfinity(primaryKey.inTangent))
                    {
                        Vector2 leftHandle = GetTangentHandlePosition(plotRect, keyPos, primaryKey.inTangent * viewSpan, true);
                        Handles.DrawLine(keyPos, leftHandle);
                        EditorGUI.DrawRect(new Rect(leftHandle.x - (HANDLE_DRAW_SIZE * 0.5f), leftHandle.y - (HANDLE_DRAW_SIZE * 0.5f), HANDLE_DRAW_SIZE, HANDLE_DRAW_SIZE), m_tangentColor);
                    }

                    if (state.m_primaryKeyIndex < keys.Length - 1 && !float.IsInfinity(primaryKey.outTangent))
                    {
                        Vector2 rightHandle = GetTangentHandlePosition(plotRect, keyPos, primaryKey.outTangent * viewSpan, false);
                        Handles.DrawLine(keyPos, rightHandle);
                        EditorGUI.DrawRect(new Rect(rightHandle.x - (HANDLE_DRAW_SIZE * 0.5f), rightHandle.y - (HANDLE_DRAW_SIZE * 0.5f), HANDLE_DRAW_SIZE, HANDLE_DRAW_SIZE), m_tangentColor);
                    }

                    Handles.color = prevColor;
                    Handles.EndGUI();
                }
            }

            for (int i = 0; i < keys.Length; ++i)
            {
                if (keys[i].time < state.m_viewStart - 0.001f || keys[i].time > state.m_viewEnd + 0.001f)
                {
                    continue;
                }
                Vector2 pos = ConvertNormalizedToScreen(plotRect, keys[i].time, keys[i].value, state);
                bool isSelected = state.m_selectedIndices.Contains(i);
                float size = isSelected ? KEY_DRAW_SIZE + 2f : KEY_DRAW_SIZE;
                Color keyColor = isSelected ? m_keySelectedColor : m_keyNormalColor;

                EditorGUI.DrawRect(new Rect(pos.x - (size * 0.5f) - 1f, pos.y - (size * 0.5f) - 1f, size + 2f, size + 2f), Color.black);
                EditorGUI.DrawRect(new Rect(pos.x - (size * 0.5f), pos.y - (size * 0.5f), size, size), keyColor);
            }
        }

        /// <summary>
        /// ドラッグによる矩形まとめ選択の半透明枠を描画します。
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
        /// キャンバス内のマウス操作（ホイール拡縮、中ボタンスクロール、端のポイント選択、まとめ選択、移動）を処理します。
        /// </summary>
        /// <returns>
        /// true：マウス操作によってカーブが変更されました。
        /// false：カーブの変更はありません。
        /// </returns>
        private static bool HandleCanvasMouseInput(
            Rect canvasRect,
            Rect plotRect,
            AnimationCurve curve,
            CurveEditState state,
            string stateKey,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd,
            float totalWindowFrames)
        {
            Event ev = Event.current;
            Vector2 mousePos = ev.mousePosition;
            Keyframe[] keys = curve.keys;
            bool changed = false;

            Rect expandedPlotRect = new Rect(
                plotRect.xMin - KEY_HIT_RADIUS,
                plotRect.yMin - KEY_HIT_RADIUS,
                plotRect.width + (KEY_HIT_RADIUS * 2f),
                plotRect.height + (KEY_HIT_RADIUS * 2f));

            if (ev.type == EventType.ScrollWheel && canvasRect.Contains(mousePos))
            {
                m_activeStateKey = stateKey;
                Vector2 mouseNorm = ConvertScreenToNormalized(plotRect, mousePos, state);
                float zoomMultiplier = ev.delta.y > 0f ? 1.18f : 0.84f;
                ControllerRumbleCurveOperations.ApplyZoomAtPivot(state, mouseNorm.x, zoomMultiplier);
                ev.Use();
                return false;
            }

            switch (ev.type)
            {
                case EventType.MouseDown:
                    if (!canvasRect.Contains(mousePos))
                    {
                        break;
                    }

                    m_activeStateKey = stateKey;
                    GUI.FocusControl(null);
                    GUIUtility.keyboardControl = 0;

                    if (ev.button == 2 || (ev.button == 0 && ev.alt))
                    {
                        state.m_dragMode = DragMode.DRAG_VIEW_PAN;
                        state.m_panStartMouseX = mousePos.x;
                        state.m_panStartViewMin = state.m_viewStart;
                        state.m_panStartViewMax = state.m_viewEnd;
                        ev.Use();
                        break;
                    }

                    if (ev.button == 0 && expandedPlotRect.Contains(mousePos))
                    {
                        if (TryHitTangentHandle(plotRect, keys, state, mousePos, out DragMode tangentDragMode))
                        {
                            state.m_dragMode = tangentDragMode;
                            ev.Use();
                            break;
                        }

                        int hitKey = FindHoveredKeyIndex(plotRect, keys, state, mousePos);
                        if (hitKey >= 0)
                        {
                            if (ev.shift)
                            {
                                ControllerRumbleCurveOperations.ToggleKeySelection(state, hitKey);
                            }
                            else if (!state.m_selectedIndices.Contains(hitKey))
                            {
                                ControllerRumbleCurveOperations.SelectSingleKey(state, hitKey);
                            }
                            else
                            {
                                state.m_primaryKeyIndex = hitKey;
                            }

                            state.m_dragMode = DragMode.DRAG_KEY_MOVE;
                            state.m_dragStartNorm = ConvertScreenToNormalized(plotRect, mousePos, state);
                            state.m_dragStartKeys = curve.keys;
                            ev.Use();
                            break;
                        }
                    }

                    if (ev.button == 0 && mousePos.y <= canvasRect.yMin + RULER_HEIGHT)
                    {
                        state.m_dragMode = DragMode.DRAG_PLAYHEAD_SCRUB;
                        ScrubTimelineFromMouse(plotRect, mousePos.x, state, syncContext, windowStart, windowEnd, state.m_snapToFrame);
                        ev.Use();
                        break;
                    }

                    if (ev.button == 1 && expandedPlotRect.Contains(mousePos))
                    {
                        int hitRightKey = FindHoveredKeyIndex(plotRect, keys, state, mousePos);
                        if (hitRightKey >= 0 && keys.Length > 1)
                        {
                            curve.RemoveKey(hitRightKey);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, Mathf.Clamp(hitRightKey - 1, 0, curve.length - 1));
                            changed = true;
                        }
                        else
                        {
                            Vector2 norm = ConvertScreenToNormalized(plotRect, mousePos, state);
                            float newTime = state.m_snapToFrame
                                ? ControllerRumbleTimelineSync.SnapNormalizedToFrame(norm.x, totalWindowFrames)
                                : norm.x;
                            int addedIdx = ControllerRumbleCurveOperations.InsertOrMoveKey(curve, newTime, norm.y);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, addedIdx);
                            changed = true;
                        }
                        ev.Use();
                        break;
                    }

                    if (ev.button == 0)
                    {
                        if (ev.clickCount >= 2)
                        {
                            Vector2 norm = ConvertScreenToNormalized(plotRect, mousePos, state);
                            float newTime = state.m_snapToFrame
                                ? ControllerRumbleTimelineSync.SnapNormalizedToFrame(norm.x, totalWindowFrames)
                                : norm.x;
                            float newValue = state.m_snapValue ? Mathf.Round(norm.y * 20f) / 20f : norm.y;
                            int addedIdx = ControllerRumbleCurveOperations.InsertOrMoveKey(curve, newTime, newValue);
                            ControllerRumbleCurveOperations.SelectSingleKey(state, addedIdx);
                            state.m_dragMode = DragMode.DRAG_KEY_MOVE;
                            state.m_dragStartNorm = ConvertScreenToNormalized(plotRect, mousePos, state);
                            state.m_dragStartKeys = curve.keys;
                            changed = true;
                        }
                        else
                        {
                            if (!ev.shift)
                            {
                                ControllerRumbleCurveOperations.ClearSelection(state);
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

                    if (state.m_dragMode == DragMode.DRAG_VIEW_PAN)
                    {
                        float span = state.m_panStartViewMax - state.m_panStartViewMin;
                        float pixelDelta = mousePos.x - state.m_panStartMouseX;
                        float normDelta = -(pixelDelta / Mathf.Max(1f, plotRect.width)) * span;
                        float newMin = Mathf.Clamp(state.m_panStartViewMin + normDelta, 0f, 1f - span);
                        state.m_viewStart = newMin;
                        state.m_viewEnd = Mathf.Clamp01(newMin + span);
                        HandleUtility.Repaint();
                        ev.Use();
                        break;
                    }

                    if (state.m_dragMode == DragMode.DRAG_PLAYHEAD_SCRUB)
                    {
                        ScrubTimelineFromMouse(plotRect, mousePos.x, state, syncContext, windowStart, windowEnd, state.m_snapToFrame);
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
                        Vector2 currentNorm = ConvertScreenToNormalized(plotRect, mousePos, state);
                        if (ControllerRumbleCurveOperations.MoveSelectedKeysByDrag(curve, state, currentNorm, totalWindowFrames))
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
                            float viewSpan = Mathf.Max(ControllerRumbleCurveOperations.MIN_VIEW_SPAN, state.m_viewEnd - state.m_viewStart);
                            Keyframe tangentKey = curve[state.m_primaryKeyIndex];
                            Vector2 keyScreen = ConvertNormalizedToScreen(plotRect, tangentKey.time, tangentKey.value, state);
                            float visualSlope = CalculateTangentFromScreen(plotRect, keyScreen, mousePos, state.m_dragMode == DragMode.DRAG_LEFT_TANGENT);
                            float actualSlope = Mathf.Clamp(visualSlope / viewSpan, -60f, 60f);

                            AnimationUtility.SetKeyBroken(curve, state.m_primaryKeyIndex, true);
                            if (state.m_dragMode == DragMode.DRAG_LEFT_TANGENT)
                            {
                                AnimationUtility.SetKeyLeftTangentMode(curve, state.m_primaryKeyIndex, AnimationUtility.TangentMode.Free);
                                tangentKey = curve[state.m_primaryKeyIndex];
                                tangentKey.inTangent = actualSlope;
                            }
                            else
                            {
                                AnimationUtility.SetKeyRightTangentMode(curve, state.m_primaryKeyIndex, AnimationUtility.TangentMode.Free);
                                tangentKey = curve[state.m_primaryKeyIndex];
                                tangentKey.outTangent = actualSlope;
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
        /// カーブ形状プリセットと反転ボタンをコンパクトな折り返しグリッドで描画します。
        /// </summary>
        /// <returns>
        /// true：カーブ形状または反転が適用されました。
        /// false：変更はありません。
        /// </returns>
        private static bool DrawCurveShapePresetsBar(AnimationCurve curve, CurveEditState state, string stateKey)
        {
            bool changed = false;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                state.m_showShapePresets = EditorGUILayout.Foldout(state.m_showShapePresets, "カーブ全体形状プリセット・反転", true);
                if (!state.m_showShapePresets)
                {
                    return false;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("ゼロ (0→0)", EditorStyles.miniButtonLeft))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ReplaceCurveKeys(curve, new Keyframe(0f, 0f), new Keyframe(1f, 0f));
                        ControllerRumbleCurveOperations.SelectSingleKey(state, 0);
                        changed = true;
                    }
                    if (GUILayout.Button("減衰 (1→0)", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ReplaceCurveKeys(curve, new Keyframe(0f, 1f, 0f, -2f), new Keyframe(1f, 0f, 0f, 0f));
                        ControllerRumbleCurveOperations.SelectSingleKey(state, 0);
                        changed = true;
                    }
                    if (GUILayout.Button("上昇 (0→1)", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ReplaceCurveKeys(curve, new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 0f));
                        ControllerRumbleCurveOperations.SelectSingleKey(state, 1);
                        changed = true;
                    }
                    if (GUILayout.Button("山型 (0→1→0)", EditorStyles.miniButtonRight))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ReplaceCurveKeys(curve, new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
                        ControllerRumbleCurveOperations.SelectSingleKey(state, 1);
                        changed = true;
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("一定 (1.0)", EditorStyles.miniButtonLeft))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ReplaceCurveKeys(curve, new Keyframe(0f, 1f), new Keyframe(1f, 1f));
                        ControllerRumbleCurveOperations.SelectSingleKey(state, 0);
                        changed = true;
                    }
                    if (GUILayout.Button("時間反転 (左右)", EditorStyles.miniButtonMid))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.ReverseCurveTime(curve);
                        changed = true;
                    }
                    if (GUILayout.Button("強度反転 (上下)", EditorStyles.miniButtonRight))
                    {
                        m_activeStateKey = stateKey;
                        ControllerRumbleCurveOperations.InvertCurveValue(curve);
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
                if (keys[i].time < state.m_viewStart - 0.001f || keys[i].time > state.m_viewEnd + 0.001f)
                {
                    continue;
                }
                Vector2 keyScreenPos = ConvertNormalizedToScreen(plotRect, keys[i].time, keys[i].value, state);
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
            return new Rect(
                Mathf.Min(a.x, b.x),
                Mathf.Min(a.y, b.y),
                Mathf.Abs(a.x - b.x),
                Mathf.Abs(a.y - b.y));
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
            CurveEditState state,
            Vector2 mousePos,
            out DragMode dragMode)
        {
            dragMode = DragMode.DRAG_NONE;
            int primaryIndex = state.m_primaryKeyIndex;
            if (primaryIndex < 0 || primaryIndex >= keys.Length)
            {
                return false;
            }

            Keyframe selKey = keys[primaryIndex];
            if (selKey.time < state.m_viewStart - 0.001f || selKey.time > state.m_viewEnd + 0.001f)
            {
                return false;
            }

            float viewSpan = Mathf.Max(ControllerRumbleCurveOperations.MIN_VIEW_SPAN, state.m_viewEnd - state.m_viewStart);
            Vector2 keyScreenPos = ConvertNormalizedToScreen(plotRect, selKey.time, selKey.value, state);

            if (primaryIndex > 0 && !float.IsInfinity(selKey.inTangent))
            {
                Vector2 leftHandle = GetTangentHandlePosition(plotRect, keyScreenPos, selKey.inTangent * viewSpan, true);
                if (Vector2.Distance(mousePos, leftHandle) <= HANDLE_HIT_RADIUS)
                {
                    dragMode = DragMode.DRAG_LEFT_TANGENT;
                    return true;
                }
            }

            if (primaryIndex < keys.Length - 1 && !float.IsInfinity(selKey.outTangent))
            {
                Vector2 rightHandle = GetTangentHandlePosition(plotRect, keyScreenPos, selKey.outTangent * viewSpan, false);
                if (Vector2.Distance(mousePos, rightHandle) <= HANDLE_HIT_RADIUS)
                {
                    dragMode = DragMode.DRAG_RIGHT_TANGENT;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// マウスX座標からズーム範囲を考慮してTimelineの再生ヘッドを双方向スクラブします。
        /// </summary>
        private static void ScrubTimelineFromMouse(
            Rect plotRect,
            float mouseX,
            CurveEditState state,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd,
            bool snapToFrame)
        {
            float viewRatio = Mathf.Clamp01(Mathf.InverseLerp(plotRect.xMin, plotRect.xMax, mouseX));
            float localNorm = Mathf.Clamp01(Mathf.Lerp(state.m_viewStart, state.m_viewEnd, viewRatio));
            float cycleProgress = Mathf.Lerp(windowStart, windowEnd, localNorm);
            ControllerRumbleTimelineSync.SeekTimelineToProgress(syncContext, cycleProgress, snapToFrame);
        }

        /// <summary>
        /// マウス座標の近くにある表示範囲内のキーインデックスを検索します。
        /// </summary>
        private static int FindHoveredKeyIndex(Rect plotRect, Keyframe[] keys, CurveEditState state, Vector2 mousePos)
        {
            int bestIndex = -1;
            float bestDist = KEY_HIT_RADIUS;
            for (int i = 0; i < keys.Length; ++i)
            {
                if (keys[i].time < state.m_viewStart - 0.001f || keys[i].time > state.m_viewEnd + 0.001f)
                {
                    continue;
                }
                Vector2 keyPos = ConvertNormalizedToScreen(plotRect, keys[i].time, keys[i].value, state);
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
        /// 正規化時間（0～1）を現在のズーム範囲に基づいてスクリーンX座標へ変換します。
        /// </summary>
        private static float ConvertTimeToScreenX(Rect plotRect, float normalizedTime, CurveEditState state)
        {
            float viewRatio = Mathf.InverseLerp(state.m_viewStart, state.m_viewEnd, normalizedTime);
            return Mathf.Lerp(plotRect.xMin, plotRect.xMax, viewRatio);
        }

        /// <summary>
        /// 正規化座標（0～1）を現在のズーム範囲を考慮してプロット領域内のスクリーン座標へ変換します。
        /// </summary>
        private static Vector2 ConvertNormalizedToScreen(Rect plotRect, float time, float value, CurveEditState state)
        {
            return new Vector2(
                ConvertTimeToScreenX(plotRect, time, state),
                Mathf.Lerp(plotRect.yMax, plotRect.yMin, Mathf.Clamp01(value)));
        }

        /// <summary>
        /// プロット領域内のスクリーン座標を現在のズーム範囲を考慮して正規化座標（0～1）へ変換します。
        /// </summary>
        private static Vector2 ConvertScreenToNormalized(Rect plotRect, Vector2 screenPos, CurveEditState state)
        {
            float viewRatio = Mathf.Clamp01(Mathf.InverseLerp(plotRect.xMin, plotRect.xMax, screenPos.x));
            float normalizedTime = Mathf.Clamp01(Mathf.Lerp(state.m_viewStart, state.m_viewEnd, viewRatio));
            float normalizedValue = Mathf.Clamp01(Mathf.InverseLerp(plotRect.yMax, plotRect.yMin, screenPos.y));
            return new Vector2(normalizedTime, normalizedValue);
        }

        /// <summary>
        /// キーの傾き（tangent）からスクリーン上の接線ハンドル描画位置を算出します。
        /// </summary>
        private static Vector2 GetTangentHandlePosition(Rect plotRect, Vector2 keyScreenPos, float visualTangent, bool isLeft)
        {
            Vector2 dir = new Vector2(plotRect.width, -visualTangent * plotRect.height).normalized;
            if (isLeft)
            {
                dir = -dir;
            }
            return keyScreenPos + (dir * HANDLE_LENGTH);
        }

        /// <summary>
        /// マウス位置からキーの表示上の接線傾きを算出します。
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
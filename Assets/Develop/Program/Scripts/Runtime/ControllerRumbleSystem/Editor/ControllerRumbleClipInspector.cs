using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// Timeline振動クリップの個別設定、周期フレーム自動同期、ショートカット再生操作、テスト機能を提供します。
    /// </summary>
    [CustomEditor(typeof(ControllerRumbleClip))]
    public sealed class ControllerRumbleClipInspector : UnityEditor.Editor
    {
        // 基準周期の最小値（秒）です。
        private const float MIN_DURATION = 0.001f;

        // Timeline再生ヘッドの変化を検知してInspectorを再描画するための前回時刻キャッシュです。
        private double m_lastSyncedDirectorTime = -1.0;
        // Timeline上のクリップ長の変化を検知するための前回クリップ長キャッシュです。
        private double m_lastSyncedClipDuration = -1.0;

        /// <summary>
        /// Inspector有効化時にTimeline監視イベントを登録します。
        /// </summary>
        private void OnEnable()
        {
            EditorApplication.update += UpdateTimelinePlayheadSync;
        }

        /// <summary>
        /// Inspector非表示時にテスト振動停止とイベント解除を行います。
        /// </summary>
        private void OnDisable()
        {
            EditorApplication.update -= UpdateTimelinePlayheadSync;
            ControllerRumblePreview.Stop(this);
        }

        /// <summary>
        /// Timeline側で再生ヘッドやクリップ長が変化した際にInspectorを即座に再描画します。
        /// </summary>
        private void UpdateTimelinePlayheadSync()
        {
            ControllerRumbleClip clip = target as ControllerRumbleClip;
            if (clip == null)
            {
                return;
            }

            ControllerRumbleTimelineSync.SyncContext context = ControllerRumbleTimelineSync.GetContext(clip);
            bool needRepaint = false;

            if (context.Director != null && System.Math.Abs(context.Director.time - m_lastSyncedDirectorTime) > 0.0001)
            {
                m_lastSyncedDirectorTime = context.Director.time;
                needRepaint = true;
            }

            if (context.HasTimelineClip && System.Math.Abs(context.ClipDuration - m_lastSyncedClipDuration) > 0.0001)
            {
                m_lastSyncedClipDuration = context.ClipDuration;
                needRepaint = true;
            }

            if (needRepaint)
            {
                Repaint();
            }
        }

        /// <summary>
        /// クリップのInspector UIを描画し、キーボードショートカットを処理します。
        /// </summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ControllerRumbleClip clip = (ControllerRumbleClip)target;
            ControllerRumbleTimelineSync.SyncContext syncContext = ControllerRumbleTimelineSync.GetContext(clip);
            bool isLoopPreview = clip.TimeMode == ControllerRumbleClipTimeMode.REPEAT_BY_DURATION && !clip.AutoSyncDurationWithClip;

            SerializedProperty presetProp = serializedObject.FindProperty("m_preset");
            SerializedProperty durationProp = serializedObject.FindProperty("m_duration");
            SerializedProperty autoSyncProp = serializedObject.FindProperty("m_autoSyncDurationWithClip");
            SerializedProperty patternProp = serializedObject.FindProperty("m_pattern");
            SerializedProperty timeModeProp = serializedObject.FindProperty("m_timeMode");
            SerializedProperty strengthProp = serializedObject.FindProperty("m_strengthMultiplier");
            SerializedProperty spatialProp = serializedObject.FindProperty("m_useDistanceAttenuation");
            SerializedProperty followTargetProp = serializedObject.FindProperty("m_followTarget");

            // 自動調整が有効な場合は、Timeline上で配置されているクリップ長に基準周期を自動一致させます。
            if (presetProp.objectReferenceValue == null && autoSyncProp != null && autoSyncProp.boolValue && syncContext.HasTimelineClip)
            {
                float timelineDuration = Mathf.Max(MIN_DURATION, (float)syncContext.ClipDuration);
                if (Mathf.Abs(durationProp.floatValue - timelineDuration) > 0.0005f)
                {
                    durationProp.floatValue = timelineDuration;
                }
            }

            DrawTimelineSyncStatusBox(syncContext);
            DrawPresetSection(presetProp, durationProp, patternProp);
            DrawTimelineBehaviorSection(presetProp, durationProp, autoSyncProp, timeModeProp, strengthProp, spatialProp, followTargetProp, syncContext);

            if (presetProp.objectReferenceValue == null)
            {
                ControllerRumbleInspectorGUI.DrawPattern(patternProp, syncContext);
                DrawSaveAsPresetButton();
            }

            // 再生中の設定変更で、古いテスト出力が残らないようにします。
            if (serializedObject.ApplyModifiedProperties())
            {
                ControllerRumblePreview.Stop(this);
                syncContext = ControllerRumbleTimelineSync.GetContext(clip);
            }

            ControllerRumbleInspectorGUI.DrawPreview(
                this,
                clip.Pattern,
                syncContext.CycleDuration,
                clip.StrengthMultiplier,
                isLoopPreview,
                syncContext);

            // Inspector選択中のキーボード操作（Spaceで再生/停止、矢印でコマ送り、Home/Endで頭出し）を処理します。
            HandleInspectorKeyboardShortcuts(clip, syncContext, isLoopPreview);
        }

        /// <summary>
        /// Inspectorフォーカス中のキーボードショートカット（Space再生、フレーム送り、頭出し）を処理します。
        /// </summary>
        private void HandleInspectorKeyboardShortcuts(
            ControllerRumbleClip clip,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            bool isLoopPreview)
        {
            Event ev = Event.current;
            if (ev.type != EventType.KeyDown || EditorGUIUtility.editingTextField)
            {
                return;
            }

            switch (ev.keyCode)
            {
                case KeyCode.Space:
                    ControllerRumbleTimelineSync.TogglePlayback(
                        syncContext,
                        this,
                        clip.Pattern,
                        syncContext.CycleDuration,
                        clip.StrengthMultiplier,
                        isLoopPreview);
                    ev.Use();
                    Repaint();
                    break;

                case KeyCode.LeftArrow:
                case KeyCode.Comma:
                    ControllerRumbleTimelineSync.StepTimelineFrames(syncContext, -1);
                    ev.Use();
                    Repaint();
                    break;

                case KeyCode.RightArrow:
                case KeyCode.Period:
                    ControllerRumbleTimelineSync.StepTimelineFrames(syncContext, 1);
                    ev.Use();
                    Repaint();
                    break;

                case KeyCode.Home:
                    ControllerRumbleTimelineSync.SeekTimelineToProgress(syncContext, 0f, true);
                    ev.Use();
                    Repaint();
                    break;

                case KeyCode.End:
                    ControllerRumbleTimelineSync.SeekTimelineToProgress(syncContext, 1f, true);
                    ev.Use();
                    Repaint();
                    break;
            }
        }

        /// <summary>
        /// Timeline上のクリップ位置・フレーム数（60fps）・再生ヘッド同期ステータスと頭出しボタンを描画します。
        /// </summary>
        private static void DrawTimelineSyncStatusBox(ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!syncContext.HasTimelineClip)
                {
                    EditorGUILayout.LabelField(
                        $"フレーム基準: {syncContext.FrameRate:0}fps | 1周期: {syncContext.TotalCycleFrames:0.0}F ({syncContext.CycleDuration:F3}秒)",
                        EditorStyles.miniBoldLabel);
                    EditorGUILayout.LabelField("ショートカット: [Space] テスト再生/停止 | [Delete] 選択キー削除", EditorStyles.wordWrappedMiniLabel);
                    return;
                }

                float startFrame = (float)(syncContext.ClipStartTime * syncContext.FrameRate);
                float endFrame = (float)((syncContext.ClipStartTime + syncContext.ClipDuration) * syncContext.FrameRate);
                float clipTotalFrames = (float)(syncContext.ClipDuration * syncContext.FrameRate);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(
                        $"Timeline同期 ({syncContext.FrameRate:0}fps) | 配置: {startFrame:0.0}F～{endFrame:0.0}F ({clipTotalFrames:0.0}F)",
                        EditorStyles.miniBoldLabel);

                    if (syncContext.Director != null && GUILayout.Button("先頭へ移動", EditorStyles.miniButton, GUILayout.Width(76f)))
                    {
                        ControllerRumbleTimelineSync.SeekTimelineToProgress(syncContext, 0f, true);
                    }
                }

                string playheadInfo = syncContext.IsPlayheadInsideClip
                    ? $"再生バー位置: 周期内 {syncContext.CurrentCycleFrame:0.0}F / {syncContext.TotalCycleFrames:0.0}F ({syncContext.CycleProgress:P0})"
                    : $"再生バー位置: クリップ外（先頭から {syncContext.LocalTime * syncContext.FrameRate:+0.0;-0.0;0.0}F）";
                EditorGUILayout.LabelField(playheadInfo, EditorStyles.miniLabel);
                EditorGUILayout.LabelField("ショートカット: [Space] 再生/一時停止 | [←/→] 1F移動 | [Home/End] 先頭/末尾 | [Delete] 選択キー削除", EditorStyles.wordWrappedMiniLabel);
            }
        }

        /// <summary>
        /// プリセットの選択と、プリセットから個別設定への展開ボタンを描画します。
        /// </summary>
        private static void DrawPresetSection(
            SerializedProperty presetProp,
            SerializedProperty durationProp,
            SerializedProperty patternProp)
        {
            EditorGUILayout.Space(2f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("振動ソース設定", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(presetProp, new GUIContent("振動プリセット", "未指定の場合は下の個別設定でクリップ専用の振動を作成できます。"));

                ControllerRumblePreset assignedPreset = presetProp.objectReferenceValue as ControllerRumblePreset;
                if (assignedPreset != null)
                {
                    EditorGUILayout.HelpBox("現在プリセットの波形・優先度・距離設定を参照しています。このクリップ専用にアレンジしたい場合は下のボタンで個別設定へ展開できます。", MessageType.Info);
                    if (GUILayout.Button("プリセットの内容を個別設定へコピーして独自に調整する"))
                    {
                        durationProp.floatValue = assignedPreset.Duration;
                        ControllerRumbleInspectorGUI.CopyPatternToProperty(assignedPreset.Pattern, patternProp, true);
                        presetProp.objectReferenceValue = null;
                        GUI.FocusControl(null);
                    }
                }
            }
        }

        /// <summary>
        /// 基準周期（秒・フレーム数）、クリップ長への自動調整トグル、時間モード、強度倍率、距離減衰を描画します。
        /// </summary>
        private static void DrawTimelineBehaviorSection(
            SerializedProperty presetProp,
            SerializedProperty durationProp,
            SerializedProperty autoSyncProp,
            SerializedProperty timeModeProp,
            SerializedProperty strengthProp,
            SerializedProperty spatialProp,
            SerializedProperty followTargetProp,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Timelineクリップ周期・再生設定", EditorStyles.boldLabel);

                if (presetProp.objectReferenceValue == null && durationProp != null)
                {
                    DrawDurationAndFrameControls(durationProp, autoSyncProp, syncContext);
                }

                if (timeModeProp != null)
                {
                    EditorGUILayout.PropertyField(timeModeProp, new GUIContent("クリップ長と周期の扱い", "クリップを伸ばした際に1周期を引き伸ばすか、基準周期でループ反復するかを選択します。"));
                }

                EditorGUILayout.PropertyField(strengthProp, new GUIContent("クリップ強度倍率", "このクリップ全体の出力倍率（0～1）です。"));
                EditorGUILayout.PropertyField(spatialProp, new GUIContent("3D距離減衰を使用"));
                if (spatialProp.boolValue)
                {
                    EditorGUILayout.PropertyField(followTargetProp, new GUIContent("振動発生源 (Transform)"));
                }
            }
        }

        /// <summary>
        /// 基準周期の秒数・フレーム数入力と、Timeline配置長への自動調整設定を描画します。
        /// </summary>
        private static void DrawDurationAndFrameControls(
            SerializedProperty durationProp,
            SerializedProperty autoSyncProp,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            float fps = Mathf.Max(1f, syncContext.FrameRate);
            bool isAutoSync = autoSyncProp != null && autoSyncProp.boolValue;

            if (autoSyncProp != null)
            {
                EditorGUI.BeginChangeCheck();
                isAutoSync = EditorGUILayout.ToggleLeft(
                    new GUIContent(
                        "Timeline上の配置クリップ長に基準周期・フレーム数を自動調整する",
                        "ONにするとTimeline上でクリップの長さを伸縮した際、基準周期（秒・フレーム数）が自動的にそのクリップ長へ調整されます。"),
                    isAutoSync);
                if (EditorGUI.EndChangeCheck())
                {
                    autoSyncProp.boolValue = isAutoSync;
                    if (isAutoSync && syncContext.HasTimelineClip)
                    {
                        durationProp.floatValue = Mathf.Max(MIN_DURATION, (float)syncContext.ClipDuration);
                    }
                }
            }

            float currentSeconds = Mathf.Max(MIN_DURATION, durationProp.floatValue);
            float currentFrames = currentSeconds * fps;

            EditorGUI.BeginChangeCheck();
            float newSeconds = EditorGUILayout.FloatField(
                new GUIContent("基準周期の長さ（秒）", "1周期の基準となる秒数です。自動調整ON時はTimelineクリップ長と双方向に連動します。"),
                currentSeconds);
            if (EditorGUI.EndChangeCheck())
            {
                newSeconds = Mathf.Max(MIN_DURATION, newSeconds);
                durationProp.floatValue = newSeconds;
                if (isAutoSync && syncContext.HasTimelineClip)
                {
                    ControllerRumbleTimelineSync.SetTimelineClipDuration(syncContext, newSeconds);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                float newFrames = EditorGUILayout.FloatField(
                    new GUIContent($"基準周期フレーム数 ({fps:0}fps)", "1周期の長さをフレーム単位で指定します。"),
                    Mathf.Round(currentFrames * 10f) / 10f);
                if (EditorGUI.EndChangeCheck())
                {
                    float syncedSeconds = Mathf.Max(MIN_DURATION, newFrames / fps);
                    durationProp.floatValue = syncedSeconds;
                    if (isAutoSync && syncContext.HasTimelineClip)
                    {
                        ControllerRumbleTimelineSync.SetTimelineClipDuration(syncContext, syncedSeconds);
                    }
                }

                if (!isAutoSync && syncContext.HasTimelineClip)
                {
                    if (GUILayout.Button(
                        new GUIContent("配置長を取得", "現在のTimelineクリップの長さを基準周期に設定します。"),
                        EditorStyles.miniButton,
                        GUILayout.Width(84f)))
                    {
                        durationProp.floatValue = Mathf.Max(MIN_DURATION, (float)syncContext.ClipDuration);
                        GUI.FocusControl(null);
                    }
                }
            }
        }

        /// <summary>
        /// 個別設定で作成した振動を新しいControllerRumblePresetアセットとして保存するボタンを描画します。
        /// </summary>
        private void DrawSaveAsPresetButton()
        {
            EditorGUILayout.Space(4f);
            if (GUILayout.Button("この個別設定を新しいプリセット(.asset)として保存..."))
            {
                serializedObject.ApplyModifiedProperties();
                ControllerRumbleClip clip = (ControllerRumbleClip)target;
                SaveClipPatternAsPresetAsset(clip);
            }
        }

        /// <summary>
        /// クリップの個別設定からControllerRumblePresetアセットを生成してプロジェクトへ保存します。
        /// </summary>
        private static void SaveClipPatternAsPresetAsset(ControllerRumbleClip clip)
        {
            if (clip == null)
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "振動プリセットの保存",
                "NewControllerRumblePreset",
                "asset",
                "個別設定を保存する先を指定してください。");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ControllerRumblePreset newPreset = CreateInstance<ControllerRumblePreset>();
            SerializedObject presetSerialized = new SerializedObject(newPreset);
            presetSerialized.FindProperty("m_duration").floatValue = clip.CycleDuration;
            presetSerialized.FindProperty("m_loop").boolValue =
                clip.TimeMode == ControllerRumbleClipTimeMode.REPEAT_BY_DURATION;
            ControllerRumbleInspectorGUI.CopyPatternToProperty(
                clip.Pattern,
                presetSerialized.FindProperty("m_pattern"),
                true);
            presetSerialized.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(newPreset, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(newPreset);
        }
    }
}
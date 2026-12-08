using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// Timeline振動クリップの個別設定、プリセット連携、テスト機能を提供します。
    /// </summary>
    [CustomEditor(typeof(ControllerRumbleClip))]
    public sealed class ControllerRumbleClipInspector : UnityEditor.Editor
    {
        /// <summary>
        /// クリップのInspector UIを描画します。
        /// </summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty presetProp = serializedObject.FindProperty("m_preset");
            SerializedProperty durationProp = serializedObject.FindProperty("m_duration");
            SerializedProperty patternProp = serializedObject.FindProperty("m_pattern");
            SerializedProperty timeModeProp = serializedObject.FindProperty("m_timeMode");
            SerializedProperty strengthProp = serializedObject.FindProperty("m_strengthMultiplier");
            SerializedProperty spatialProp = serializedObject.FindProperty("m_useDistanceAttenuation");
            SerializedProperty followTargetProp = serializedObject.FindProperty("m_followTarget");

            DrawPresetSection(presetProp, durationProp, patternProp);
            DrawTimelineBehaviorSection(presetProp, durationProp, timeModeProp, strengthProp, spatialProp, followTargetProp);

            if (presetProp.objectReferenceValue == null)
            {
                ControllerRumbleInspectorGUI.DrawPattern(patternProp);
                DrawSaveAsPresetButton();
            }

            // 再生中の設定変更で、古いテスト出力が残らないようにします。
            if (serializedObject.ApplyModifiedProperties())
            {
                ControllerRumblePreview.Stop(this);
            }

            ControllerRumbleClip clip = (ControllerRumbleClip)target;
            bool isLoopPreview = clip.TimeMode == ControllerRumbleClipTimeMode.REPEAT_BY_DURATION;
            ControllerRumbleInspectorGUI.DrawPreview(this, clip.Pattern, clip.CycleDuration, clip.StrengthMultiplier, isLoopPreview);
        }

        /// <summary>
        /// プリセットの選択と、プリセットから個別設定への展開ボタンを描画します。
        /// </summary>
        private void DrawPresetSection(
            SerializedProperty presetProp,
            SerializedProperty durationProp,
            SerializedProperty patternProp)
        {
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
        /// Timelineクリップ上の時間モード、強度倍率、距離減衰設定を描画します。
        /// </summary>
        private static void DrawTimelineBehaviorSection(
            SerializedProperty presetProp,
            SerializedProperty durationProp,
            SerializedProperty timeModeProp,
            SerializedProperty strengthProp,
            SerializedProperty spatialProp,
            SerializedProperty followTargetProp)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Timelineクリップ再生設定", EditorStyles.boldLabel);

                if (presetProp.objectReferenceValue == null)
                {
                    EditorGUILayout.PropertyField(durationProp, new GUIContent("基準周期の長さ（秒）", "初期配置時のクリップ長、およびループ反復・単発再生モード時の1周期の長さです。"));
                }

                if (timeModeProp != null)
                {
                    EditorGUILayout.PropertyField(timeModeProp, new GUIContent("クリップ長と周期の扱い", "クリップを伸ばした際に1周期を引き伸ばすか、基準周期でループ反復するかを選択します。"));
                    ControllerRumbleClipTimeMode mode = (ControllerRumbleClipTimeMode)timeModeProp.enumValueIndex;
                    string modeDescription = mode == ControllerRumbleClipTimeMode.STRETCH_TO_CLIP
                        ? "【STRETCH_TO_CLIP】Timeline上のクリップ全体の長さを1周期（0～100%）として再生します。"
                        : mode == ControllerRumbleClipTimeMode.REPEAT_BY_DURATION
                        ? "【REPEAT_BY_DURATION】基準周期の長さごとに波形をループ反復します。長いクリップで一定テンポの振動を続けたい場合に適しています。"
                        : "【CLAMP_BY_DURATION】基準周期の長さで1回だけ再生し、クリップの残り時間は無振動にします。";
                    EditorGUILayout.HelpBox(modeDescription, MessageType.None);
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
        private void SaveClipPatternAsPresetAsset(ControllerRumbleClip clip)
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

        /// <summary>
        /// Inspector非表示時にテスト振動を確実に停止します。
        /// </summary>
        private void OnDisable()
        {
            ControllerRumblePreview.Stop(this);
        }
    }
}
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 連続音声アセットの各段階を色分けし、複数AudioIDを編集しやすくします。
/// </summary>
[CustomEditor(typeof(AudioSequentialAsset))]
public sealed class AudioSequentialAssetEditor : Editor
{
    private const float SECTION_HEADER_HEIGHT = 29.0f;
    private const float SECTION_MARGIN = 6.0f;
    private const float ELEMENT_BUTTON_WIDTH = 26.0f;
    private const float ADD_BUTTON_WIDTH = 100.0f;
    private const float SPACER_HEIGHT = 7.0f;

    // 各段階の見出し色。ダークテーマ・ライトテーマ双方で識別できます。
    private static readonly Color START_COLOR = new Color(0.22f, 0.48f, 0.67f, 1.0f);
    private static readonly Color LOOP_COLOR = new Color(0.15f, 0.53f, 0.40f, 1.0f);
    private static readonly Color END_COLOR = new Color(0.64f, 0.39f, 0.20f, 1.0f);
    private static readonly Color OPTION_COLOR = new Color(0.36f, 0.35f, 0.53f, 1.0f);
    private static readonly Color TRANSITION_COLOR = new Color(0.23f, 0.47f, 0.58f, 1.0f);

    private SerializedProperty m_hasStartAudio;
    private SerializedProperty m_startAudioIDs;
    private SerializedProperty m_loopAudioIDs;
    private SerializedProperty m_hasEndAudio;
    private SerializedProperty m_endAudioIDs;
    private SerializedProperty m_spatialMode;
    private SerializedProperty m_scheduleLeadSeconds;
    private SerializedProperty m_endCrossfadeSeconds;
    private SerializedProperty m_sequenceCrossfadeSeconds;
    private SerializedProperty m_stopOnAnimationEnd;
    private SerializedProperty m_preventDuplicatePlayback;

    private GUIStyle m_headerStyle;

    private void OnEnable()
    {
        // 既存アセットの単一IDを登録順を保ったまま新一覧に移行します。
        AudioSequentialAsset asset = target as AudioSequentialAsset;
        if (asset != null && asset.UpgradeLegacyAudioIds())
        {
            EditorUtility.SetDirty(asset);
        }

        m_hasStartAudio = serializedObject.FindProperty("m_hasStartAudio");
        m_startAudioIDs = serializedObject.FindProperty("m_startAudioIDs");
        m_loopAudioIDs = serializedObject.FindProperty("m_loopAudioIDs");
        m_hasEndAudio = serializedObject.FindProperty("m_hasEndAudio");
        m_endAudioIDs = serializedObject.FindProperty("m_endAudioIDs");
        m_spatialMode = serializedObject.FindProperty("m_spatialMode");
        m_scheduleLeadSeconds = serializedObject.FindProperty("m_scheduleLeadSeconds");
        m_endCrossfadeSeconds = serializedObject.FindProperty("m_endCrossfadeSeconds");
        m_sequenceCrossfadeSeconds = serializedObject.FindProperty("m_sequenceCrossfadeSeconds");
        m_stopOnAnimationEnd = serializedObject.FindProperty("m_stopOnAnimationEnd");
        m_preventDuplicatePlayback = serializedObject.FindProperty("m_preventDuplicatePlayback");

        m_headerStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 4, 0, 0),
            fontSize = 12
        };
        m_headerStyle.normal.textColor = Color.white;
    }

    /// <summary>段階別の音声登録・DSP設定・検証メッセージを描画します。</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.HelpBox(
            "START → LOOP → END を1つのアセットで管理します。\n" +
            "各段階のレイヤーは同じタイミングで重ねて鳴ります。\n" +
            "AudioIDごとの音量・Pitch・距離減衰はSoundDatabaseで調整してください。",
            MessageType.Info);

        DrawStage("01  START  |  開始音", START_COLOR,
            "任意。開始時に全レイヤーを同時再生します。" +
            "最も長い開始音の終了時刻からLOOPへ移行します。",
            m_hasStartAudio, m_startAudioIDs);

        GUILayout.Space(SPACER_HEIGHT);
        DrawStage("02  LOOP  |  継続音", LOOP_COLOR,
            "必須。全レイヤーを同時に開始し、それぞれ繰り返し再生します。" +
            "Stop()要求まで再生します。",
            null, m_loopAudioIDs);

        GUILayout.Space(SPACER_HEIGHT);
        DrawStage("03  END  |  終了音", END_COLOR,
            "任意。Stop()時に全レイヤーを同時再生します。" +
            "START・LOOPからクロスフェードし、全END音声が終わると終了します。",
            m_hasEndAudio, m_endAudioIDs);

        GUILayout.Space(SPACER_HEIGHT);
        DrawOptions();

        GUILayout.Space(SPACER_HEIGHT);
        DrawSequenceTransitionOptions();

        GUILayout.Space(SPACER_HEIGHT);
        DrawValidation();

        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>色分けした段階ヘッダ、説明、音声レイヤー一覧を描画します。</summary>
    private void DrawStage(string title, Color color, string description,
        SerializedProperty enabledProperty, SerializedProperty audioIdsProperty)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        Rect headerRect = GUILayoutUtility.GetRect(1.0f, SECTION_HEADER_HEIGHT, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(headerRect, color);
        EditorGUI.LabelField(headerRect, title, m_headerStyle);

        EditorGUILayout.Space(SECTION_MARGIN);
        EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(SECTION_MARGIN);

        if (enabledProperty != null)
        {
            EditorGUILayout.PropertyField(enabledProperty,
                new GUIContent("この段階を使用する", "OFFの場合、この段階の音声は再生しません。"));
        }

        bool isEnabled = enabledProperty == null || enabledProperty.boolValue;
        using (new EditorGUI.DisabledScope(!isEnabled))
        {
            DrawAudioIdList(audioIdsProperty);
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>AudioIDを順序変更・追加・削除できる一覧を描画します。</summary>
    private void DrawAudioIdList(SerializedProperty audioIdsProperty)
    {
        int count = audioIdsProperty.arraySize;
        EditorGUILayout.LabelField($"登録レイヤー  {count} 件", EditorStyles.boldLabel);

        if (count == 0)
        {
            EditorGUILayout.HelpBox("登録された音声がありません。［音声を追加］から登録してください。",
                MessageType.None);
        }

        for (int i = 0; i < count; i++)
        {
            SerializedProperty element = audioIdsProperty.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{i + 1:00}", GUILayout.Width(26.0f));
            Rect enumRect = EditorGUILayout.GetControlRect(
                false, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            SearchableEnumField.Draw(enumRect, element, GUIContent.none);

            using (new EditorGUI.DisabledScope(i == 0))
            {
                if (GUILayout.Button("▲", GUILayout.Width(ELEMENT_BUTTON_WIDTH)))
                {
                    audioIdsProperty.MoveArrayElement(i, i - 1);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
            }

            using (new EditorGUI.DisabledScope(i == count - 1))
            {
                if (GUILayout.Button("▼", GUILayout.Width(ELEMENT_BUTTON_WIDTH)))
                {
                    audioIdsProperty.MoveArrayElement(i, i + 1);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
            }

            if (GUILayout.Button("×", GUILayout.Width(ELEMENT_BUTTON_WIDTH)))
            {
                audioIdsProperty.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                break;
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("＋ 音声を追加", GUILayout.Width(ADD_BUTTON_WIDTH + 10.0f)))
        {
            int newIndex = audioIdsProperty.arraySize;
            audioIdsProperty.InsertArrayElementAtIndex(newIndex);
            audioIdsProperty.GetArrayElementAtIndex(newIndex).intValue = (int)AudioID.None;
        }

        EditorGUILayout.EndHorizontal();
    }

    /// <summary>再生位置とDSP関連の設定を表示します。</summary>
    private void DrawOptions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        Rect headerRect = GUILayoutUtility.GetRect(1.0f, SECTION_HEADER_HEIGHT, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(headerRect, OPTION_COLOR);
        EditorGUI.LabelField(headerRect, "04  再生と終了のオプション", m_headerStyle);

        EditorGUILayout.Space(SECTION_MARGIN);
        EditorGUILayout.PropertyField(m_spatialMode,
            new GUIContent("音声の発生方式", "2D / ワールド座標固定3D / Transform追従3D"));
        EditorGUILayout.PropertyField(m_scheduleLeadSeconds,
            new GUIContent("DSP予約の先読み時間（秒）", "START/ENDを予約再生する際の先読み秒数です。"));
        EditorGUILayout.PropertyField(m_endCrossfadeSeconds,
            new GUIContent("ENDクロスフェード（秒）", "Stop()で現在のSTART/LOOPから同一アセットのEND音へ移行する時間です。"));

        EditorGUILayout.Space(SECTION_MARGIN);
        EditorGUILayout.PropertyField(m_stopOnAnimationEnd,
            new GUIContent("Timeline終了時に停止する", "対応するControllerがDirector停止を検知した際にStop()を呼びます。別シーケンスへの遷移時にもENDが鳴る原因になり得ます。"));
        EditorGUILayout.PropertyField(m_preventDuplicatePlayback,
            new GUIContent("同じCueの多重再生を防ぐ", "AudioEmitterから同一Cueを再生した場合の重複防止です。"));
        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 別のAudioSequentialAssetへ移行する場合のクロスフェード設定と使用例を表示します。
    /// END音への切り替えとは異なる操作であることを明示します。
    /// </summary>
    private void DrawSequenceTransitionOptions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        Rect headerRect = GUILayoutUtility.GetRect(
            1.0f, SECTION_HEADER_HEIGHT, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(headerRect, TRANSITION_COLOR);
        EditorGUI.LabelField(headerRect, "05  別シーケンスへの遷移", m_headerStyle);

        EditorGUILayout.Space(SECTION_MARGIN);
        EditorGUILayout.LabelField(
            "ブースト移動 → 通常移動のように、別の音声セットへ切り替える際の設定です。",
            EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(SECTION_MARGIN);

        if (m_sequenceCrossfadeSeconds != null)
        {
            EditorGUILayout.PropertyField(m_sequenceCrossfadeSeconds,
                new GUIContent(
                    "シーケンス間のクロスフェード（秒）",
                    "別のAudioSequentialAssetへ直接遷移する際に旧音声をフェードアウトする時間です。STOP時のENDクロスフェードとは別の設定です。"));

            if (m_sequenceCrossfadeSeconds.floatValue <= 0.0f)
            {
                EditorGUILayout.HelpBox(
                    "0秒ではシーケンス間の切り替えが瞬時になり、音がぶつ切りに聞こえる可能性があります。",
                    MessageType.Warning);
            }
        }
        else
        {
            EditorGUILayout.HelpBox(
                "AudioSequentialAssetに m_sequenceCrossfadeSeconds が見つかりません。現在のAudioSequentialAsset.csを確認してください。",
                MessageType.Error);
        }

        EditorGUILayout.Space(SECTION_MARGIN);
        EditorGUILayout.HelpBox(
            "【ブースト → 停止】\n" +
            "Stop() → 同じアセットのEND音を再生（ENDクロスフェードを使用）。\n\n" +
            "【ブースト → 通常移動 → 停止】\n" +
            "別シーケンスへ直接遷移 → ブーストのEND音は再生しない。\n" +
            "通常移動のStop() → 通常移動のEND音を再生。",
            MessageType.Info);

        if (m_stopOnAnimationEnd != null && m_stopOnAnimationEnd.boolValue)
        {
            EditorGUILayout.HelpBox(
                "「Timeline終了時に停止する」が有効です。Director停止でStop()が呼ばれる構成では、" +
                "シーケンス遷移中にも旧音声のENDが鳴る場合があります。" +
                "遷移先を再生する前の自動停止処理を確認してください。",
                MessageType.Warning);
        }

        EditorGUILayout.LabelField(
            "※ この値は設定用です。別シーケンスへの遷移処理側でSequenceCrossfadeSecondsを参照する必要があります。",
            EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.EndVertical();
    }

    /// <summary>未登録・未設定ID・重複登録を確認して警告します。</summary>
    private void DrawValidation()
    {
        bool hasErrors = false;
        hasErrors |= ValidateList(m_loopAudioIDs, "LOOP", true);
        if (m_hasStartAudio.boolValue)
        {
            hasErrors |= ValidateList(m_startAudioIDs, "START", true);
        }

        if (m_hasEndAudio.boolValue)
        {
            hasErrors |= ValidateList(m_endAudioIDs, "END", true);
        }

        if (!hasErrors)
        {
            EditorGUILayout.HelpBox("音声レイヤーの基本設定に問題は見つかりませんでした。",
                MessageType.Info);
        }

        EditorGUILayout.HelpBox(
            "注意：複数レイヤーはランダム再生ではなく同時再生です。" +
            "実際のAudioClip登録やPitchはSoundDatabase側で確認してください。",
            MessageType.None);
    }

    /// <summary>音声一覧の内容を検証します。</summary>
    /// <returns>true：設定不正あり。false：基本設定は正常。</returns>
    private bool ValidateList(SerializedProperty audioIdsProperty, string stageName, bool required)
    {
        bool hasError = false;
        if (required && audioIdsProperty.arraySize == 0)
        {
            EditorGUILayout.HelpBox($"{stageName}：音声が1つも登録されていません。",
                MessageType.Error);
            return true;
        }

        HashSet<int> ids = new HashSet<int>();
        for (int i = 0; i < audioIdsProperty.arraySize; i++)
        {
            int id = audioIdsProperty.GetArrayElementAtIndex(i).intValue;
            if (id == (int)AudioID.None)
            {
                EditorGUILayout.HelpBox($"{stageName}：{i + 1}番目のAudioIDがNoneです。",
                    MessageType.Warning);
                hasError = true;
            }
            else if (!ids.Add(id))
            {
                EditorGUILayout.HelpBox($"{stageName}：AudioIDが重複しています（{(AudioID)id}）。" +
                    "同じ音声を重ねたい意図がなければ整理してください。",
                    MessageType.Warning);
                hasError = true;
            }
        }

        return hasError;
    }
}

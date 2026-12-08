using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// プリセットとTimelineクリップで共通の振動作成・調整Inspector UIを提供します。
    /// </summary>
    internal static class ControllerRumbleInspectorGUI
    {
        // 時間範囲の数値入力フィールド幅です。
        private const float TIME_FIELD_WIDTH = 44f;
        // リセット・コピー用ミニボタンの幅です。
        private const float MINI_BUTTON_WIDTH = 56f;
        private const float COPY_BUTTON_WIDTH = 132f;
        // レスポンシブ折り返し判定の閾値幅です。
        private const float NARROW_VIEW_THRESHOLD = 360f;
        // 初撃アタック時間割合の範囲定数です。
        private const float MIN_PUNCH_DURATION = 0.01f;
        private const float MAX_PUNCH_DURATION = 0.30f;
        // 減衰指数・スウェル指数・周期数の範囲定数です。
        private const float MIN_STEEPNESS = 0.2f;
        private const float MAX_STEEPNESS = 8.0f;
        private const float MIN_EXPONENT = 0.2f;
        private const float MAX_EXPONENT = 5.0f;
        private const float MIN_CYCLE_COUNT = 0.5f;
        private const float MAX_CYCLE_COUNT = 40.0f;
        private const float MIN_DUTY_CYCLE = 0.05f;
        private const float MAX_DUTY_CYCLE = 0.95f;
        private const float MAX_FREQUENCY_SHIFT = 0.9f;

        // 低周波モーター表示用のテーマカラー（青系）です。
        private static readonly Color m_lowColor = new Color(0.26f, 0.65f, 1f);
        // 高周波モーター表示用のテーマカラー（オレンジ系）です。
        private static readonly Color m_highColor = new Color(1f, 0.55f, 0.25f);
        // 距離減衰表示用のテーマカラー（緑系）です。
        private static readonly Color m_distanceColor = new Color(0.35f, 0.8f, 0.45f);
        // 全体質感・テンプレート表示用のテーマカラー（アンバー系）です。
        private static readonly Color m_accentColor = new Color(0.95f, 0.82f, 0.35f);
        // カーブエディタの0～1固定範囲です。
        private static readonly Rect m_curveRange = new Rect(0f, 0f, 1f, 1f);

        /// <summary>
        /// 振動パターン全体の編集UIを描画します（単体プリセット編集用）。
        /// </summary>
        /// <param name="pattern">対象のControllerRumblePatternプロパティ。</param>
        internal static void DrawPattern(SerializedProperty pattern)
        {
            float duration = 0.2f;
            if (pattern != null && pattern.serializedObject.targetObject is ControllerRumblePreset preset)
            {
                duration = preset.Duration;
            }
            DrawPattern(pattern, ControllerRumbleTimelineSync.CreateStandaloneContext(duration));
        }

        /// <summary>
        /// Timeline同期コンテキストを指定して振動パターン全体の編集UIを描画します。
        /// </summary>
        /// <param name="pattern">対象のControllerRumblePatternプロパティ。</param>
        /// <param name="syncContext">現在のTimeline同期コンテキスト。</param>
        internal static void DrawPattern(SerializedProperty pattern, ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            if (pattern == null)
            {
                return;
            }

            DrawQuickTemplateBar(pattern);
            DrawToneAndPunchSection(pattern);

            SerializedProperty lowProfile = pattern.FindPropertyRelative("m_lowProfile");
            SerializedProperty highProfile = pattern.FindPropertyRelative("m_highProfile");

            DrawMotorSection(
                pattern,
                lowProfile,
                highProfile,
                "低周波モーター（左：重み・衝撃）",
                "m_lowStrength",
                "m_lowCurve",
                "m_highStrength",
                "m_highCurve",
                "高周波へコピー",
                m_lowColor,
                syncContext);

            DrawMotorSection(
                pattern,
                highProfile,
                lowProfile,
                "高周波モーター（右：鋭さ・振動）",
                "m_highStrength",
                "m_highCurve",
                "m_lowStrength",
                "m_lowCurve",
                "低周波へコピー",
                m_highColor,
                syncContext);

            DrawPriorityAndDistanceSection(pattern);
        }

        /// <summary>
        /// ワンクリックで波形をセットアップできるテンプレートバーを、Inspector幅に応じて自動折り返しで描画します。
        /// </summary>
        private static void DrawQuickTemplateBar(SerializedProperty pattern)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawHeading("クイック波形テンプレート（初期設定）", m_accentColor);
                EditorGUILayout.LabelField("作りたいイメージを選ぶと下の各項目が自動設定され、そこから微調整できます。", EditorStyles.wordWrappedMiniLabel);

                bool isNarrow = EditorGUIUtility.currentViewWidth < NARROW_VIEW_THRESHOLD;
                if (isNarrow)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawTemplateButton(pattern, "重い衝撃", ControllerRumbleQuickTemplate.HEAVY_IMPACT);
                        DrawTemplateButton(pattern, "鋭いヒット", ControllerRumbleQuickTemplate.SHARP_HIT);
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawTemplateButton(pattern, "爆発・余韻", ControllerRumbleQuickTemplate.EXPLOSION);
                        DrawTemplateButton(pattern, "連続パルス", ControllerRumbleQuickTemplate.RAPID_PULSE);
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawTemplateButton(pattern, "持続揺れ", ControllerRumbleQuickTemplate.CONTINUOUS_TREMOR);
                        DrawTemplateButton(pattern, "チャージ上昇", ControllerRumbleQuickTemplate.CHARGE_UP);
                        DrawTemplateButton(pattern, "鼓動", ControllerRumbleQuickTemplate.HEARTBEAT);
                    }
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawTemplateButton(pattern, "重い衝撃 (強打)", ControllerRumbleQuickTemplate.HEAVY_IMPACT);
                        DrawTemplateButton(pattern, "鋭いヒット (斬撃)", ControllerRumbleQuickTemplate.SHARP_HIT);
                        DrawTemplateButton(pattern, "爆発・長い余韻", ControllerRumbleQuickTemplate.EXPLOSION);
                        DrawTemplateButton(pattern, "連続パルス (連射)", ControllerRumbleQuickTemplate.RAPID_PULSE);
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawTemplateButton(pattern, "持続揺れ (地響き)", ControllerRumbleQuickTemplate.CONTINUOUS_TREMOR);
                        DrawTemplateButton(pattern, "チャージ上昇", ControllerRumbleQuickTemplate.CHARGE_UP);
                        DrawTemplateButton(pattern, "鼓動 (ドクン)", ControllerRumbleQuickTemplate.HEARTBEAT);
                    }
                }
            }
        }

        /// <summary>
        /// 個別のテンプレート適用ボタンを描画します。
        /// </summary>
        private static void DrawTemplateButton(SerializedProperty pattern, string label, ControllerRumbleQuickTemplate template)
        {
            if (GUILayout.Button(label, EditorStyles.miniButton))
            {
                ControllerRumblePattern tempPattern = new ControllerRumblePattern();
                tempPattern.ApplyQuickTemplate(template);
                CopyPatternToProperty(tempPattern, pattern, false);
                GUI.FocusControl(null);
            }
        }

        /// <summary>
        /// 全体質感（重みと鋭さのバランス）および初撃アタック強調の設定UIを描画します。
        /// </summary>
        private static void DrawToneAndPunchSection(SerializedProperty pattern)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawHeading("全体質感・初撃アタック調整", m_accentColor);

                SerializedProperty toneBalance = pattern.FindPropertyRelative("m_toneBalance");
                if (toneBalance != null)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        toneBalance.floatValue = EditorGUILayout.Slider(
                            new GUIContent("重み ⇔ 鋭さ", "負の値で低周波（重み）寄り、正の値で高周波（鋭さ）寄りに全体の質感をシフトします。"),
                            toneBalance.floatValue,
                            -1f,
                            1f);
                        if (GUILayout.Button("中央", EditorStyles.miniButton, GUILayout.Width(MINI_BUTTON_WIDTH)))
                        {
                            toneBalance.floatValue = 0f;
                        }
                    }
                    EditorGUILayout.LabelField("← -1.0: 低周波（重み） | 0: 両方100% | +1.0: 高周波（鋭さ） →", EditorStyles.wordWrappedMiniLabel);
                }

                EditorGUILayout.Space(2f);
                SerializedProperty punchStrength = pattern.FindPropertyRelative("m_punchStrength");
                SerializedProperty punchDuration = pattern.FindPropertyRelative("m_punchDuration");
                if (punchStrength != null && punchDuration != null)
                {
                    punchStrength.floatValue = EditorGUILayout.Slider(
                        new GUIContent("初撃アタック強調", "再生開始の瞬間だけモーター出力をブーストし、立ち上がり遅れを解消してキレを出します。"),
                        punchStrength.floatValue,
                        0f,
                        1f);
                    if (punchStrength.floatValue > 0f)
                    {
                        punchDuration.floatValue = EditorGUILayout.Slider(
                            new GUIContent("初撃の持続割合", "1周期に対する初撃アタックの持続時間割合です。"),
                            punchDuration.floatValue,
                            MIN_PUNCH_DURATION,
                            MAX_PUNCH_DURATION);
                    }
                }
            }
        }

        /// <summary>
        /// 単一モーター（低周波または高周波）の詳細設定セクションを描画します。
        /// </summary>
        private static void DrawMotorSection(
            SerializedProperty pattern,
            SerializedProperty motorProfile,
            SerializedProperty otherMotorProfile,
            string title,
            string strengthPropName,
            string curvePropName,
            string otherStrengthPropName,
            string otherCurvePropName,
            string copyButtonLabel,
            Color color,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawHeading(title, color);
                    if (GUILayout.Button(copyButtonLabel, EditorStyles.miniButton, GUILayout.Width(COPY_BUTTON_WIDTH)))
                    {
                        CopyMotorSettings(
                            pattern.FindPropertyRelative(strengthPropName),
                            pattern.FindPropertyRelative(curvePropName),
                            motorProfile,
                            pattern.FindPropertyRelative(otherStrengthPropName),
                            pattern.FindPropertyRelative(otherCurvePropName),
                            otherMotorProfile);
                        GUI.FocusControl(null);
                    }
                }

                SerializedProperty strength = pattern.FindPropertyRelative(strengthPropName);
                SerializedProperty curve = pattern.FindPropertyRelative(curvePropName);
                strength.floatValue = EditorGUILayout.Slider(
                    new GUIContent("基本強度", "このモーターの最大出力スケール（0～1）です。"),
                    strength.floatValue,
                    0f,
                    1f);

                if (motorProfile == null)
                {
                    ControllerRumbleCurveEditorGUI.DrawTimelineSyncedCurve(curve, "時間変化カーブ", color, syncContext);
                    return;
                }

                EnsureProfilePropertyInitialized(motorProfile);
                DrawMotorTimeWindow(motorProfile, syncContext);
                DrawMotorEnvelopeSettings(motorProfile, curve, color, syncContext);
                DrawMotorWaveSettings(motorProfile);
            }
        }

        /// <summary>
        /// モーターの稼働時間ウィンドウ（開始位置～終了位置）と対応フレーム範囲を描画します。
        /// </summary>
        private static void DrawMotorTimeWindow(
            SerializedProperty motorProfile,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            SerializedProperty startProp = motorProfile.FindPropertyRelative("m_startTime");
            SerializedProperty endProp = motorProfile.FindPropertyRelative("m_endTime");
            if (startProp == null || endProp == null)
            {
                return;
            }

            float start = startProp.floatValue;
            float end = endProp.floatValue;
            float totalFrames = syncContext.TotalCycleFrames;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    new GUIContent("稼働範囲", $"このモーターが稼働する時間範囲（{start * totalFrames:0.0}F ～ {end * totalFrames:0.0}F）です。"),
                    GUILayout.Width(64f));
                EditorGUI.BeginChangeCheck();
                start = EditorGUILayout.FloatField(start, GUILayout.Width(TIME_FIELD_WIDTH));
                EditorGUILayout.MinMaxSlider(ref start, ref end, 0f, 1f);
                end = EditorGUILayout.FloatField(end, GUILayout.Width(TIME_FIELD_WIDTH));
                if (EditorGUI.EndChangeCheck())
                {
                    startProp.floatValue = Mathf.Clamp01(start);
                    endProp.floatValue = Mathf.Clamp(end, startProp.floatValue, 1f);
                }
            }
        }

        /// <summary>
        /// モーターのエンベロープ（時間変化の形状）設定およびTimeline同期カーブエディタを描画します。
        /// </summary>
        private static void DrawMotorEnvelopeSettings(
            SerializedProperty motorProfile,
            SerializedProperty curveProp,
            Color color,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            EditorGUILayout.Space(2f);
            SerializedProperty modeProp = motorProfile.FindPropertyRelative("m_envelopeMode");
            ControllerRumbleEnvelopeMode mode = (ControllerRumbleEnvelopeMode)modeProp.enumValueIndex;
            mode = (ControllerRumbleEnvelopeMode)EditorGUILayout.EnumPopup(
                new GUIContent("時間変化の方式", "強度の時間変化をスライダーで作るか、Timeline同期カスタムカーブで作るかを選択します。"),
                mode);
            modeProp.enumValueIndex = (int)mode;

            float windowStart = motorProfile.FindPropertyRelative("m_startTime").floatValue;
            float windowEnd = motorProfile.FindPropertyRelative("m_endTime").floatValue;

            switch (mode)
            {
                case ControllerRumbleEnvelopeMode.CUSTOM_CURVE:
                    ControllerRumbleCurveEditorGUI.DrawTimelineSyncedCurve(
                        curveProp,
                        "時間変化カーブ",
                        color,
                        syncContext,
                        windowStart,
                        windowEnd);
                    break;

                case ControllerRumbleEnvelopeMode.IMPACT:
                    DrawSlider(motorProfile, "m_attackTime", "立ち上がり (Attack)", "0で瞬間的に最大強度、値を上げると滑らかに立ち上がります。", 0f, 0.5f);
                    DrawSlider(motorProfile, "m_holdTime", "ピーク維持 (Hold)", "最大強度をキープする芯の長さです。", 0f, 0.5f);
                    DrawSlider(motorProfile, "m_decaySteepness", "減衰の鋭さ (Decay)", "値が大きいほど鋭くスッと消え、小さいほど重く余韻が残ります。", MIN_STEEPNESS, MAX_STEEPNESS);
                    DrawSlider(motorProfile, "m_tailFloor", "余韻フロア強度", "減衰しきった後に残す最低強度です。", 0f, 1f);
                    DrawBakeAndCurveFilterOptions(motorProfile, curveProp, color, syncContext, windowStart, windowEnd);
                    break;

                case ControllerRumbleEnvelopeMode.ADSR:
                    DrawSlider(motorProfile, "m_attackTime", "立ち上がり (Attack)", "0から最大強度に達するまでの時間割合です。", 0f, 1f);
                    DrawSlider(motorProfile, "m_decayTime", "減衰 (Decay)", "最大強度から維持レベルへ落ちるまでの時間割合です。", 0f, 1f);
                    DrawSlider(motorProfile, "m_sustainLevel", "維持レベル (Sustain)", "中間区間でキープする強度レベルです。", 0f, 1f);
                    DrawSlider(motorProfile, "m_releaseTime", "消え際 (Release)", "終了に向けて0へ減衰する時間割合です。", 0f, 1f);
                    DrawSlider(motorProfile, "m_curveTension", "カーブ曲率 (Tension)", "負の値でゆっくり始まり、正の値で素早く変化します。", -1f, 1f);
                    DrawBakeAndCurveFilterOptions(motorProfile, curveProp, color, syncContext, windowStart, windowEnd);
                    break;

                case ControllerRumbleEnvelopeMode.RAMP:
                    DrawSlider(motorProfile, "m_rampStartLevel", "開始強度レベル", "稼働開始時点での強度倍率です。", 0f, 1f);
                    DrawSlider(motorProfile, "m_rampEndLevel", "終了強度レベル", "稼働終了時点での強度倍率です。", 0f, 1f);
                    DrawSlider(motorProfile, "m_rampExponent", "加速カーブ指数", "1で直線変化、大きいほど後半に急激に盛り上がります。", MIN_EXPONENT, MAX_EXPONENT);
                    DrawBakeAndCurveFilterOptions(motorProfile, curveProp, color, syncContext, windowStart, windowEnd);
                    break;
            }
        }

        /// <summary>
        /// スライダーで作ったエンベロープ波形をカスタムカーブへ焼き込むボタンと、乗算フィルタオプションを描画します。
        /// </summary>
        private static void DrawBakeAndCurveFilterOptions(
            SerializedProperty motorProfile,
            SerializedProperty curveProp,
            Color color,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float windowStart,
            float windowEnd)
        {
            if (GUILayout.Button(
                new GUIContent("この波形をカスタムカーブへ変換して微調整する", "現在のスライダー波形をキーフレーム化してCUSTOM_CURVEモードへ切り替えます。"),
                EditorStyles.miniButton))
            {
                ControllerRumbleMotorProfile tempProfile = CreateProfileFromProperty(motorProfile);
                curveProp.animationCurveValue = ControllerRumbleCurveEditorGUI.BakeEnvelopeToCurve(tempProfile, 9);
                motorProfile.FindPropertyRelative("m_envelopeMode").enumValueIndex = (int)ControllerRumbleEnvelopeMode.CUSTOM_CURVE;
                GUI.FocusControl(null);
                return;
            }

            SerializedProperty useFilter = motorProfile.FindPropertyRelative("m_useCurveAsFilter");
            if (useFilter == null)
            {
                return;
            }
            useFilter.boolValue = EditorGUILayout.ToggleLeft(
                new GUIContent("さらにカスタムカーブを乗算フィルタとして適用する", "スライダーで作った波形に対して、カスタムカーブの抑揚を掛け合わせます。"),
                useFilter.boolValue);
            if (useFilter.boolValue)
            {
                ControllerRumbleCurveEditorGUI.DrawTimelineSyncedCurve(
                    curveProp,
                    "乗算フィルタカーブ",
                    color,
                    syncContext,
                    windowStart,
                    windowEnd);
            }
        }

        /// <summary>
        /// モーターの周期振動・パルス変調設定を描画します。
        /// </summary>
        private static void DrawMotorWaveSettings(SerializedProperty motorProfile)
        {
            EditorGUILayout.Space(2f);
            SerializedProperty waveProp = motorProfile.FindPropertyRelative("m_waveType");
            ControllerRumbleWaveType waveType = (ControllerRumbleWaveType)waveProp.enumValueIndex;
            waveType = (ControllerRumbleWaveType)EditorGUILayout.EnumPopup(
                new GUIContent("振動・パルス変調", "連打パルス（ダダダッ）やサイン波の揺れ（ブルブル）、鼓動（ドクン）を付加します。"),
                waveType);
            waveProp.enumValueIndex = (int)waveType;

            if (waveType == ControllerRumbleWaveType.NONE)
            {
                return;
            }

            DrawSlider(motorProfile, "m_cycleCount", "振動回数 (サイクル)", "稼働区間の中で何回波を繰り返すかを指定します。", MIN_CYCLE_COUNT, MAX_CYCLE_COUNT);
            DrawSlider(motorProfile, "m_modulationDepth", "変調の深さ (Depth)", "1.0で谷が完全に0になり、0.5前後ではトレモロ揺れになります。", 0f, 1f);

            if (waveType != ControllerRumbleWaveType.SINE)
            {
                string dutyLabel = waveType == ControllerRumbleWaveType.PULSE ? "パルス幅 (ON割合)" :
                    waveType == ControllerRumbleWaveType.TRIANGLE ? "頂点位置 (ノコギリ比)" : "鼓動の間隔広がり";
                DrawSlider(motorProfile, "m_dutyCycle", dutyLabel, "1サイクル内でのON時間割合または波形バランスの偏りを調整します。", MIN_DUTY_CYCLE, MAX_DUTY_CYCLE);
            }

            DrawSlider(motorProfile, "m_frequencyShift", "テンポ加減速 (Shift)", "正の値で後半に向かって振動が速くなり、負の値で徐々に遅くなります。", -MAX_FREQUENCY_SHIFT, MAX_FREQUENCY_SHIFT);
            DrawSlider(motorProfile, "m_phaseOffset", "位相オフセット", "左右のモーターで0.5ずらすと、左右交互に揺さぶる振動になります。", 0f, 1f);
        }

        /// <summary>
        /// 競合優先度と3D距離減衰の設定セクションを描画します。
        /// </summary>
        private static void DrawPriorityAndDistanceSection(SerializedProperty pattern)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("競合制御", EditorStyles.boldLabel);
                SerializedProperty priority = pattern.FindPropertyRelative("m_priority");
                priority.intValue = EditorGUILayout.IntField(
                    new GUIContent("優先度", "大きいほど優先。PRIORITYモードで使用します。"),
                    priority.intValue);

                EditorGUILayout.Space(4f);
                DrawHeading("距離減衰（3D再生のみ）", m_distanceColor);
                SerializedProperty min = pattern.FindPropertyRelative("m_minDistance");
                SerializedProperty max = pattern.FindPropertyRelative("m_maxDistance");
                min.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField("最小距離", min.floatValue));
                max.floatValue = Mathf.Max(min.floatValue, EditorGUILayout.FloatField("最大距離", max.floatValue));
                DrawCurve(pattern.FindPropertyRelative("m_distanceCurve"), "距離減衰カーブ", m_distanceColor);
                EditorGUILayout.HelpBox("最小距離までは100%、最大距離を超えると0%。カーブの横軸は距離の正規化値です。", MessageType.Info);
            }
        }

        /// <summary>
        /// Edit Modeでのテスト振動再生ボタンとリアルタイム出力波形グラフを描画します（単体プリセット用）。
        /// </summary>
        internal static void DrawPreview(UnityEditor.Editor owner, ControllerRumblePattern pattern, float duration, float strength, bool loop)
        {
            DrawPreview(owner, pattern, duration, strength, loop, ControllerRumbleTimelineSync.CreateStandaloneContext(duration));
        }

        /// <summary>
        /// Timeline同期コンテキストを指定してテスト振動再生ボタンと出力波形グラフを描画します。
        /// </summary>
        internal static void DrawPreview(
            UnityEditor.Editor owner,
            ControllerRumblePattern pattern,
            float duration,
            float strength,
            bool loop,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("テスト振動・出力波形プレビュー（Edit Mode）", EditorStyles.boldLabel);
            bool hasDevice = ControllerRumblePreviewSettings.GetGamepad() != null;
            EditorGUILayout.HelpBox("設定された周期のまま再生します。距離減衰・マスター設定は無視します。安全のため最大" +
                $"{ControllerRumblePreview.MAX_TEST_SECONDS:0}秒で停止します。", MessageType.Info);
            EditorGUILayout.LabelField("テスト再生方式", loop ? "ループ反復" : "1周期単発");
            if (!hasDevice)
            {
                EditorGUILayout.HelpBox("対応ゲームパッドを接続し、一度操作してください。", MessageType.Warning);
            }
            using (new EditorGUI.DisabledScope(!hasDevice || !ControllerRumblePreview.CanOutput || ControllerRumbleTimelinePreview.IsPlaying() || pattern == null))
            {
                if (GUILayout.Button("テスト振動を再生"))
                {
                    ControllerRumblePreview.Play(owner, pattern, duration, strength, loop);
                }
            }
            using (new EditorGUI.DisabledScope(!ControllerRumblePreview.IsPlayingFor(owner)))
            {
                if (GUILayout.Button("テスト振動を停止"))
                {
                    ControllerRumblePreview.Stop(owner);
                }
            }

            if (pattern != null)
            {
                ControllerRumblePreviewGraph.Draw(owner, pattern, duration, strength, m_lowColor, m_highColor, syncContext);
            }
        }

        /// <summary>
        /// ControllerRumblePatternインスタンスの値をSerializedPropertyへ転写します。
        /// </summary>
        internal static void CopyPatternToProperty(
            ControllerRumblePattern source,
            SerializedProperty destinationPatternProp,
            bool copyPriorityAndDistance)
        {
            if (source == null || destinationPatternProp == null)
            {
                return;
            }

            ControllerRumblePreset tempPreset = ScriptableObject.CreateInstance<ControllerRumblePreset>();
            try
            {
                tempPreset.Pattern.CopyFrom(source);
                SerializedObject tempSerialized = new SerializedObject(tempPreset);
                SerializedProperty sourceProp = tempSerialized.FindProperty("m_pattern");

                destinationPatternProp.FindPropertyRelative("m_toneBalance").floatValue =
                    sourceProp.FindPropertyRelative("m_toneBalance").floatValue;
                destinationPatternProp.FindPropertyRelative("m_punchStrength").floatValue =
                    sourceProp.FindPropertyRelative("m_punchStrength").floatValue;
                destinationPatternProp.FindPropertyRelative("m_punchDuration").floatValue =
                    sourceProp.FindPropertyRelative("m_punchDuration").floatValue;

                CopyMotorSettings(
                    sourceProp.FindPropertyRelative("m_lowStrength"),
                    sourceProp.FindPropertyRelative("m_lowCurve"),
                    sourceProp.FindPropertyRelative("m_lowProfile"),
                    destinationPatternProp.FindPropertyRelative("m_lowStrength"),
                    destinationPatternProp.FindPropertyRelative("m_lowCurve"),
                    destinationPatternProp.FindPropertyRelative("m_lowProfile"));

                CopyMotorSettings(
                    sourceProp.FindPropertyRelative("m_highStrength"),
                    sourceProp.FindPropertyRelative("m_highCurve"),
                    sourceProp.FindPropertyRelative("m_highProfile"),
                    destinationPatternProp.FindPropertyRelative("m_highStrength"),
                    destinationPatternProp.FindPropertyRelative("m_highCurve"),
                    destinationPatternProp.FindPropertyRelative("m_highProfile"));

                if (copyPriorityAndDistance)
                {
                    destinationPatternProp.FindPropertyRelative("m_priority").intValue =
                        sourceProp.FindPropertyRelative("m_priority").intValue;
                    destinationPatternProp.FindPropertyRelative("m_minDistance").floatValue =
                        sourceProp.FindPropertyRelative("m_minDistance").floatValue;
                    destinationPatternProp.FindPropertyRelative("m_maxDistance").floatValue =
                        sourceProp.FindPropertyRelative("m_maxDistance").floatValue;
                    destinationPatternProp.FindPropertyRelative("m_distanceCurve").animationCurveValue =
                        sourceProp.FindPropertyRelative("m_distanceCurve").animationCurveValue;
                }
            }
            finally
            {
                Object.DestroyImmediate(tempPreset);
            }
        }

        /// <summary>
        /// SerializedPropertyの現在値からベイク評価用のControllerRumbleMotorProfileインスタンスを生成します。
        /// </summary>
        private static ControllerRumbleMotorProfile CreateProfileFromProperty(SerializedProperty profileProp)
        {
            ControllerRumbleMotorProfile profile = new ControllerRumbleMotorProfile();
            float start = profileProp.FindPropertyRelative("m_startTime").floatValue;
            float end = profileProp.FindPropertyRelative("m_endTime").floatValue;
            profile.SetTimeWindow(start, end);

            ControllerRumbleEnvelopeMode mode = (ControllerRumbleEnvelopeMode)profileProp.FindPropertyRelative("m_envelopeMode").enumValueIndex;
            if (mode == ControllerRumbleEnvelopeMode.IMPACT)
            {
                profile.ConfigureImpact(
                    profileProp.FindPropertyRelative("m_attackTime").floatValue,
                    profileProp.FindPropertyRelative("m_holdTime").floatValue,
                    profileProp.FindPropertyRelative("m_decaySteepness").floatValue,
                    profileProp.FindPropertyRelative("m_tailFloor").floatValue);
            }
            else if (mode == ControllerRumbleEnvelopeMode.ADSR)
            {
                profile.ConfigureAdsr(
                    profileProp.FindPropertyRelative("m_attackTime").floatValue,
                    profileProp.FindPropertyRelative("m_decayTime").floatValue,
                    profileProp.FindPropertyRelative("m_sustainLevel").floatValue,
                    profileProp.FindPropertyRelative("m_releaseTime").floatValue,
                    profileProp.FindPropertyRelative("m_curveTension").floatValue);
            }
            else if (mode == ControllerRumbleEnvelopeMode.RAMP)
            {
                profile.ConfigureRamp(
                    profileProp.FindPropertyRelative("m_rampStartLevel").floatValue,
                    profileProp.FindPropertyRelative("m_rampEndLevel").floatValue,
                    profileProp.FindPropertyRelative("m_rampExponent").floatValue);
            }
            return profile;
        }

        /// <summary>
        /// 片方のモーターの基本強度・カーブ・プロファイル設定をもう片方のモーターへコピーします。
        /// </summary>
        private static void CopyMotorSettings(
            SerializedProperty srcStrength,
            SerializedProperty srcCurve,
            SerializedProperty srcProfile,
            SerializedProperty dstStrength,
            SerializedProperty dstCurve,
            SerializedProperty dstProfile)
        {
            if (srcStrength != null && dstStrength != null)
            {
                dstStrength.floatValue = srcStrength.floatValue;
            }
            if (srcCurve != null && dstCurve != null)
            {
                dstCurve.animationCurveValue = new AnimationCurve(srcCurve.animationCurveValue.keys);
            }
            if (srcProfile == null || dstProfile == null)
            {
                return;
            }

            dstProfile.FindPropertyRelative("m_isInitialized").boolValue = true;
            dstProfile.FindPropertyRelative("m_startTime").floatValue = srcProfile.FindPropertyRelative("m_startTime").floatValue;
            dstProfile.FindPropertyRelative("m_endTime").floatValue = srcProfile.FindPropertyRelative("m_endTime").floatValue;
            dstProfile.FindPropertyRelative("m_envelopeMode").enumValueIndex = srcProfile.FindPropertyRelative("m_envelopeMode").enumValueIndex;
            dstProfile.FindPropertyRelative("m_useCurveAsFilter").boolValue = srcProfile.FindPropertyRelative("m_useCurveAsFilter").boolValue;
            dstProfile.FindPropertyRelative("m_attackTime").floatValue = srcProfile.FindPropertyRelative("m_attackTime").floatValue;
            dstProfile.FindPropertyRelative("m_holdTime").floatValue = srcProfile.FindPropertyRelative("m_holdTime").floatValue;
            dstProfile.FindPropertyRelative("m_decaySteepness").floatValue = srcProfile.FindPropertyRelative("m_decaySteepness").floatValue;
            dstProfile.FindPropertyRelative("m_tailFloor").floatValue = srcProfile.FindPropertyRelative("m_tailFloor").floatValue;
            dstProfile.FindPropertyRelative("m_decayTime").floatValue = srcProfile.FindPropertyRelative("m_decayTime").floatValue;
            dstProfile.FindPropertyRelative("m_sustainLevel").floatValue = srcProfile.FindPropertyRelative("m_sustainLevel").floatValue;
            dstProfile.FindPropertyRelative("m_releaseTime").floatValue = srcProfile.FindPropertyRelative("m_releaseTime").floatValue;
            dstProfile.FindPropertyRelative("m_curveTension").floatValue = srcProfile.FindPropertyRelative("m_curveTension").floatValue;
            dstProfile.FindPropertyRelative("m_rampStartLevel").floatValue = srcProfile.FindPropertyRelative("m_rampStartLevel").floatValue;
            dstProfile.FindPropertyRelative("m_rampEndLevel").floatValue = srcProfile.FindPropertyRelative("m_rampEndLevel").floatValue;
            dstProfile.FindPropertyRelative("m_rampExponent").floatValue = srcProfile.FindPropertyRelative("m_rampExponent").floatValue;
            dstProfile.FindPropertyRelative("m_waveType").enumValueIndex = srcProfile.FindPropertyRelative("m_waveType").enumValueIndex;
            dstProfile.FindPropertyRelative("m_cycleCount").floatValue = srcProfile.FindPropertyRelative("m_cycleCount").floatValue;
            dstProfile.FindPropertyRelative("m_modulationDepth").floatValue = srcProfile.FindPropertyRelative("m_modulationDepth").floatValue;
            dstProfile.FindPropertyRelative("m_dutyCycle").floatValue = srcProfile.FindPropertyRelative("m_dutyCycle").floatValue;
            dstProfile.FindPropertyRelative("m_frequencyShift").floatValue = srcProfile.FindPropertyRelative("m_frequencyShift").floatValue;
            dstProfile.FindPropertyRelative("m_phaseOffset").floatValue = srcProfile.FindPropertyRelative("m_phaseOffset").floatValue;
        }

        /// <summary>
        /// 既存アセットのSerializedPropertyが未初期化の場合に既定値を補完します。
        /// </summary>
        private static void EnsureProfilePropertyInitialized(SerializedProperty motorProfile)
        {
            SerializedProperty initProp = motorProfile.FindPropertyRelative("m_isInitialized");
            SerializedProperty startProp = motorProfile.FindPropertyRelative("m_startTime");
            SerializedProperty endProp = motorProfile.FindPropertyRelative("m_endTime");
            if (initProp == null || startProp == null || endProp == null)
            {
                return;
            }
            if (initProp.boolValue && (endProp.floatValue > 0f || startProp.floatValue > 0f))
            {
                return;
            }

            initProp.boolValue = true;
            startProp.floatValue = 0f;
            endProp.floatValue = 1f;

            SerializedProperty steepness = motorProfile.FindPropertyRelative("m_decaySteepness");
            if (steepness != null && steepness.floatValue <= 0f)
            {
                steepness.floatValue = 2.5f;
            }
            SerializedProperty exponent = motorProfile.FindPropertyRelative("m_rampExponent");
            if (exponent != null && exponent.floatValue <= 0f)
            {
                exponent.floatValue = 2.0f;
            }
            SerializedProperty cycles = motorProfile.FindPropertyRelative("m_cycleCount");
            if (cycles != null && cycles.floatValue <= 0f)
            {
                cycles.floatValue = 4.0f;
            }
            SerializedProperty depth = motorProfile.FindPropertyRelative("m_modulationDepth");
            if (depth != null && depth.floatValue <= 0f)
            {
                depth.floatValue = 1.0f;
            }
            SerializedProperty duty = motorProfile.FindPropertyRelative("m_dutyCycle");
            if (duty != null && duty.floatValue <= 0f)
            {
                duty.floatValue = 0.5f;
            }
        }

        /// <summary>
        /// 指定した相対floatプロパティのスライダーを描画します。
        /// </summary>
        private static void DrawSlider(SerializedProperty parent, string relativeName, string label, string tooltip, float min, float max)
        {
            SerializedProperty prop = parent.FindPropertyRelative(relativeName);
            if (prop != null)
            {
                prop.floatValue = EditorGUILayout.Slider(new GUIContent(label, tooltip), prop.floatValue, min, max);
            }
        }

        /// <summary>
        /// 色付きの見出しラベルを描画します。
        /// </summary>
        private static void DrawHeading(string title, Color color)
        {
            Color oldColor = GUI.contentColor;
            GUI.contentColor = color;
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            GUI.contentColor = oldColor;
        }

        /// <summary>
        /// 0～1範囲のAnimationCurveフィールドを描画します。
        /// </summary>
        private static void DrawCurve(SerializedProperty property, string label, Color color)
        {
            if (property == null)
            {
                return;
            }
            EditorGUI.BeginChangeCheck();
            AnimationCurve curve = EditorGUILayout.CurveField(new GUIContent(label), property.animationCurveValue, color, m_curveRange);
            if (EditorGUI.EndChangeCheck())
            {
                property.animationCurveValue = curve;
            }
        }
    }
}
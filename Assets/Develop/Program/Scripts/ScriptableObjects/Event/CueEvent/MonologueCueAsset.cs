using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 連続して表示する独り言の情報です。
/// </summary>
[CreateAssetMenu(fileName = "MonologueCue", menuName = "Game/Gameplay/Cue/Monologue")]
public sealed class MonologueCueAsset : GameplayCueAsset
{
    // 表示順に並べた独り言
    [SerializeField, Header("独り言一覧")]
    private List<MonologueCuePage> m_pages = new() { new MonologueCuePage() };

    /// <summary> 独り言Cueの種類を取得します。 </summary>
    public override GameplayCueType CueType => GameplayCueType.MONOLOGUE;

    /// <summary> 固定時間による自動終了を無効にします。 </summary>
    public override float Duration => 0.0f;

    /// <summary> 表示ページ一覧を取得します。 </summary>
    public IReadOnlyList<MonologueCuePage> Pages => m_pages;

    /// <summary>
    /// 全ページの表示データを検証します。
    /// </summary>
    /// <param name="error">検証エラー。</param>
    /// <returns>true：有効。false：無効。</returns>
    public bool TryValidate(out string error)
    {
        if (m_pages == null || m_pages.Count == 0)
        {
            error = "独り言を1件以上登録してください。";
            return false;
        }

        for (int i = 0; i < m_pages.Count; ++i)
        {
            MonologueCuePage page = m_pages[i];
            if (page == null)
            {
                error = $"独り言 {i + 1} が未設定です。";
                return false;
            }

            if (!MonologueCueTextValidator.TryValidate(page.Text, out string reason))
            {
                error = $"独り言 {i + 1}: {reason}";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }
}

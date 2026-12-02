using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "RumbleDatabase", menuName = "Rumble/Rumble Database")]
public class RumbleDatabase : ScriptableObject
{
    [Serializable]
    public class RumbleData
    {
        [Tooltip("検索用のID名（Inspector上で好きな名前を直接入力できます）")]
        public string m_id;

        public RumbleCategory m_category = RumbleCategory.InGame;
        public GamepadRumbleAsset m_asset;

        [Range(0f, 1f)]
        public float m_baseStrength = 1f;

        public Rumble3DSettings m_spatialSettings = Rumble3DSettings.Default2D;
    }

    [SerializeField] private List<RumbleData> m_entries = new List<RumbleData>();

    // エディタ拡張（プルダウン表示）から登録一覧を読み取るためのプロパティ
    public IReadOnlyList<RumbleData> Entries => m_entries;

    private Dictionary<string, RumbleData> m_lookup;

    private void OnEnable()
    {
        m_lookup = null;
    }

    private void OnValidate()
    {
        for (int i = 0; i < m_entries.Count; i++)
        {
            if (m_entries[i] != null)
            {
                m_entries[i].m_spatialSettings.Validate();
            }
        }
        m_lookup = null;
    }

    /// <summary>
    /// 文字列IDから振動データを取得します。
    /// </summary>
    public RumbleData GetRumbleData(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        EnsureLookup();
        m_lookup.TryGetValue(id, out RumbleData data);
        return data;
    }

    /// <summary>
    /// 既存のenum（RumbleID）からもそのまま検索できるようにする互換メソッド。
    /// </summary>
    public RumbleData GetRumbleData(RumbleID id)
    {
        if (id == RumbleID.None) return null;
        return GetRumbleData(id.ToString());
    }

    /// <summary>
    /// 外部スクリプトから新しい振動データを追加・上書き登録します。
    /// </summary>
    public void Register(
        string id,
        GamepadRumbleAsset asset,
        RumbleCategory category = RumbleCategory.InGame,
        float baseStrength = 1f,
        Rumble3DSettings? spatialSettings = null)
    {
        if (string.IsNullOrEmpty(id) || asset == null)
        {
            Debug.LogWarning("RumbleDatabase: IDまたはAssetが空のため登録できません。");
            return;
        }

        Rumble3DSettings settings = spatialSettings ?? Rumble3DSettings.Default2D;
        settings.Validate();

        EnsureLookup();

        if (m_lookup.TryGetValue(id, out RumbleData existing))
        {
            existing.m_asset = asset;
            existing.m_category = category;
            existing.m_baseStrength = Mathf.Clamp01(baseStrength);
            existing.m_spatialSettings = settings;
        }
        else
        {
            RumbleData created = new RumbleData
            {
                m_id = id,
                m_asset = asset,
                m_category = category,
                m_baseStrength = Mathf.Clamp01(baseStrength),
                m_spatialSettings = settings
            };
            m_entries.Add(created);
            m_lookup[id] = created;
        }
    }

    /// <summary>
    /// 登録済みの振動データを削除します。
    /// </summary>
    public bool Unregister(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;

        m_entries.RemoveAll(e => e != null && e.m_id == id);
        if (m_lookup != null)
        {
            return m_lookup.Remove(id);
        }
        return false;
    }

    private void EnsureLookup()
    {
        if (m_lookup != null) return;

        m_lookup = new Dictionary<string, RumbleData>(m_entries.Count);
        for (int i = 0; i < m_entries.Count; i++)
        {
            RumbleData entry = m_entries[i];
            if (entry == null || string.IsNullOrEmpty(entry.m_id)) continue;
            m_lookup[entry.m_id] = entry;
        }
    }
}
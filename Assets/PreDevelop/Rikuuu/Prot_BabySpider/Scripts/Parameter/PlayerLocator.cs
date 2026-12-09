using UnityEngine;

public static class PlayerLocator
{
    // 取得するタグ名
    private const string PLAYER_TAG = "Player";

    // プレイヤーのTransform
    private static Transform m_playerTransform;

    // リセット時
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        // 前回のプレイの参照を消す
        m_playerTransform = null;
    }

    // プレイヤーのTransformを取得
    public static Transform GetPlayer()
    {
        // 参照が未取得または破棄済みの場合
        if (m_playerTransform == null)
        {
            // Tagで検索して保持する
            GameObject playerObject = 
                GameObject.FindGameObjectWithTag(PLAYER_TAG);
            m_playerTransform = 
                playerObject != null ? playerObject.transform : null;
        }

        return m_playerTransform;
    }
}

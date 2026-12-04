using UnityEngine;

/// <summary>
/// シーン上のオブジェクトをインスペクターから選択し、ラジアルブラーの発生源として登録するコンポーネント。
/// </summary>
[ExecuteAlways]
public class RadialBlurTargetController : MonoBehaviour
{
    /// <summary>ブラーの発生源とするシーン上のオブジェクト</summary>
    [Tooltip("ラジアルブラーの発生源（起点）にするシーン上のオブジェクトを指定します。")]
    [SerializeField] private Transform m_targetTransform;

    /// <summary>
    /// コンポーネント有効化時にターゲットを登録します。
    /// </summary>
    private void OnEnable()
    {
        ApplyTargetTransform();
    }

    /// <summary>
    /// コンポーネント無効化時にターゲット登録を解除します。
    /// </summary>
    private void OnDisable()
    {
        // 自身が登録したターゲットと一致している場合のみ解除する
        if (RadialBlurVolume.GetTargetTransform() == m_targetTransform)
        {
            RadialBlurVolume.SetTargetTransform(null);
        }
    }

    /// <summary>
    /// インスペクターで値が変更された際にターゲット設定を即座に反映します。
    /// </summary>
    private void OnValidate()
    {
        if (isActiveAndEnabled)
        {
            ApplyTargetTransform();
        }
    }

    /// <summary>
    /// 発生源のオブジェクトを動的に変更します。
    /// </summary>
    /// <param name="newTarget">新しく発生源にするオブジェクトのTransform。</param>
    public void SetTargetTransform(Transform newTarget)
    {
        m_targetTransform = newTarget;
        ApplyTargetTransform();
    }

    /// <summary>
    /// 現在設定されている発生源オブジェクトを取得します。
    /// </summary>
    /// <returns>現在設定されているTransform。</returns>
    public Transform GetTargetTransform()
    {
        return m_targetTransform;
    }

    /// <summary>
    /// 保持しているターゲットTransformをVolumeシステムへ反映します。
    /// </summary>
    private void ApplyTargetTransform()
    {
        RadialBlurVolume.SetTargetTransform(m_targetTransform);
    }
}
using UnityEngine;

/// <summary>
/// PlayerAnimationPresenterの表示設定を保持します。
/// </summary>
[CreateAssetMenu(
    fileName = "PlayerAnimationPresenterParameter",
    menuName = "Game/Parameters/Player/Animation Presenter")]
public sealed class PlayerAnimationPresenterParameterAsset : ScriptableObject
{
    [SerializeField, Min(0.0f)]
    private float m_moveSpeedDampTime = 0.1f;

    [SerializeField, Min(0.0f)]
    private float m_brakeAnimationMinimumSpeed = 3.0f;

    [SerializeField, Min(0.0f)]
    private float m_brakeAnimationDecelerationThreshold = 8.0f;

    [SerializeField, Range(-1.0f, 0.0f)]
    private float m_brakeAnimationDirectionDotThreshold = -0.3f;

    public float MoveSpeedDampTime =>
        Mathf.Max(0.0f, m_moveSpeedDampTime);

    public float BrakeAnimationMinimumSpeed =>
        Mathf.Max(0.0f, m_brakeAnimationMinimumSpeed);

    public float BrakeAnimationDecelerationThreshold =>
        Mathf.Max(0.0f, m_brakeAnimationDecelerationThreshold);

    public float BrakeAnimationDirectionDotThreshold =>
        Mathf.Clamp(
            m_brakeAnimationDirectionDotThreshold,
            -1.0f,
            0.0f);
}

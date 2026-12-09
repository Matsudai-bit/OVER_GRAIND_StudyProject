using UnityEngine;

[CreateAssetMenu(
    fileName = "ChildSpiderParameter", 
    menuName = "Game/Parameters/Boss/S2/ChildSpiderParameter")]
public class BabySpiderParameter : ScriptableObject
{
    [Header("ˆÚ“®")]
    // ˆÚ“®‘¬“x
    [SerializeField]
    private float m_moveSpeed = 3.0f;
    // 1•b‚ ‚½‚è‚Ì‰ñ“]Šp“x
    [SerializeField] 
    private float m_turnSpeed = 180.0f;

    [Header("”ÍˆÍ")]
    // ’ÇÕó‘Ô‘JˆÚ”ÍˆÍ
    [SerializeField]
    private float m_chaseRange = 5.0f;
    // ”š”­ó‘Ô‘JˆÚ”ÍˆÍ
    [SerializeField] 
    private float m_explodeRange = 2.5f;

    [Header("ŽžŠÔ")]
    // ”š”­‚Ü‚Å‚ÌƒJƒEƒ“ƒgƒ_ƒEƒ“ŽžŠÔ
    [SerializeField] 
    private float m_explodeCountTime = 1.0f;
    // ”š”­‚ÌUŒ‚”»’è‚ÌoŒ»ŽžŠÔ
    [SerializeField]
    private float m_explodeTime = 0.25f;

    public float MoveSpeed => m_moveSpeed;
    public float TurnSpeed => m_turnSpeed;
    public float ChaseRange => m_chaseRange;
    public float ExplodeRange => m_explodeRange;
    public float ExplodeCountTime => m_explodeCountTime;
    public float ExplodeTime => m_explodeTime;
}

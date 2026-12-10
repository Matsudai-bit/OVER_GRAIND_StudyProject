using UnityEngine;

[CreateAssetMenu(
    fileName = "ChildSpiderParameter",
    menuName = "Game/Parameters/Boss/S2/ChildSpiderParameter")]
public class BabySpiderParameter : ScriptableObject
{
    [Header("ˆÚ“®")]
    // ˆÚ“®‘¬“x
    [SerializeField]
    [Label("ˆÚ“®‘¬“x")]
    private float m_moveSpeed = 3.0f;
    // 1•b‚ ‚½‚è‚Ì‰ñ“]Šp“x
    [SerializeField]
    [Label("1•b‚ ‚½‚è‚Ì‰ñ“]Šp“x")]
    private float m_turnSpeed = 180.0f;

    [Header("”ÍˆÍ")]
    // ’ÇÕó‘Ô‘JˆÚ”ÍˆÍ
    [SerializeField]
    [Label("’ÇÕó‘Ô‚É‘JˆÚ‚·‚é‹——£")]
    private float m_chaseRange = 5.0f;
    // ”š”­ó‘Ô‘JˆÚ”ÍˆÍ
    [SerializeField]
    [Label("”š”­ó‘Ô‚É‘JˆÚ‚·‚é‹——£")]
    private float m_explodeRange = 2.5f;
    // ”š”­‚ÌUŒ‚”»’è‚Ì”ÍˆÍ
    [SerializeField]
    [Label("”š”­‚ÌUŒ‚”»’è‚Ì‘å‚«‚³")]
    private float m_explodeAttackRange = 5.0f;

    [Header("ŽžŠÔ")]
    // ”š”­‚Ü‚Å‚ÌƒJƒEƒ“ƒgƒ_ƒEƒ“ŽžŠÔ
    [SerializeField]
    [Label("”š”­‚Ü‚Å‚ÌƒJƒEƒ“ƒgƒ_ƒEƒ“ŽžŠÔ")]
    private float m_explodeCountTime = 1.0f;
    // ”š”­‚ÌUŒ‚”»’è‚ÌoŒ»ŽžŠÔ
    [SerializeField]
    [Label("”š”­‚ÌUŒ‚”»’è‚ªo‚Ä‚¢‚éŽžŠÔ")]
    private float m_explodeTime = 0.25f;

    public float MoveSpeed => m_moveSpeed;
    public float TurnSpeed => m_turnSpeed;

    public float ChaseRange => m_chaseRange;
    public float ExplodeRange => m_explodeRange;
    public float ExplodeAttackRange => m_explodeAttackRange;

    public float ExplodeCountTime => m_explodeCountTime;
    public float ExplodeTime => m_explodeTime;
}
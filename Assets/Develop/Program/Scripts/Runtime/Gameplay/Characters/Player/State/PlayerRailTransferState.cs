using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;

/// <summary>隣接レールへ跳び、到達時に滑走を再開します。</summary>
public sealed class PlayerRailTransferState : StateBase<PlayerStateMachineComponent>
{
    private readonly SplineRailInfo m_target;
    private float m_targetT;
    private readonly int m_direction;
    private readonly PlayerRailTransferParameters m_settings;
    private Vector3 m_startPosition;
    private Vector3 m_forward;
    private float m_speed;
    private float m_rideHeight;
    private float m_elapsed;
    private bool m_isTransitionPending;

    /// <summary>選択したレールと着地点を保持します。</summary>
    public PlayerRailTransferState(SplineRailInfo target, float targetT, int direction,
        PlayerRailTransferParameters settings)
    {
        m_target = target;
        m_targetT = targetT;
        m_direction = direction;
        m_settings = settings;
    }

    /// <summary>ジャンプを入力と同じ物理更新で開始します。</summary>
    protected override void OnStartState()
    {
        SplineGrindController grind = Owner.GrindController;
        m_startPosition = Owner.Motor.Position;
        m_forward = grind.GetTravelDirection();
        m_speed = grind.CurrentSpeed;
        m_rideHeight = grind.RideHeight;
        grind.StopGrind();
        Owner.Motor.BeginRailMotion();
        Owner.AnimationPresenter.PlayJumpAnimation(PlayerJumpAnimationType.RAIL);
        PlayerAudioActionUtility.PlaySequential(Owner, PlayerAudioActionID.RAIL_JUMPING);
        Owner.InputReader.SuppressJumpUntilRelease();
    }

    /// <summary>移動するレールを毎物理更新で評価し、弧を描いて移動します。</summary>
    protected override void OnFixedUpdate()
    {
        if (m_isTransitionPending) return;
        if (m_target == null || !m_target.isActiveAndEnabled || m_target.Container == null ||
            m_target.Container.Splines.Count == 0 || m_target.Container.Splines[0].Count < 2)
        {
            ExitToAir();
            return;
        }

        float deltaTime = Time.fixedDeltaTime;
        m_elapsed += deltaTime;
        float progress = Mathf.Clamp01(m_elapsed / m_settings.TransferDuration);
        using (var spline = new NativeSpline(m_target.Container.Splines[0],
            m_target.Container.transform.localToWorldMatrix))
        {
            Vector3 railPoint = spline.GetPointAtLinearDistance(m_targetT,
                m_speed * m_direction * deltaTime, out float nextT);
            m_targetT = nextT;
            Vector3 targetPosition = railPoint + Vector3.up * m_rideHeight;
            float lateralProgress = progress * progress * (3f - 2f * progress);
            Vector3 position = Vector3.Lerp(m_startPosition, targetPosition, lateralProgress) +
                Vector3.up * (Mathf.Sin(progress * Mathf.PI) * m_settings.JumpHeight);
            Vector3 tangent = (Vector3)spline.EvaluateTangent(m_targetT) * m_direction;
            if (tangent.sqrMagnitude > 0.01f) m_forward = tangent.normalized;
            if (!Owner.Motor.TryMoveAlongRail(position, m_forward, deltaTime,
                m_target.ForcesEscape, out _))
            {
                ExitToAir();
                return;
            }
        }

        if (progress < 1f) return;
        m_isTransitionPending = true;
        Owner.RequestRailStateChange<PlayerGrindingState>(m_target, m_targetT, m_direction, m_speed);
    }

    /// <summary>誘導移動とジャンプ演出を終了します。</summary>
    protected override void OnExitState()
    {
        Owner.Motor.EndRailMotion(m_forward * m_speed);
        Owner.AnimationPresenter.StopJumpAnimation();
        PlayerAudioActionUtility.StopSequential(Owner, PlayerAudioActionID.RAIL_JUMPING);
    }

    /// <summary>対象消失や障害物衝突時に通常の離脱へ移ります。</summary>
    private void ExitToAir()
    {
        m_isTransitionPending = true;
        Owner.RequestRailStateChange<PlayerRailExitingState>();
    }
}

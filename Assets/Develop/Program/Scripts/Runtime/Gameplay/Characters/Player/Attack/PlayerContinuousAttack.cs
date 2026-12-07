using UnityEngine;

/// <summary>地上・空中で共通の連続攻撃、速度消費、命中時の滞空を管理します。</summary>
public sealed class PlayerContinuousAttack
{
    private const float SPEED_DECAY_PER_SECOND = 8.0f;
    private const float SPEED_EPSILON = 0.01f;
    private readonly PlayerStateMachineComponent m_owner;
    private readonly bool m_isAirAttack;
    private float m_initialSpeed;
    private float m_remainingSpeed;
    private float m_hitTimer;
    private float m_airHitStopTimer;
    private Vector3 m_direction;
    private PlayerAirAttackAttachment m_airAttachment;
    private PlayerAirAttackPose m_airPose;

    /// <summary>Gets whether an air attack hit stop is still active.</summary>
    public bool IsAirHitStopping => m_isAirAttack && m_airHitStopTimer > 0.0f;

    /// <summary>攻撃の所有者と空中攻撃かどうかを保持します。</summary>
    public PlayerContinuousAttack(PlayerStateMachineComponent owner, bool isAirAttack)
    {
        m_owner = owner;
        m_isAirAttack = isAirAttack;
    }

    /// <summary>現在の速度で最初のダメージ判定まで攻撃を維持できるか調べます。</summary>
    /// <param name="owner">攻撃するプレイヤー。</param>
    /// <param name="isAirAttack">空中攻撃ならtrue。</param>
    /// <returns>true：ダメージ判定に到達できる。false：判定前に速度切れになる。</returns>
    public static bool CanReachFirstHitTick(
        PlayerStateMachineComponent owner,
        bool isAirAttack)
    {
        float deltaTime = Time.fixedDeltaTime;
        float initialSpeed = owner.Motor.HorizontalSpeed;
        if (deltaTime <= 0.0f || initialSpeed <= SPEED_EPSILON)
            return false;

        float baseHitsPerSecond = isAirAttack
            ? owner.AttackController.BaseHitsPerSecond
            : owner.BoostChargingParameterAsset.GetHitsPerSecond(owner.CurrentBoostRank);
        float remainingSpeed = initialSpeed;
        float hitTimer = 0.0f;

        // 実際の攻撃と同じ順序で減速と初回ヒット時刻を計算します。
        while (true)
        {
            remainingSpeed = Mathf.Max(0.0f,
                remainingSpeed - SPEED_DECAY_PER_SECOND * deltaTime);
            if (remainingSpeed <= SPEED_EPSILON)
                return false;

            float hitsPerSecond = baseHitsPerSecond *
                Mathf.Clamp01(remainingSpeed / initialSpeed);
            float interval = 1.0f / Mathf.Max(hitsPerSecond, 0.0001f);
            hitTimer += deltaTime;
            if (hitTimer >= interval)
                return true;
        }
    }

    /// <summary>速度と向きを保存し、攻撃判定とアニメーションを開始します。</summary>
    public void StartAttack()
    {
        m_remainingSpeed = m_owner.Motor.HorizontalSpeed;
        m_initialSpeed = Mathf.Max(m_remainingSpeed, SPEED_EPSILON);
        // 対象がいない場合、空中ではジャンプの慣性方向を引き継ぎます。
        m_direction = m_isAirAttack
            ? m_owner.Motor.HorizontalDirection
            : m_owner.Motor.FacingDirection;
        if (m_owner.AttackController.TryGetAssistedAttackTarget(m_owner.transform, m_owner.Motor.FacingDirection,
                m_isAirAttack, out Vector3 attackDirection, out Transform target, out Collider surface))
        {
            m_owner.Motor.AlignFacingToDirection(attackDirection);
            m_direction = attackDirection;
            // 入力を離して減速中でも進行方向を補正し、水平速度の大きさと垂直速度は維持します。
            Vector3 velocity = attackDirection * m_remainingSpeed;
            velocity.y = m_owner.Motor.VerticalVelocity;
            m_owner.Motor.SetWorldVelocity(velocity);
            if (m_isAirAttack && m_owner.TryGetComponent(out m_airPose))
                m_airPose.BeginAim(target, surface, m_owner.AttackController.AirMaxPitch);
        }
        else if (m_isAirAttack)
        {
            m_owner.Motor.AlignFacingToDirection(m_direction);
        }
        m_hitTimer = 0.0f;
        m_airHitStopTimer = 0.0f;
        if (m_isAirAttack)
        {
            m_airAttachment = new PlayerAirAttackAttachment(m_owner);
            m_owner.AttackController.ContinuousAttackHit += m_airAttachment.AttachToTarget;
            m_owner.AnimationPresenter.PlayAerialAttackingAnimation();
        }

        AttackPowerSourceRegistry.Register(
            m_owner.transform,
            GetAttackPowerType());
        m_owner.AttackController.EnableContinuousAttackHitboxes();
        m_owner.SetSpeedDisplayOverride(m_remainingSpeed);
    }

    /// <summary>速度を消費しながら移動と連続ヒットを更新します。</summary>
    /// <param name="deltaTime">物理更新の間隔。</param>
    /// <returns>true：攻撃継続。false：入力解除または速度切れで終了。</returns>
    public bool UpdateAttack(float deltaTime)
    {
        if (!m_owner.InputReader.IsAttackHeld) return false;
        m_remainingSpeed = Mathf.Max(0.0f, m_remainingSpeed - SPEED_DECAY_PER_SECOND * deltaTime);
        if (m_remainingSpeed <= SPEED_EPSILON) return false;

        if (m_airPose != null)
        {
            if (m_owner.Monitor.IsGrounded && m_owner.Motor.VerticalVelocity <= 0f && m_owner.Monitor.HasGroundSupport())
                m_airPose.RestorePose();
            else
                m_airPose.UpdateAim();
        }

        AttackPowerSourceRegistry.Register(
            m_owner.transform,
            GetAttackPowerType());

        if (!m_isAirAttack) UpdateMovement(deltaTime);
        m_owner.SetSpeedDisplayOverride(m_remainingSpeed);
        // 地上攻撃はブースト残量に応じた頻度を引き継ぎ、空中攻撃は従来の頻度を使用します。
        float baseHitsPerSecond = m_isAirAttack
            ? m_owner.AttackController.BaseHitsPerSecond
            : m_owner.BoostChargingParameterAsset.GetHitsPerSecond(m_owner.CurrentBoostRank);
        float hitsPerSecond = baseHitsPerSecond *
            Mathf.Clamp01(m_remainingSpeed / m_initialSpeed);
        float interval = 1.0f / Mathf.Max(hitsPerSecond, 0.0001f);
        m_hitTimer += deltaTime;
        while (m_hitTimer >= interval)
        {
            m_hitTimer -= interval;
            AttackPowerType attackPowerType = GetAttackPowerType();

            bool hasHit;
            using (AttackPowerContext.Begin(attackPowerType))
            using (AttackHitTickContext.Begin())
            {
                hasHit = m_owner.AttackController.ApplyContinuousHitTick();
            }

            if (hasHit && m_isAirAttack)
                m_airHitStopTimer = m_owner.AttackController.AirHitStopDuration;
        }

        // 衝突で実速度がゼロになっても、残り速度を使って接触位置を維持します。
        // 吸着中は通常の移動・減速・押し出しを行いません。
        if (m_airAttachment != null && m_airAttachment.UpdateAttachment(deltaTime)) return true;
        if (m_isAirAttack) UpdateMovement(deltaTime);

        // 空振り中も緩やかに落下し、命中時はさらに滞空時間を延ばします。
        if (m_isAirAttack)
        {
            float fallSpeed = m_owner.AttackController.AirAttackFallSpeed;
            if (m_airHitStopTimer > 0.0f)
                fallSpeed = Mathf.Min(fallSpeed, m_owner.AttackController.AirHitFallSpeed);
            m_owner.Motor.LimitAttackFallSpeed(fallSpeed);
            m_airHitStopTimer = Mathf.Max(0.0f, m_airHitStopTimer - deltaTime);
        }

        if (!m_isAirAttack &&
            m_owner.AttackController.TryGetMaxMovementBlockerPenetration(
                out Vector3 direction,
                out float distance))
        {
            // 完全に分離させると次の攻撃が届かなくなるため、浅い接触を残します。
            float correctionDistance = Mathf.Max(
                0.0f, distance - m_owner.AttackController.AttackContactOverlap);
            m_owner.Motor.ResolvePenetration(direction, correctionDistance);
        }
        return true;
    }

    /// <summary>
    /// 攻撃中の移動を更新します。
    /// 空中攻撃では垂直速度へ干渉しない空中専用Motor APIを使用します。
    /// </summary>
    /// <param name="deltaTime">
    /// 物理更新時間。
    /// </param>
    private void UpdateMovement(
        float deltaTime)
    {
        PlayerMoveParameters normalParameters =
            m_owner.MovementParameterAsset
                .CreateMoveParameters();

        float decelerationMultiplier =
            Mathf.Max(
                m_owner.MovementParameterAsset
                    .AttackDecelerationMultiplier,
                1.0f);

        PlayerMoveParameters attackParameters =
            new PlayerMoveParameters(
                normalParameters.MaxMoveSpeed,
                normalParameters.TimeToMaxSpeed,
                normalParameters.TimeToStop *
                    decelerationMultiplier,
                normalParameters.RotationSpeed);

        // インタラクト対象への命中中は前進を止める
        if (AttackMovementBlockRegistry.IsBlocked(
                m_owner.transform))
        {
            if (m_isAirAttack)
            {
                m_owner.Motor.MoveAirAtFixedWorldDirection(
                    m_direction,
                    0.0f,
                    0.0f,
                    deltaTime);
            }
            else
            {
                m_owner.Motor.MoveAtFixedWorldDirection(
                    m_direction,
                    0.0f,
                    0.0f,
                    deltaTime,
                    applyObstacleAvoidance: false);
            }

            return;
        }

        if (!m_owner.InputReader.HasMoveInput)
        {
            if (m_isAirAttack)
            {
                // 空中ではXZだけを減速し、現在のY速度を維持する
                m_owner.Motor.DecelerateAirHorizontal(
                    attackParameters,
                    deltaTime);
            }
            else
            {
                m_owner.Motor.Decelerate(
                    attackParameters,
                    deltaTime);
            }

            return;
        }

        float speed =
            m_remainingSpeed;

        if (m_owner.AttackController.IsHittingAnyTarget())
        {
            speed *=
                m_owner.MovementParameterAsset
                    .AttackHitMovementSpeedMultiplier;
        }

        if (m_isAirAttack)
        {
            // 空中攻撃ではGround判定や斜面補正を通さず、
            // レール離脱・ジャンプ由来のY速度をそのまま維持する
            m_owner.Motor.MoveAirAtFixedWorldDirection(
                m_direction,
                speed,
                0.0f,
                deltaTime);
        }
        else
        {
            m_owner.Motor.MoveAtFixedWorldDirection(
                m_direction,
                speed,
                0.0f,
                deltaTime,
                applyObstacleAvoidance: false);
        }
    }

    /// <summary>攻撃判定とアニメーション、速度表示の上書きを終了します。</summary>
    public void StopAttack()
    {
        if (m_airPose != null) m_airPose.RestorePose();
        if (m_airAttachment != null)
        {
            m_owner.AttackController.ContinuousAttackHit -= m_airAttachment.AttachToTarget;
            m_airAttachment.Detach();
            m_airAttachment = null;
        }
        if (m_isAirAttack)
        {
            m_owner.AnimationPresenter.StopAerialAttackingAnimation();
        }
        m_owner.AttackController.DisableAttackHitboxes();
        AttackPowerSourceRegistry.Unregister(m_owner.transform);
        m_owner.ClearSpeedDisplayOverride();
        m_airHitStopTimer = 0.0f;
    }

    /// <summary>現在の攻撃条件から威力種別を取得します。</summary>
    /// <returns>地上でブースト残量がある場合はCHARGED、それ以外はNORMAL。</returns>
    private AttackPowerType GetAttackPowerType()
    {
        return !m_isAirAttack && m_owner.SuspendedBoostGaugeRate > 0.0f
            ? AttackPowerType.CHARGED
            : AttackPowerType.NORMAL;
    }
}

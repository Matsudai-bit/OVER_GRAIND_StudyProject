            m_isRailDashActive = false;
            m_charge = new PlayerRailGrindCharge(parameters, controller.CurrentSpeed, Owner.BoostChargingParameterAsset);
            Owner.VGaugePlaceModel.SetChargingRate(0.0f);
        }

        if (m_charge == null) return;
        if (!input.IsVBoostHeld)
        {
            input.ConsumeVBoostReleased();
            if (m_charge.ChargeRate < Owner.BoostChargingParameterAsset.MinBoostChargeRate)
            {
                DiscardIncompleteRailCharge();
                return;
            }
            m_speedBeforeCharge = m_charge.StartSpeed;
            controller.SetGrindSpeed(GetRailDashSpeed(m_charge.ChargeRate));
            Owner.CarriedBoostGaugeRate = m_charge.ChargeRate;
            Owner.SuspendedBoostGaugeRate = m_charge.ChargeRate;
            Owner.VGaugePlaceModel.EndCharging();
            Owner.SetBoostGaugeDepletionRate(1.0f / parameters.DashDuration);
            Owner.VGaugePlaceModel.SetGaugeRate(m_charge.ChargeRate);
            Owner.IsBoostSuspended = true;
            m_isRailDashActive = true;
            m_charge = null;
            return;
        }

        m_charge.UpdateCharge(controller, Time.fixedDeltaTime);
        Owner.VGaugePlaceModel.SetChargingRate(m_charge.ChargeRate);
        Owner.VGaugePlaceModel.SetGaugeRate(m_charge.ChargeRate);
    }

    /// <summary>共通のブースト開始閾値に満たないレールチャージを破棄します。</summary>
    private void DiscardIncompleteRailCharge()
    {
        Owner.GrindController.SetGrindSpeed(m_charge.StartSpeed);
        Owner.CarriedBoostGaugeRate = 0.0f;
        Owner.SuspendedBoostGaugeRate = 0.0f;
        Owner.VGaugePlaceModel.SetChargingRate(0.0f);
        Owner.VGaugePlaceModel.EndCharging();
        Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
        m_charge = null;
    }

    /// <summary>現在のチャージランクに対応する初期ブースト速度を取得します。</summary>
    private float GetRailDashSpeed(float rate)
    {
        PlayerBoostRank rank = Owner.BoostChargingParameterAsset.GetBoostRank(rate);
        return Owner.BoostChargingParameterAsset.CreateInitialBoostParameters(
            rank, Owner.VBoostMovementParameterAsset).MaxMoveSpeed;
    }

    /// <summary>レールダッシュのゲージ残量を同期し、ランクに応じた速度を更新します。</summary>
    private void UpdateRailDashGauge()
    {
        if (!m_isRailDashActive || !Owner.GrindController.IsGrinding) return;

        // 残量はPlayerStateMachineComponentの共通更新で消費されます。
        Owner.CarriedBoostGaugeRate = Owner.SuspendedBoostGaugeRate;
        if (Owner.SuspendedBoostGaugeRate > 0.0f)
        {
            Owner.GrindController.SetGrindSpeed(GetRailDashSpeed(Owner.SuspendedBoostGaugeRate));
            return;
        }

        m_isRailDashActive = false;
        Owner.GrindController.SetGrindSpeed(m_speedBeforeCharge);
    }

    /// <summary>保持中のチャージ量をレール接線方向のブーストダッシュへ引き継ぎます。</summary>
    /// <param name="direction">レール上の進行方向。</param>
    private void CompleteChargeDash(Vector3 direction)
    {
        Owner.BoostDashDirection = direction;
        Owner.CarriedBoostGaugeRate = m_charge.ChargeRate;
        Owner.SuspendedBoostGaugeRate = m_charge.ChargeRate;
        Owner.VGaugePlaceModel.EndCharging();
        Owner.IsBoostSuspended = false;
        Owner.InputReader.ConsumeVBoostReleased();
        m_charge = null;
    }

    /// <summary>
    /// ForcesEscapeが無効なレールの走行中に、
    /// PlayerのCapsuleColliderを一時的に無効化します。
    /// </summary>
    private void DisablePlayerCapsuleCollider()
    {
        if (m_disabledPlayerCapsuleCollider != null)
        {
            return;
        }

        if (!Owner.gameObject.TryGetComponent(
                out CapsuleCollider capsuleCollider) ||
            !capsuleCollider.enabled)
        {
            return;
        }

        m_disabledPlayerCapsuleCollider =
            capsuleCollider;

        m_disabledPlayerCapsuleCollider.enabled =
            false;
    }

    /// <summary>
    /// グラインド中に無効化したPlayerのCapsuleColliderを復元します。
    /// </summary>
    private void RestorePlayerCapsuleCollider()
    {
        if (m_disabledPlayerCapsuleCollider == null)
        {
            return;
        }

        m_disabledPlayerCapsuleCollider.enabled =
            true;

        m_disabledPlayerCapsuleCollider =
            null;
    }
}

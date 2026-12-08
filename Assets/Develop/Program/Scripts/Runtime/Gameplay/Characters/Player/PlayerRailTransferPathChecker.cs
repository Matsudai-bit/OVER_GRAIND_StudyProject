using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>飛び移り予定経路をPlayerのCapsule形状で事前検査します。</summary>
public static class PlayerRailTransferPathChecker
{
    /// <summary>予定する飛び移り経路に障害物がないか確認します。</summary>
    /// <param name="grind">搭乗中のレール制御。</param>
    /// <param name="target">飛び移り先レール。</param>
    /// <param name="targetT">飛び移り先の開始位置。</param>
    /// <param name="direction">飛び移り先の進行方向。</param>
    /// <param name="settings">軌道と障害物Layerの設定。</param>
    /// <returns>true：経路が空いている。false：障害物または判定不能。</returns>
    public static bool IsClear(SplineGrindController grind, SplineRailInfo target,
        float targetT, int direction, PlayerRailTransferParameters settings)
    {
        CapsuleCollider capsule = grind.GetComponent<CapsuleCollider>();
        if (capsule == null || capsule.direction != 1 || target == null || target.Container == null)
            return false;

        Transform player = grind.transform;
        Vector3 scale = capsule.transform.lossyScale;
        float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(capsule.height * Mathf.Abs(scale.y), radius * 2f);
        float sphereOffset = Mathf.Max(0f, height * 0.5f - radius);
        Vector3 start = player.position;
        Vector3 centerOffset = capsule.transform.TransformPoint(capsule.center) - start;
        Vector3 previous = start;
        float positionT = targetT;
        int steps = Mathf.Max(1, Mathf.CeilToInt(settings.TransferDuration / Time.fixedDeltaTime));
        Physics.SyncTransforms();

        using (var spline = new NativeSpline(target.Container.Splines[0],
            target.Container.transform.localToWorldMatrix))
        {
            for (int step = 1; step <= steps; step++)
            {
                Vector3 railPoint = spline.GetPointAtLinearDistance(positionT,
                    grind.CurrentSpeed * direction * Time.fixedDeltaTime, out float nextT);
                positionT = nextT;
                float progress = Mathf.Clamp01(step * Time.fixedDeltaTime / settings.TransferDuration);
                float lateralProgress = progress * progress * (3f - 2f * progress);
                Vector3 next = Vector3.Lerp(start, railPoint + Vector3.up * grind.RideHeight,
                    lateralProgress) + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * settings.JumpHeight);

                Vector3 movement = next - previous;
                float distance = movement.magnitude;
                if (distance > 0f)
                {
                    Vector3 center = previous + centerOffset;
                    RaycastHit[] hits = Physics.CapsuleCastAll(
                        center + Vector3.up * sphereOffset, center - Vector3.up * sphereOffset,
                        radius, movement / distance, distance, settings.ObstacleLayers,
                        QueryTriggerInteraction.Ignore);
                    foreach (RaycastHit hit in hits)
                    {
                        if (hit.collider != null && !hit.collider.transform.IsChildOf(player))
                            return false;
                    }
                }

                Vector3 nextCenter = next + centerOffset;
                Collider[] overlaps = Physics.OverlapCapsule(
                    nextCenter + Vector3.up * sphereOffset,
                    nextCenter - Vector3.up * sphereOffset,
                    radius, settings.ObstacleLayers, QueryTriggerInteraction.Ignore);
                foreach (Collider overlap in overlaps)
                {
                    if (overlap != null && !overlap.transform.IsChildOf(player))
                        return false;
                }
                previous = next;
            }
        }
        return true;
    }
}

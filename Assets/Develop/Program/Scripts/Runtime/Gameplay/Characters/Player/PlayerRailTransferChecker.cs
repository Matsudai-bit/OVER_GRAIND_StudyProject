using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;

/// <summary>現在の進行方向と入力側にある並走レールを探します。</summary>
public static class PlayerRailTransferChecker
{
    /// <summary>入力側で最も近い有効なレールを取得します。</summary>
    /// <returns>true：候補あり。false：候補なし。</returns>
    public static bool TryFind(SplineGrindController grind, PlayerRailTransferParameters settings,
        float horizontalInput, out SplineRailInfo target, out float targetT, out int targetDirection)
    {
        target = null;
        targetT = 0f;
        targetDirection = 1;
        SplineRailInfo source = grind.CurrentRail;
        if (source == null || source.Container == null) return false;

        Vector3 forward = Vector3.ProjectOnPlane(grind.GetTravelDirection(), Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) return false;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 sourcePoint = source.Container.EvaluatePosition(grind.CurrentPositionT);
        float bestDistance = settings.SearchDistance;

        foreach (SplineRailInfo rail in SplineRailInfo.ActiveRails)
        {
            if (rail == null || rail == source || !rail.isActiveAndEnabled ||
                rail.Container == null ||
                rail.Container.Splines.Count == 0 || rail.Container.Splines[0].Count < 2 ||
                !grind.CanStartGrind(rail)) continue;

            using (var spline = new NativeSpline(rail.Container.Splines[0],
                rail.Container.transform.localToWorldMatrix))
            {
                SplineUtility.GetNearestPoint(spline,
                    new float3(sourcePoint.x, sourcePoint.y, sourcePoint.z),
                    out float3 nearest, out float t, settings.SampleCount);
                Vector3 point = nearest;
                Vector3 offset = point - sourcePoint;
                float side = Vector3.Dot(offset, right) * Mathf.Sign(horizontalInput);
                if (side <= 0f || Mathf.Abs(offset.y) > settings.MaxHeightDifference) continue;
                float horizontalDistance = Vector3.ProjectOnPlane(offset, Vector3.up).magnitude;
                if (horizontalDistance > bestDistance) continue;
                Vector3 tangent = Vector3.ProjectOnPlane((Vector3)spline.EvaluateTangent(t), Vector3.up).normalized;
                float alignment = Vector3.Dot(tangent, forward);
                if (Mathf.Abs(alignment) < settings.MinParallelDot) continue;
                target = rail;
                targetT = t;
                targetDirection = alignment >= 0f ? 1 : -1;
                bestDistance = horizontalDistance;
            }
        }
        return target != null;
    }
}

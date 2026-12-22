using UnityEngine;

/// <summary>
/// 用中心射线与 y=0 的解析交点确定待操作格，不依赖地面碰撞体。
/// Vector2Int.x 是格 X，Vector2Int.y 是格 Z。
/// </summary>
public static class CellTargeting
{
    private const float DownwardEpsilon = 0.000001f;

    public static bool TryGetCell(
        Camera camera,
        GameConfig config,
        out Vector2Int cell,
        out Vector3 hitPoint,
        out float distance)
    {
        cell = default;
        hitPoint = default;
        distance = 0f;

        if (camera == null || config == null) return false;

        Vector3 origin = camera.transform.position;
        Vector3 direction = camera.transform.forward;

        // 只有朝下的射线才能和脚下的水平面相交。
        if (direction.y >= -DownwardEpsilon) return false;

        float t = -origin.y / direction.y;
        if (t <= 0f || float.IsNaN(t) || float.IsInfinity(t)) return false;

        hitPoint = origin + direction * t;
        cell = new Vector2Int(Mathf.FloorToInt(hitPoint.x), Mathf.FloorToInt(hitPoint.z));
        distance = t;

        if (!config.IsInside(cell)) return false;
        if (distance > config.operationRange) return false;

        return true;
    }
}

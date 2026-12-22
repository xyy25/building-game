using System;
using UnityEngine;

[Serializable]
public sealed class GameConfig
{
    [Tooltip("可操作格的 X、Z 方向数量，默认 (2, 2)。")]
    public Vector2Int mapSize = new Vector2Int(2, 2);

    [Tooltip("玩家出生格的 (X, Z) 坐标，必须在地图范围内。")]
    public Vector2Int playerSpawnCell = Vector2Int.zero;

    [Tooltip("开局持有的金币。")]
    [Min(1)] public int initialCoins = 180;

    [Tooltip("每次建造消耗的金币。")]
    [Min(0)] public int buildCost = 60;

    [Tooltip("每次拆除返还的金币。")]
    [Min(0)] public int demolishRefund = 30;

    [Tooltip("相机中心射线交点到相机的最大有效距离。")]
    [Min(0f)] public float operationRange = 3f;

    public int Width => Mathf.Max(1, mapSize.x);
    public int Depth => Mathf.Max(1, mapSize.y);

    public bool IsInside(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < Width && cell.y >= 0 && cell.y < Depth;
    }

    public GameConfig Clone()
    {
        return (GameConfig)MemberwiseClone();
    }

    // Inspector 和运行入口共用这一套边界处理，避免非法配置进入状态模型。
    public void Sanitize()
    {
        mapSize = new Vector2Int(Mathf.Max(1, mapSize.x), Mathf.Max(1, mapSize.y));
        initialCoins = Mathf.Max(1, initialCoins);
        buildCost = Mathf.Max(0, buildCost);
        demolishRefund = Mathf.Max(0, demolishRefund);

        if (float.IsNaN(operationRange) || float.IsInfinity(operationRange))
            operationRange = 3f;
        else
            operationRange = Mathf.Max(0f, operationRange);

        playerSpawnCell = new Vector2Int(
            Mathf.Clamp(playerSpawnCell.x, 0, Width - 1),
            Mathf.Clamp(playerSpawnCell.y, 0, Depth - 1));
    }
}

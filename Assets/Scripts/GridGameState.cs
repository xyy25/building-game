using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 只负责金币和格占用状态，不依赖场景对象，便于单独验证规则。
/// 每格保存一个建筑数量，为以后一格多种建筑预留；当前建造入口保证每格最多一个。
/// </summary>
public sealed class GridGameState
{
    private readonly GameConfig _config;
    private readonly Dictionary<Vector2Int, int> _buildingCounts = new Dictionary<Vector2Int, int>();
    private int _coins;

    public GridGameState(GameConfig config)
    {
        _config = config;
        Reset();
    }

    public int Coins => _coins;

    public int GetBuildingCount(Vector2Int cell)
    {
        return _buildingCounts.TryGetValue(cell, out int count) ? count : 0;
    }

    public bool IsOccupied(Vector2Int cell)
    {
        return GetBuildingCount(cell) > 0;
    }

    public bool CanBuild(Vector2Int cell)
    {
        return _config.IsInside(cell) && !IsOccupied(cell) && _coins >= _config.buildCost;
    }

    public bool CanDemolish(Vector2Int cell)
    {
        return _config.IsInside(cell) && IsOccupied(cell);
    }

    public bool TryBuild(Vector2Int cell)
    {
        if (!CanBuild(cell)) return false;

        _coins -= _config.buildCost;
        _buildingCounts[cell] = 1;
        return true;
    }

    public bool TryDemolish(Vector2Int cell, out int refund)
    {
        refund = 0;
        if (!CanDemolish(cell)) return false;

        _buildingCounts.Remove(cell);
        _coins += _config.demolishRefund;
        refund = _config.demolishRefund;
        return true;
    }

    public void Reset()
    {
        _coins = _config.initialCoins;
        _buildingCounts.Clear();
    }
}

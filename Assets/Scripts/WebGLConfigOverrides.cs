using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 解析 WebGL 页面地址中的初始配置覆盖值。只解析白名单参数，非法项忽略并保留 Inspector 基线。
/// </summary>
public static class WebGLConfigOverrides
{
    // URL 可能被任意编辑；这些上限只限制来自 Query 的覆盖值，避免异常输入带来数值或精度问题。
    private const int MaxMapDimension = 256;
    private const int MaxMoneyValue = 1000000000;
    private const float MaxOperationRangeValue = 100000f;

    public static bool ApplyFromUrl(GameConfig target, string url)
    {
        if (target == null || string.IsNullOrEmpty(url)) return false;

        string query = ExtractQuery(url);
        if (string.IsNullOrEmpty(query)) return false;

        bool hasMapSize = false;
        Vector2Int mapSize = default(Vector2Int);
        bool hasSpawnCell = false;
        Vector2Int spawnCell = default(Vector2Int);
        bool hasInitialCoins = false;
        int initialCoins = 0;
        bool hasBuildCost = false;
        int buildCost = 0;
        bool hasDemolishRefund = false;
        int demolishRefund = 0;
        bool hasOperationRange = false;
        float operationRange = 0f;

        HashSet<string> seenKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string rawPair in query.Split('&'))
        {
            if (rawPair.Length == 0) continue;

            int equalsIndex = rawPair.IndexOf('=');
            string rawKey = equalsIndex < 0 ? rawPair : rawPair.Substring(0, equalsIndex);
            string rawValue = equalsIndex < 0 ? string.Empty : rawPair.Substring(equalsIndex + 1);
            string key = DecodeQueryComponent(rawKey);
            string value = DecodeQueryComponent(rawValue);
            if (key == null || value == null || !IsKnownKey(key)) continue;

            if (!seenKeys.Add(key))
            {
                WarnIgnored(key, "参数重复，只采用第一次出现的值");
                continue;
            }

            switch (key)
            {
                case "MapSize":
                    if (TryParseIntPair(value, out Vector2Int parsedMapSize) &&
                        IsInsideRange(parsedMapSize.x, 1, MaxMapDimension) &&
                        IsInsideRange(parsedMapSize.y, 1, MaxMapDimension))
                    {
                        hasMapSize = true;
                        mapSize = parsedMapSize;
                    }
                    else WarnIgnored(key, "需要两个 1～" + MaxMapDimension + " 的整数，例如 4,4");
                    break;

                case "PlayerSpawnCell":
                    if (TryParseIntPair(value, out Vector2Int parsedSpawnCell))
                    {
                        hasSpawnCell = true;
                        spawnCell = parsedSpawnCell;
                    }
                    else WarnIgnored(key, "需要两个整数，例如 1,2");
                    break;

                case "InitialCoins":
                    if (TryParseInt(value, out int parsedInitialCoins) &&
                        IsInsideRange(parsedInitialCoins, 1, MaxMoneyValue))
                    {
                        hasInitialCoins = true;
                        initialCoins = parsedInitialCoins;
                    }
                    else WarnIgnored(key, "需要 1～" + MaxMoneyValue + " 的整数");
                    break;

                case "BuildCost":
                    if (TryParseInt(value, out int parsedBuildCost) &&
                        IsInsideRange(parsedBuildCost, 0, MaxMoneyValue))
                    {
                        hasBuildCost = true;
                        buildCost = parsedBuildCost;
                    }
                    else WarnIgnored(key, "需要 0～" + MaxMoneyValue + " 的整数");
                    break;

                case "DemolishRefund":
                    if (TryParseInt(value, out int parsedDemolishRefund) &&
                        IsInsideRange(parsedDemolishRefund, 0, MaxMoneyValue))
                    {
                        hasDemolishRefund = true;
                        demolishRefund = parsedDemolishRefund;
                    }
                    else WarnIgnored(key, "需要 0～" + MaxMoneyValue + " 的整数");
                    break;

                case "OperationRange":
                    if (TryParseFloat(value, out float parsedOperationRange) &&
                        !float.IsNaN(parsedOperationRange) && !float.IsInfinity(parsedOperationRange) &&
                        parsedOperationRange >= 0f && parsedOperationRange <= MaxOperationRangeValue)
                    {
                        hasOperationRange = true;
                        operationRange = parsedOperationRange;
                    }
                    else WarnIgnored(key, "需要 0～" + MaxOperationRangeValue + " 的有限浮点数");
                    break;
            }
        }

        // 出生格依赖最终地图尺寸：MapSize 覆盖生效时按新尺寸校验，越界则忽略出生格覆盖。
        int finalWidth = hasMapSize ? mapSize.x : target.Width;
        int finalDepth = hasMapSize ? mapSize.y : target.Depth;
        if (hasSpawnCell && !(spawnCell.x >= 0 && spawnCell.x < finalWidth && spawnCell.y >= 0 && spawnCell.y < finalDepth))
        {
            WarnIgnored("PlayerSpawnCell", "坐标超出最终地图范围");
            hasSpawnCell = false;
        }

        List<string> applied = new List<string>();
        if (hasMapSize)
        {
            target.mapSize = mapSize;
            applied.Add(string.Format(CultureInfo.InvariantCulture, "MapSize=({0},{1})", mapSize.x, mapSize.y));
        }
        if (hasSpawnCell)
        {
            target.playerSpawnCell = spawnCell;
            applied.Add(string.Format(CultureInfo.InvariantCulture, "PlayerSpawnCell=({0},{1})", spawnCell.x, spawnCell.y));
        }
        if (hasInitialCoins)
        {
            target.initialCoins = initialCoins;
            applied.Add(string.Format(CultureInfo.InvariantCulture, "InitialCoins={0}", initialCoins));
        }
        if (hasBuildCost)
        {
            target.buildCost = buildCost;
            applied.Add(string.Format(CultureInfo.InvariantCulture, "BuildCost={0}", buildCost));
        }
        if (hasDemolishRefund)
        {
            target.demolishRefund = demolishRefund;
            applied.Add(string.Format(CultureInfo.InvariantCulture, "DemolishRefund={0}", demolishRefund));
        }
        if (hasOperationRange)
        {
            target.operationRange = operationRange;
            applied.Add(string.Format(CultureInfo.InvariantCulture, "OperationRange={0}", operationRange));
        }

        if (applied.Count == 0) return false;

        Debug.Log("[BuildingGame] 已应用 WebGL URL 配置覆盖：" + string.Join(", ", applied.ToArray()));
        return true;
    }

    public static void LogEffectiveConfig(GameConfig config)
    {
        if (config == null) return;

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[BuildingGame] WebGL 生效初始配置：MapSize=({0},{1}), PlayerSpawnCell=({2},{3}), InitialCoins={4}, BuildCost={5}, DemolishRefund={6}, OperationRange={7}",
            config.mapSize.x, config.mapSize.y, config.playerSpawnCell.x, config.playerSpawnCell.y,
            config.initialCoins, config.buildCost, config.demolishRefund, config.operationRange));
    }

    private static bool IsKnownKey(string key)
    {
        return key == "MapSize" || key == "PlayerSpawnCell" || key == "InitialCoins" ||
               key == "BuildCost" || key == "DemolishRefund" || key == "OperationRange";
    }

    private static bool IsInsideRange(int value, int minimum, int maximum)
    {
        return value >= minimum && value <= maximum;
    }

    private static string ExtractQuery(string url)
    {
        int questionIndex = url.IndexOf('?');
        int hashIndex = url.IndexOf('#');
        if (questionIndex < 0 || (hashIndex >= 0 && hashIndex < questionIndex)) return null;

        return hashIndex < 0
            ? url.Substring(questionIndex + 1)
            : url.Substring(questionIndex + 1, hashIndex - questionIndex - 1);
    }

    private static string DecodeQueryComponent(string raw)
    {
        try
        {
            return Uri.UnescapeDataString(raw.Replace("+", " "));
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private static bool TryParseInt(string value, out int result)
    {
        return int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    private static bool TryParseFloat(string value, out float result)
    {
        return float.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    }

    private static bool TryParseIntPair(string value, out Vector2Int result)
    {
        result = default(Vector2Int);
        string[] parts = value.Split(',');
        if (parts.Length != 2) return false;
        if (!TryParseInt(parts[0], out int x) || !TryParseInt(parts[1], out int y)) return false;
        result = new Vector2Int(x, y);
        return true;
    }

    private static void WarnIgnored(string key, string reason)
    {
        Debug.LogWarning("[BuildingGame] 忽略 WebGL URL 配置参数 " + key + "：" + reason);
    }
}

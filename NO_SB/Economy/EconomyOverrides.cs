using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NO_SB.MissionRestrictions;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using static NO_SB.Economy.EconomyConfig;

namespace NO_SB.Economy;

internal static class EconomyOverrides
{
    private static ConditionalWeakTable<Mission, AppliedMarker> _applied = new();
    
    internal static void Clear() => _applied = new ConditionalWeakTable<Mission, AppliedMarker>();
    
    internal static void Apply(Mission? mission)
    {
        if (mission == null || ReferenceEquals(mission, Mission.NullMission) || _applied.TryGetValue(mission, out _))
            return;
        
        _applied.Add(mission, new AppliedMarker());
        if (!TryRead(out var config))
            return;
        
        var missionIdentifier = MissionIdentifier.Get(mission);
        var global = config.Global;
        EconomyRules? local = null;
        
        foreach (var entry in config.Missions ?? [])
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Mission) || !string.Equals(entry.Mission.Trim(),
                    missionIdentifier, StringComparison.OrdinalIgnoreCase))
                continue;
            local = entry.Settings;
            break;
        }
        
        var changes = 0;
        var settings = mission.missionSettings;
        if (settings != null)
        {
            Update(ref settings.playerStartingRank, global?.PlayerStartingRank, local?.PlayerStartingRank,
                "playerStartingRank", ref changes);
            Update(ref settings.rankMultiplier, global?.RankMultiplier, local?.RankMultiplier, "rankMultiplier",
                ref changes);
            Update(ref settings.successfulSortieBonus, global?.SuccessfulSortieBonus, local?.SuccessfulSortieBonus,
                "successfulSortieBonus", ref changes);
            Update(ref settings.nuclearEscalationThreshold, global?.NuclearEscalationThreshold,
                local?.NuclearEscalationThreshold, "nuclearEscalationThreshold", ref changes);
            Update(ref settings.minRankTacticalWarhead, global?.MinRankTacticalWarhead, local?.MinRankTacticalWarhead,
                "minRankTacticalWarhead", ref changes);
            Update(ref settings.strategicEscalationThreshold, global?.StrategicEscalationThreshold,
                local?.StrategicEscalationThreshold, "strategicEscalationThreshold", ref changes);
            Update(ref settings.minRankStrategicWarhead, global?.MinRankStrategicWarhead,
                local?.MinRankStrategicWarhead, "minRankStrategicWarhead", ref changes);
        }
        
        if (mission.factions != null)
            foreach (var faction in mission.factions)
            {
                if (faction == null)
                    continue;
                
                var factionName = faction.factionName;
                var g = global?.Factions?.For(factionName);
                var m = local?.Factions?.For(factionName);
                if (g == null && m == null)
                    continue;
                
                Update(ref faction.startingBalance, g?.StartingBalance, m?.StartingBalance,
                    factionName + ".startingBalance", ref changes);
                Update(ref faction.regularIncome, g?.RegularIncome, m?.RegularIncome, factionName + ".regularIncome",
                    ref changes);
                Update(ref faction.excessFundsDistributePercent, g?.ExcessFundsDistributePercent,
                    m?.ExcessFundsDistributePercent, factionName + ".excessFundsDistributePercent", ref changes, true);
                Update(ref faction.playerJoinAllowance, g?.PlayerJoinAllowance, m?.PlayerJoinAllowance,
                    factionName + ".playerJoinAllowance", ref changes);
                Update(ref faction.killReward, g?.KillReward, m?.KillReward, factionName + ".killReward", ref changes);
                Update(ref faction.playerTaxRate, g?.PlayerTaxRate, m?.PlayerTaxRate, factionName + ".playerTaxRate",
                    ref changes, true);
            }
        
        if (changes != 0)
            Plugin.Logger.LogInfo(
                $"Economy overrides applied for \"{missionIdentifier}\": {changes} value(s) changed.");
    }
    
    private static void Update(ref float current, NumericRule? global, NumericRule? local, string field,
        ref int changes, bool isFraction = false)
    {
        var rule = Select(global, local, out var localOverride);
        if (rule == null)
            return;
        
        if (!rule.TryCalculate(current, out var transformed) || transformed > float.MaxValue ||
            (isFraction && transformed > 1d))
        {
            Plugin.Logger.LogWarning($"Invalid economy rule for {field}, leaving value unchanged.");
            return;
        }
        
        var next = (float)transformed;
        // ReSharper disable once CompareOfFloatsByEqualityOperator
        if (next == current)
            return;
        
        Plugin.Logger.LogInfo($"Changing {field} from {current} to {next} ({(localOverride ? "Local" : "Global")} " +
                              "rule override)");
        current = next;
        changes++;
    }
    
    private static void Update(ref int current, NumericRule? global, NumericRule? local, string field, ref int changes)
    {
        var rule = Select(global, local, out var localOverride);
        if (rule == null)
            return;
        
        if (!rule.TryCalculate(current, out var transformed) || transformed > int.MaxValue)
        {
            Plugin.Logger.LogWarning($"Invalid economy rule for {field}, leaving value unchanged.");
            return;
        }
        
        var next = (int)Math.Round(transformed, MidpointRounding.AwayFromZero);
        if (next == current)
            return;
        
        Plugin.Logger.LogInfo($"Changing {field} from {current} to {next} ({(localOverride ? "Local" : "Global")} " +
                              "rule override)");
        current = next;
        changes++;
    }
    
    private static NumericRule? Select(NumericRule? global, NumericRule? local, out bool localOverride)
    {
        if (local != null && (local.IgnoreGlobal || local.HasOperation))
        {
            localOverride = true;
            return local is { IgnoreGlobal: true, HasOperation: false } ? null : local;
        }
        
        localOverride = false;
        return global?.HasOperation == true ? global : null;
    }
    
    private sealed class AppliedMarker
    {
    }
}

[HarmonyPatch]
internal static class EconomyHarmonyPatches
{
    [HarmonyPatch(typeof(MissionManager), nameof(MissionManager.SetMission), typeof(Mission), typeof(bool))]
    [HarmonyPrefix]
    private static void SetMissionPrefix(Mission? mission, bool checkIfSame)
    {
        if (mission == null || (checkIfSame && ReferenceEquals(MissionManager.CurrentMission, mission)))
            return;
        
        if (!GameManager.IsHeadless &&
            (!NetworkManagerNuclearOption.IsLoaded || !NetworkManagerNuclearOption.i.Server.Active))
            return;
        
        EconomyOverrides.Apply(mission);
    }
}
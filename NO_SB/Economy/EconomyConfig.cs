using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using BepInEx;
using BepInEx.Configuration;
using Newtonsoft.Json;
using Formatting = Newtonsoft.Json.Formatting;

namespace NO_SB.Economy;

internal static class EconomyConfig
{
    private const int SupportedSchemaVersion = 1;
    
    private static readonly string ConfigPath =
        Path.Combine(Paths.ConfigPath, $"{MyPluginInfo.PLUGIN_GUID}.EconomyConfig.json");
    
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        MissingMemberHandling = MissingMemberHandling.Error,
        NullValueHandling = NullValueHandling.Ignore,
        Formatting = Formatting.Indented
    };
    
    internal static void Initialise(ConfigEntry<bool> regenerateOnStartup)
    {
        if (regenerateOnStartup.Value)
        {
            if (WriteDefaults())
            {
                regenerateOnStartup.Value = false;
                Plugin.Logger.LogInfo("Economy config .json regenerated!");
            }
        }
        else if (!File.Exists(ConfigPath))
        {
            WriteDefaults();
        }
    }
    
    internal static bool TryRead(out ConfigFile config)
    {
        config = null!;
        
        if (!File.Exists(ConfigPath) && !WriteDefaults())
            return false;
        
        try
        {
            var loaded = JsonConvert.DeserializeObject<ConfigFile>(File.ReadAllText(ConfigPath), JsonSettings);
            if (loaded == null)
            {
                Plugin.Logger.LogError("Economy config deserialised to null, skipping economy overrides.");
                return false;
            }
            
            if (loaded.SchemaVersion != SupportedSchemaVersion)
            {
                Plugin.Logger.LogError($"Unsupported economy config schema version " +
                                       $"{loaded.SchemaVersion} (expected {SupportedSchemaVersion})");
                return false;
            }
            
            config = loaded;
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogError($"Cannot read economy config \"{ConfigPath}\". Overrides skipped:\n{ex}");
            return false;
        }
    }
    
    private static bool WriteDefaults()
    {
        try
        {
            var template = new ConfigFile
            {
                Comment = "Rules: set => multiply => min => max, null/-1 (or left out) means unused. " +
                          "Percent values are ratios (0.5 = 50%). " +
                          "A mission rule replaces the same global rule. Set ignoreGlobal to true " +
                          "in a mission rule to retain the mission's original value for that setting. " +
                          "Mission matches by workshop ID / mission name.",
                Global = EconomyRules.CreateTemplate()
            };
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(template, JsonSettings));
            Plugin.Logger.LogInfo($"Generated default economy config \"{ConfigPath}\".");
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogError($"Could not write default economy config \"{ConfigPath}\":\n{ex}");
            return false;
        }
    }
    
    internal sealed class ConfigFile
    {
        [JsonProperty("schemaVersion", Required = Required.Always)]
        public int SchemaVersion { get; set; } = SupportedSchemaVersion;
        
        [JsonProperty("_comment")] public string? Comment { get; set; }
        
        [JsonProperty("global")] public EconomyRules? Global { get; set; }
        
        [JsonProperty("missions")] public List<MissionEntry> Missions { get; set; } = [];
    }
    
    internal sealed class MissionEntry
    {
        [JsonProperty("mission", Required = Required.Always)]
        public string Mission { get; set; } = string.Empty;
        
        [JsonProperty("_comment")] public string? Comment { get; set; }
        
        [JsonProperty("settings")] public EconomyRules? Settings { get; set; }
    }
    
    internal sealed class EconomyRules
    {
        [JsonProperty("playerStartingRank")] public NumericRule? PlayerStartingRank { get; set; }
        
        [JsonProperty("rankMultiplier")] public NumericRule? RankMultiplier { get; set; }
        
        [JsonProperty("successfulSortieBonus")]
        public NumericRule? SuccessfulSortieBonus { get; set; }
        
        [JsonProperty("nuclearEscalationThreshold")]
        public NumericRule? NuclearEscalationThreshold { get; set; }
        
        [JsonProperty("minRankTacticalWarhead")]
        public NumericRule? MinRankTacticalWarhead { get; set; }
        
        [JsonProperty("strategicEscalationThreshold")]
        public NumericRule? StrategicEscalationThreshold { get; set; }
        
        [JsonProperty("minRankStrategicWarhead")]
        public NumericRule? MinRankStrategicWarhead { get; set; }
        
        [JsonProperty("factions")] public FactionRules? Factions { get; set; }
        
        internal static EconomyRules CreateTemplate() => new()
        {
            PlayerStartingRank = new NumericRule(),
            RankMultiplier = new NumericRule(),
            SuccessfulSortieBonus = new NumericRule(),
            NuclearEscalationThreshold = new NumericRule(),
            MinRankTacticalWarhead = new NumericRule(),
            StrategicEscalationThreshold = new NumericRule(),
            MinRankStrategicWarhead = new NumericRule(),
            Factions = new FactionRules
            {
                Boscali = FactionEconomyRules.CreateTemplate(),
                Primeva = FactionEconomyRules.CreateTemplate()
            }
        };
    }
    
    internal sealed class FactionRules
    {
        [JsonProperty("Boscali")] public FactionEconomyRules? Boscali { get; set; }
        
        [JsonProperty("Primeva")] public FactionEconomyRules? Primeva { get; set; }
        
        internal FactionEconomyRules? For(string factionName)
        {
            if (string.Equals(factionName, "Boscali", StringComparison.OrdinalIgnoreCase))
                return Boscali;
            if (string.Equals(factionName, "Primeva", StringComparison.OrdinalIgnoreCase))
                return Primeva;
            return null;
        }
    }
    
    internal sealed class FactionEconomyRules
    {
        [JsonProperty("startingBalance")] public NumericRule? StartingBalance { get; set; }
        
        [JsonProperty("regularIncome")] public NumericRule? RegularIncome { get; set; }
        
        [JsonProperty("excessFundsDistributePercent")]
        public NumericRule? ExcessFundsDistributePercent { get; set; }
        
        [JsonProperty("playerJoinAllowance")] public NumericRule? PlayerJoinAllowance { get; set; }
        
        [JsonProperty("killReward")] public NumericRule? KillReward { get; set; }
        
        [JsonProperty("playerTaxRate")] public NumericRule? PlayerTaxRate { get; set; }
        
        internal static FactionEconomyRules CreateTemplate() => new()
        {
            StartingBalance = new NumericRule(),
            RegularIncome = new NumericRule(),
            ExcessFundsDistributePercent = new NumericRule(),
            PlayerJoinAllowance = new NumericRule(),
            KillReward = new NumericRule(),
            PlayerTaxRate = new NumericRule()
        };
    }
    
    internal sealed class NumericRule
    {
        [JsonProperty("set")] public double? Set { get; set; }
        
        [JsonProperty("multiply")] public double? Multiply { get; set; }
        
        [JsonProperty("min")] public double? Min { get; set; }
        
        [JsonProperty("max")] public double? Max { get; set; }
        
        [JsonProperty("ignoreGlobal", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool IgnoreGlobal { get; set; }
        
        internal bool HasOperation => Active(Set).HasValue || Active(Multiply).HasValue || Active(Min).HasValue ||
                                      Active(Max).HasValue;
        
        private static double? Active(double? value) => value is -1d ? null : value;
        
        internal bool TryCalculate(double original, out double result)
        {
            result = original;
            var set = Active(Set);
            var multiplier = Active(Multiply);
            var minimum = Active(Min);
            var maximum = Active(Max);
            
            if ((set.HasValue && !Valid(set.Value)) || (multiplier.HasValue && !Valid(multiplier.Value)) ||
                (minimum.HasValue && !Valid(minimum.Value)) || (maximum.HasValue && !Valid(maximum.Value)) ||
                minimum > maximum)
                return false;
            
            if (set.HasValue) result = set.Value;
            if (multiplier.HasValue) result *= multiplier.Value;
            if (minimum.HasValue) result = Math.Max(result, minimum.Value);
            if (maximum.HasValue) result = Math.Min(result, maximum.Value);
            return !double.IsNaN(result) && !double.IsInfinity(result);
        }
        
        private static bool Valid(double value) => value >= 0d && !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
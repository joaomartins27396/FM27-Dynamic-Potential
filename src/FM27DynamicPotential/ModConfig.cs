using BepInEx.Configuration;

namespace FM27DynamicPotential;

internal sealed class ModConfig
{
    // General
    public ConfigEntry<bool> EnableMod { get; }
    public ConfigEntry<bool> EnableDebugLog { get; }
    public ConfigEntry<bool> WriteAuditCsv { get; }
    public ConfigEntry<bool> DumpDiscoveryOnBoot { get; }
    public ConfigEntry<int> MaxConsolePlayerLogsPerCycle { get; }

    // Evaluation Cycle
    public ConfigEntry<int> EvaluationPeriodDays { get; }
    public ConfigEntry<bool> ForceEvaluateOnNextDay { get; }

    // Growth (Subida de PA)
    public ConfigEntry<int> NearCeilingMaxGap { get; }
    public ConfigEntry<float> MinRatingNearCeiling { get; }
    public ConfigEntry<float> MinRatingProdigyU17 { get; }
    public ConfigEntry<float> MinRatingBreakoutU25 { get; }
    public ConfigEntry<float> MinRatingBreakout26To27 { get; }
    public ConfigEntry<int> MinSeasonMinutesForGrowth { get; }
    public ConfigEntry<int> MinCycleDeltaMinutesForGrowth { get; }
    public ConfigEntry<int> MaxPAIncreasePerCycle { get; }
    public ConfigEntry<bool> EnableWorkloadBonus { get; }
    public ConfigEntry<int> HighEffortCycleMinutes { get; }
    public ConfigEntry<int> IronmanSeasonMinutes { get; }
    public ConfigEntry<float> IronmanMinRating { get; }

    // Decay (Descida de PA)
    public ConfigEntry<int> MinAgeForInactivityDecay { get; }
    public ConfigEntry<int> MaxAgeForInactivityDecay { get; }
    public ConfigEntry<int> MinMinutesPer6Months { get; }
    public ConfigEntry<float> ProtectedSubMinRating { get; }
    public ConfigEntry<bool> EnableFlopDecay { get; }
    public ConfigEntry<float> FlopMaxRating { get; }
    public ConfigEntry<int> SevereInjuryDays { get; }
    public ConfigEntry<int> CatastrophicInjuryDays { get; }
    public ConfigEntry<int> MaxPADecayPerCycle { get; }

    // Protections & Leagues
    public ConfigEntry<bool> GoalkeepersImmuneToDecay { get; }
    public ConfigEntry<bool> AllowMinimalUnloadedInternationalBuff { get; }

    // Club Facilities
    public ConfigEntry<bool> EnableFacilitiesModifier { get; }
    public ConfigEntry<float> FacilitiesGrowthImpact { get; }
    public ConfigEntry<float> FacilitiesDecayProtection { get; }

    // League Reputation
    public ConfigEntry<bool> EnableLeagueReputationModifier { get; }
    public ConfigEntry<float> LeagueReputationWeight { get; }
    public ConfigEntry<float> OverqualifiedMinRating { get; }

    // In-Game Staff Reports
    public ConfigEntry<bool> EnableStaffReports { get; }
    public ConfigEntry<bool> ShowInGameNotification { get; }
    public ConfigEntry<string> ReportToggleKey { get; }
    public ConfigEntry<bool> ShowExactNumbersInReport { get; }
    public ConfigEntry<bool> IncludeLoanedOutPlayers { get; }
    public ConfigEntry<bool> IncludeLoanedInPlayers { get; }
    public ConfigEntry<int> NotificationDurationSeconds { get; }
    public ConfigEntry<bool> WriteStaffReportTextFile { get; }
    public ConfigEntry<int> RadarRefreshPeriodDays { get; }

    // Position Rating Offsets
    public ConfigEntry<bool> EnablePositionRatingOffsets { get; }
    public ConfigEntry<float> RawMinRatingFloor { get; }
    public ConfigEntry<float> OffsetGoalkeeper { get; }
    public ConfigEntry<float> OffsetCentreBackAndDM { get; }
    public ConfigEntry<float> OffsetCentralMidfielder { get; }
    public ConfigEntry<float> OffsetFullBackAndWingBack { get; }
    public ConfigEntry<float> OffsetAttackingMidfielder { get; }
    public ConfigEntry<float> OffsetWingerAndWideMid { get; }
    public ConfigEntry<float> OffsetStriker { get; }

    // Safety
    public ConfigEntry<bool> AllowDecayBelowCA { get; }

    public ModConfig(ConfigFile cfg)
    {
        EnableMod = cfg.Bind("General", "EnableMod", true,
            "Enables or disables the FM27 Dynamic Potential mod.");
        EnableDebugLog = cfg.Bind("General", "EnableDebugLog", true,
            "Logs detailed diagnostics and evaluation summaries to LogOutput.log.");
        WriteAuditCsv = cfg.Bind("General", "WriteAuditCsv", true,
            "Writes 100% of PA changes to BepInEx/FM27DynamicPotential_Audit.csv.");
        DumpDiscoveryOnBoot = cfg.Bind("General", "DumpDiscoveryOnBoot", false,
            "Exports the PropertyID list to BepInEx/FM27DynamicPotential_Discovery.txt on startup.");
        MaxConsolePlayerLogsPerCycle = cfg.Bind("General", "MaxConsolePlayerLogsPerCycle", 25,
            "Maximum number of individual [DynamicPotential:PA] lines logged to LogOutput.log per cycle (the CSV always records 100%).");

        EvaluationPeriodDays = cfg.Bind("Evaluation", "EvaluationPeriodDays", 30,
            "In-game days between PA evaluation cycles (default: 30 = monthly).");
        ForceEvaluateOnNextDay = cfg.Bind("Evaluation", "ForceEvaluateOnNextDay", false,
            "If true, forces a full evaluation on the next day advance (useful for testing) and automatically resets to false.");

        NearCeilingMaxGap = cfg.Bind("Growth", "NearCeilingMaxGap", 15,
            "Maximum (PA - CA) gap to consider a player near their current potential ceiling.");
        MinRatingNearCeiling = cfg.Bind("Growth", "MinRatingNearCeiling", 7.25f,
            "Minimum adjusted rating for PA growth when the player is near their ceiling (Path 1 / Late Bloomers).");
        MinRatingProdigyU17 = cfg.Bind("Growth", "MinRatingProdigyU17", 7.30f,
            "Minimum adjusted rating for 16-17 year old prodigies to gain PA even far from their ceiling.");
        MinRatingBreakoutU25 = cfg.Bind("Growth", "MinRatingBreakoutU25", 7.45f,
            "Minimum adjusted rating for 18-25 year old players (including loans) to gain PA even far from their ceiling.");
        MinRatingBreakout26To27 = cfg.Bind("Growth", "MinRatingBreakout26To27", 7.60f,
            "Minimum adjusted rating for 26-27 year old outfield players (or 26-29 GKs) to gain PA when not near ceiling.");
        MinSeasonMinutesForGrowth = cfg.Bind("Growth", "MinSeasonMinutesForGrowth", 300,
            "Minimum accumulated season minutes (~3-4 matches) required for PA growth eligibility.");
        MinCycleDeltaMinutesForGrowth = cfg.Bind("Growth", "MinCycleDeltaMinutesForGrowth", 120,
            "Minimum minutes played since the previous evaluation cycle to avoid rewarding stale matches repeatedly.");
        MaxPAIncreasePerCycle = cfg.Bind("Growth", "MaxPAIncreasePerCycle", 4,
            "Maximum PA increase allowed in a single 30-day evaluation cycle.");
        EnableWorkloadBonus = cfg.Bind("Growth", "EnableWorkloadBonus", true,
            "Rewards players with very high match minutes during the evaluation period or season (Ironman/effort bonus).");
        HighEffortCycleMinutes = cfg.Bind("Growth", "HighEffortCycleMinutes", 270,
            "Cycle delta minutes (for a 30-day cycle, ~3 full matches; scaled automatically with EvaluationPeriodDays) to trigger the cycle effort bonus.");
        IronmanSeasonMinutes = cfg.Bind("Growth", "IronmanSeasonMinutes", 2400,
            "Season minutes threshold (~27 full matches) to qualify for the Ironman near-ceiling rating tolerance.");
        IronmanMinRating = cfg.Bind("Growth", "IronmanMinRating", 7.10f,
            "Minimum adjusted rating required for Ironman/high-workload near-ceiling eligibility (prevents rewarding poor form).");

        MinAgeForInactivityDecay = cfg.Bind("Decay", "MinAgeForInactivityDecay", 20,
            "Minimum age to penalize lack of competitive minutes or flop form (U19 players are protected).");
        MaxAgeForInactivityDecay = cfg.Bind("Decay", "MaxAgeForInactivityDecay", 25,
            "Maximum age to penalize lack of competitive minutes or flop form.");
        MinMinutesPer6Months = cfg.Bind("Decay", "MinMinutesPer6Months", 200,
            "Minimum minutes over 6 months to avoid PA decay from extreme inactivity.");
        ProtectedSubMinRating = cfg.Bind("Decay", "ProtectedSubMinRating", 6.75f,
            "Minimum average rating that fully protects good substitutes/rotation players from inactivity decay.");
        EnableFlopDecay = cfg.Bind("Decay", "EnableFlopDecay", true,
            "Enables mild probabilistic decay for 20-25 year old players with heavy minutes (>=500m) and disastrous form.");
        FlopMaxRating = cfg.Bind("Decay", "FlopMaxRating", 6.50f,
            "Position-adjusted rating at or below which a player with >=500 half-year minutes may suffer mild flop decay.");
        SevereInjuryDays = cfg.Bind("Decay", "SevereInjuryDays", 120,
            "Season days lost to trigger severe injury decay check (probabilistic, once per season).");
        CatastrophicInjuryDays = cfg.Bind("Decay", "CatastrophicInjuryDays", 180,
            "Season days lost to trigger catastrophic injury decay check (probabilistic, once per season).");
        MaxPADecayPerCycle = cfg.Bind("Decay", "MaxPADecayPerCycle", 5,
            "Maximum PA decay allowed in a single evaluation cycle.");

        GoalkeepersImmuneToDecay = cfg.Bind("Protections", "GoalkeepersImmuneToDecay", true,
            "If true, goalkeepers are 100% immune to all PA decay (inactivity, flop, and injuries).");
        AllowMinimalUnloadedInternationalBuff = cfg.Bind("Protections", "AllowMinimalUnloadedInternationalBuff", false,
            "If true, players in unloaded leagues with >=4 international caps and >=7.35 rating may receive a micro-buff (+1..+2).");

        EnableFacilitiesModifier = cfg.Bind("Facilities", "EnableFacilitiesModifier", true,
            "Correlates PA growth and decay protection with the club's TrainingFacilityRating and YouthFacilityRating.");
        FacilitiesGrowthImpact = cfg.Bind("Facilities", "FacilitiesGrowthImpact", 1.0f,
            "Weight of club facilities on PA growth (1.0 = default: 0.78x..1.25x).");
        FacilitiesDecayProtection = cfg.Bind("Facilities", "FacilitiesDecayProtection", 1.0f,
            "Weight of club facilities protection against PA decay (1.0 = default: up to -42% risk/loss at level 20 clubs).");

        EnableLeagueReputationModifier = cfg.Bind("LeagueReputation", "EnableLeagueReputationModifier", true,
            "Scales PA growth and rating thresholds based on the reputation of the division the player competes in.");
        LeagueReputationWeight = cfg.Bind("LeagueReputation", "LeagueReputationWeight", 1.0f,
            "Weight of the league reputation challenge bonus/dampener (0.0 = neutral, 1.0 = default).");
        OverqualifiedMinRating = cfg.Bind("LeagueReputation", "OverqualifiedMinRating", 8.00f,
            "Extraordinary average rating required for a player far above their league's level (PA > ExpectedPA + 25) to still gain PA.");

        EnableStaffReports = cfg.Bind("Reports", "EnableStaffReports", true,
            "Enables in-game Staff Development Reports for players at your managed club.");
        ShowInGameNotification = cfg.Bind("Reports", "ShowInGameNotification", true,
            "Displays a discreet on-screen notification badge when new club reports arrive after an evaluation cycle.");
        ReportToggleKey = cfg.Bind("Reports", "ReportToggleKey", "F9",
            "Keyboard shortcut to open or close the in-game Staff Development Report panel.");
        ShowExactNumbersInReport = cfg.Bind("Reports", "ShowExactNumbersInReport", false,
            "If true, includes exact OldPA -> NewPA values in the report (false preserves FM fog-of-war).");
        IncludeLoanedOutPlayers = cfg.Bind("Reports", "IncludeLoanedOutPlayers", true,
            "Includes your club's players currently out on loan in the Staff Development Report.");
        IncludeLoanedInPlayers = cfg.Bind("Reports", "IncludeLoanedInPlayers", true,
            "Includes players currently loaned in to your club in the Staff Development Report.");
        NotificationDurationSeconds = cfg.Bind("Reports", "NotificationDurationSeconds", 15,
            "Seconds the notification badge stays visible before auto-hiding (0 = stay visible until dismissed).");
        WriteStaffReportTextFile = cfg.Bind("Reports", "WriteStaffReportTextFile", false,
            "Also exports a human-readable text summary of your club's reports to BepInEx/FM27DynamicPotential_StaffReport.txt.");
        RadarRefreshPeriodDays = cfg.Bind("Reports", "RadarRefreshPeriodDays", 7,
            "In-game days between automatic Club Radar refreshes (0 = only at evaluation cycles).");

        EnablePositionRatingOffsets = cfg.Bind("PositionOffsets", "EnablePositionRatingOffsets", true,
            "Normalizes player match ratings by natural position so GKs, CBs, DMs and MCs are evaluated fairly alongside attackers.");
        RawMinRatingFloor = cfg.Bind("PositionOffsets", "RawMinRatingFloor", 6.95f,
            "Absolute minimum raw match rating required for PA growth regardless of positional offset.");
        OffsetGoalkeeper = cfg.Bind("PositionOffsets", "OffsetGoalkeeper", 0.30f,
            "Rating offset applied to Goalkeepers (GK).");
        OffsetCentreBackAndDM = cfg.Bind("PositionOffsets", "OffsetCentreBackAndDM", 0.20f,
            "Rating offset applied to Centre-Backs (DC) and Defensive Midfielders (DM).");
        OffsetCentralMidfielder = cfg.Bind("PositionOffsets", "OffsetCentralMidfielder", 0.10f,
            "Rating offset applied to Central Midfielders (MC).");
        OffsetFullBackAndWingBack = cfg.Bind("PositionOffsets", "OffsetFullBackAndWingBack", 0.00f,
            "Rating offset applied to Full-Backs and Wing-Backs (DL/DR/WBL/WBR).");
        OffsetAttackingMidfielder = cfg.Bind("PositionOffsets", "OffsetAttackingMidfielder", 0.00f,
            "Rating offset applied to Central Attacking Midfielders (AMC).");
        OffsetWingerAndWideMid = cfg.Bind("PositionOffsets", "OffsetWingerAndWideMid", -0.05f,
            "Rating offset applied to Wingers and Wide Midfielders (ML/MR/AML/AMR).");
        OffsetStriker = cfg.Bind("PositionOffsets", "OffsetStriker", -0.10f,
            "Rating offset applied to Strikers / Forwards (ST).");

        AllowDecayBelowCA = cfg.Bind("Safety", "AllowDecayBelowCA", false,
            "Never allow PA < CA when false (strongly recommended to prevent artificial regression in FM's engine).");
    }
}

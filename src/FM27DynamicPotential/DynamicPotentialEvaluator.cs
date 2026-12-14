namespace FM27DynamicPotential;

internal struct PlayerSnapshot
{
    public int DbIndex;
    public int UniqueId;
    public string Name;
    public int Age;
    public bool IsRetired;
    public bool IsGoalkeeper;
    public float PositionRatingOffset;
    public bool IsActiveLeague;
    public bool IsOnActiveLoan;
    public int CA;
    public int PA;
    public int SeasonMinutes;
    public float AverageRating;
    public int InternationalApps;
    public float InternationalRating;
    public int Determination;
    public int Ambition;
    public int Professionalism;
    public int InjuryProneness;
    public bool IsCurrentlyInjured;
    public int DaysMissedThisSeason;
    public int TrainingFacilityRating;
    public int YouthFacilityRating;
    public int LeagueReputation;
}

internal readonly struct EvaluationDecision
{
    public readonly int OldPA;
    public readonly int NewPA;
    public readonly int Delta => NewPA - OldPA;
    public readonly float EffectiveFacilityRating;
    public readonly string Reason;

    public EvaluationDecision(int oldPa, int newPa, float effFacility, string reason)
    {
        OldPA = oldPa;
        NewPA = newPa;
        EffectiveFacilityRating = effFacility;
        Reason = reason;
    }
}

internal static class DynamicPotentialEvaluator
{
    public static EvaluationDecision Evaluate(
        in PlayerSnapshot p,
        PlayerHistoryEntry history,
        ModConfig cfg,
        Random rng)
    {
        if (p.IsRetired || p.CA <= 0 || p.PA <= 0)
            return new EvaluationDecision(p.PA, p.PA, 10.0f, "Skip");

        int maxGrowthAge = p.IsGoalkeeper ? 29 : 27;
        float effFacility = ComputeEffectiveFacilityRating(in p);
        GetFacilityMultipliers(effFacility, cfg, out float facGrowthMult, out float facDecayMult);

        // Ligas não selecionadas (e sem empréstimo ativo): 0% nerf sempre; sem buff por defeito.
        if (!p.IsActiveLeague && !p.IsOnActiveLoan)
        {
            if (!cfg.AllowMinimalUnloadedInternationalBuff.Value ||
                p.IsCurrentlyInjured ||
                p.Age < 16 ||
                p.Age > maxGrowthAge ||
                p.InternationalApps < 4 ||
                p.InternationalRating < 7.35f)
            {
                return new EvaluationDecision(p.PA, p.PA, effFacility, "");
            }

            int intlGain = EvaluateUnloadedInternationalMicroBuff(in p, cfg, rng, out string intlReason);
            if (intlGain <= 0)
                return new EvaluationDecision(p.PA, p.PA, effFacility, "");

            int minAllowedIntl = cfg.AllowDecayBelowCA.Value ? 1 : p.CA;
            return new EvaluationDecision(p.PA, Math.Clamp(p.PA + intlGain, minAllowedIntl, 200), effFacility, intlReason);
        }

        int deltaMinutes = Math.Max(0, p.SeasonMinutes - history.LastSeasonMinutes);
        history.LastSeasonMinutes = p.SeasonMinutes;
        history.SixMonthMinutesAccumulator += deltaMinutes;
        history.CyclesSinceInactivityCheck++;

        int cyclesPer6Months = Math.Max(1, (int)Math.Round(180.0 / Math.Max(1, cfg.EvaluationPeriodDays.Value)));
        bool isSemiAnnualCheck = history.CyclesSinceInactivityCheck >= cyclesPer6Months;

        int paChange = 0;
        string reason = "";
        bool immuneToDecay = p.IsGoalkeeper && cfg.GoalkeepersImmuneToDecay.Value;

        // =====================================================================
        // 1. LESÕES GRAVES (Suaves e Probabilísticas, apenas não-GR imunes)
        // =====================================================================
        if (!immuneToDecay)
        {
            int injuryPenalty = EvaluateInjuryDecay(in p, history, facDecayMult, effFacility, cfg, rng, out string injuryReason);
            if (injuryPenalty < 0)
            {
                paChange += injuryPenalty;
                reason = injuryReason;
            }
        }

        // =====================================================================
        // 2. SUBIDA DE PA (Curva Contínua 30d + Acumulador de Decimais)
        // =====================================================================
        if (paChange == 0 && p.Age >= 16 && p.Age <= maxGrowthAge && !p.IsCurrentlyInjured)
        {
            int growth = EvaluateGrowth(in p, history, deltaMinutes, maxGrowthAge, facGrowthMult, effFacility, cfg, rng, out string growthReason);
            if (growth > 0)
            {
                paChange += growth;
                reason = growthReason;
            }
        }

        // =====================================================================
        // 3. AVALIAÇÃO SEMESTRAL DE INATIVIDADE / FLOP (~180 dias)
        // =====================================================================
        if (isSemiAnnualCheck)
        {
            if (!immuneToDecay &&
                paChange == 0 &&
                p.Age >= cfg.MinAgeForInactivityDecay.Value &&
                p.Age <= cfg.MaxAgeForInactivityDecay.Value &&
                !p.IsCurrentlyInjured &&
                p.DaysMissedThisSeason < 45 &&
                p.PA > p.CA)
            {
                // Proteção absoluta de bons suplentes / rotação (em nota ajustada por posição)
                float adjRtgForDecay = GetAdjustedRating(in p, cfg);
                if (adjRtgForDecay < cfg.ProtectedSubMinRating.Value)
                {
                    if (history.SixMonthMinutesAccumulator < cfg.MinMinutesPer6Months.Value)
                    {
                        int det = GetOrDefault(p.Determination, 11);
                        int prof = GetOrDefault(p.Professionalism, 11);
                        double baseProb = (det + prof >= 30) ? 0.45 : 0.70;
                        double prob = Math.Clamp(baseProb * facDecayMult, 0.15, 0.90);

                        if (rng.NextDouble() <= prob)
                        {
                            int rawDecay = rng.Next(1, 4); // -1 a -3
                            float scale = Math.Clamp(facDecayMult, 0.70f, 1.25f);
                            int finalDecay = Math.Clamp(Math.Max(1, (int)Math.Round(rawDecay * scale)), 1, cfg.MaxPADecayPerCycle.Value);
                            paChange -= finalDecay;
                            reason = $"Inactivity6M({history.SixMonthMinutesAccumulator}m<{cfg.MinMinutesPer6Months.Value}m,Fac={effFacility:F0})";
                        }
                    }
                    else if (cfg.EnableFlopDecay.Value &&
                             history.SixMonthMinutesAccumulator >= 500 &&
                             p.AverageRating > 0.1f &&
                             adjRtgForDecay <= cfg.FlopMaxRating.Value)
                    {
                        double prob = Math.Clamp(0.50 * facDecayMult, 0.15, 0.85);
                        if (rng.NextDouble() <= prob)
                        {
                            int rawDecay = rng.Next(1, 3); // -1 a -2
                            float scale = Math.Clamp(facDecayMult, 0.70f, 1.25f);
                            int finalDecay = Math.Clamp(Math.Max(1, (int)Math.Round(rawDecay * scale)), 1, cfg.MaxPADecayPerCycle.Value);
                            paChange -= finalDecay;
                            string adjFlopTag = cfg.EnablePositionRatingOffsets.Value && Math.Abs(p.PositionRatingOffset) >= 0.005f
                                ? $",adj={adjRtgForDecay:F2}"
                                : "";
                            reason = $"Flop6M(rtg={p.AverageRating:F2}{adjFlopTag},min={history.SixMonthMinutesAccumulator},Fac={effFacility:F0})";
                        }
                    }
                }
            }

            history.SixMonthMinutesAccumulator = 0;
            history.CyclesSinceInactivityCheck = 0;
        }

        if (paChange < 0 && history.GrowthRemainder > 0f)
            history.GrowthRemainder = 0f;

        if (paChange == 0)
            return new EvaluationDecision(p.PA, p.PA, effFacility, "");

        int minAllowedPa = cfg.AllowDecayBelowCA.Value ? 1 : p.CA;
        int clampedPa = Math.Clamp(p.PA + paChange, minAllowedPa, 200);
        return new EvaluationDecision(p.PA, clampedPa, effFacility, reason);
    }

    private static float ComputeEffectiveFacilityRating(in PlayerSnapshot p)
    {
        bool hasTrain = p.TrainingFacilityRating is >= 1 and <= 20;
        bool hasYouth = p.YouthFacilityRating is >= 1 and <= 20;

        if (p.Age <= 19)
        {
            if (hasTrain && hasYouth)
                return (p.TrainingFacilityRating + p.YouthFacilityRating) * 0.5f;
            if (hasTrain) return p.TrainingFacilityRating;
            if (hasYouth) return p.YouthFacilityRating;
            return 10.0f;
        }

        return hasTrain ? p.TrainingFacilityRating : 10.0f;
    }

    private static void GetFacilityMultipliers(
        float effectiveFacilityRating,
        ModConfig cfg,
        out float growthMult,
        out float decayMult)
    {
        if (!cfg.EnableFacilitiesModifier.Value)
        {
            growthMult = 1.0f;
            decayMult = 1.0f;
            return;
        }

        float growthOffset = (effectiveFacilityRating - 10.0f) * 0.02f * cfg.FacilitiesGrowthImpact.Value;
        growthMult = Math.Clamp(1.0f + growthOffset, 0.78f, 1.25f);

        float decayOffset = effectiveFacilityRating >= 10.0f
            ? -(effectiveFacilityRating - 10.0f) * 0.038f * cfg.FacilitiesDecayProtection.Value
            : (10.0f - effectiveFacilityRating) * 0.025f * cfg.FacilitiesDecayProtection.Value;
        decayMult = Math.Clamp(1.0f + decayOffset, 0.58f, 1.28f);
    }

    public static float GetAdjustedRating(in PlayerSnapshot p, ModConfig cfg)
    {
        if (p.AverageRating <= 0.1f || !cfg.EnablePositionRatingOffsets.Value)
            return p.AverageRating;
        return p.AverageRating + p.PositionRatingOffset;
    }

    private static float ComputeMinutesFactor(int seasonMinutes, int minRequired)
    {
        if (seasonMinutes < minRequired) return 0.0f;
        double t = Math.Clamp((seasonMinutes - minRequired) / 2100.0, 0.0, 1.0);
        return (float)(0.45 + 0.70 * Math.Pow(t, 0.75));
    }

    private static double ComputeAgePlasticity(int age, bool isGoalkeeper)
    {
        double effAge = (isGoalkeeper && age > 16)
            ? 16.0 + (age - 16.0) * (11.0 / 13.0)
            : age;
        if (effAge > 27.01) return 0.0;
        double t = Math.Clamp((effAge - 16.0) / 11.0, 0.0, 1.0);
        return 1.25 - 0.90 * Math.Pow(t, 1.25);
    }

    private static double ComputeWorldRarityMultiplier(int pa) =>
        1.15 / (1.0 + Math.Exp((pa - 152.0) / 16.0));

    private static double ComputeLeagueMultiplier(in PlayerSnapshot p, ModConfig cfg)
    {
        if (!cfg.EnableLeagueReputationModifier.Value || p.LeagueReputation <= 0)
            return 1.0;

        int seniorCap = Math.Min(200, Math.Clamp((int)Math.Round(p.LeagueReputation * 0.92), 40, 185) + 15);
        int protectCap = GetLeagueNormalPACap(p.LeagueReputation, p.Age, p.YouthFacilityRating);

        double raw;
        if (p.PA <= seniorCap)
        {
            double dSenior = seniorCap - p.PA;
            if (dSenior > 15.0)
                raw = 1.0 + 0.45 * Math.Tanh((dSenior - 15.0) / 25.0);
            else
                raw = 0.45 + 0.55 * Math.Pow(dSenior / 15.0, 0.85);
        }
        else if (protectCap > seniorCap && p.PA <= protectCap)
        {
            // U18 protegido por youthFloor em competição juvenil/baixa reputação:
            // sem bónus de desafio sénior (>1.0), ritmo de formação controlado (0.45..0.85).
            double span = protectCap - seniorCap;
            double frac = Math.Clamp((protectCap - p.PA) / span, 0.0, 1.0);
            raw = 0.45 + 0.40 * Math.Pow(frac, 0.85);
        }
        else
        {
            double over = p.PA - protectCap;
            raw = 0.45 * Math.Exp(-0.06 * over);
        }

        double w = Math.Clamp(cfg.LeagueReputationWeight.Value, 0f, 2f);
        return Math.Clamp(1.0 + (raw - 1.0) * w, 0.08, 1.60);
    }

    private static float ComputeRequiredAdjustedRating(
        in PlayerSnapshot p,
        float baseReqRating,
        ModConfig cfg,
        out bool isLowerLeagueFarOver)
    {
        isLowerLeagueFarOver = false;
        float leaguePenalty = 0f;

        if (cfg.EnableLeagueReputationModifier.Value && p.LeagueReputation > 0)
        {
            int cap = GetLeagueNormalPACap(p.LeagueReputation, p.Age, p.YouthFacilityRating);
            int over = Math.Max(0, p.PA - cap);
            if (over > 0)
            {
                if (p.LeagueReputation >= 145)
                {
                    leaguePenalty = Math.Min(0.45f, 0.020f * over);
                }
                else
                {
                    leaguePenalty = Math.Min(0.90f, 0.040f * over);
                    if (over > 10)
                        isLowerLeagueFarOver = true;
                }
            }
        }

        float eliteFloor = p.PA > 165 ? 7.30f + 0.008f * (p.PA - 165) : 0f;
        float combined = baseReqRating + leaguePenalty;
        if (isLowerLeagueFarOver)
            combined = Math.Min(combined, cfg.OverqualifiedMinRating.Value);

        return Math.Max(combined, eliteFloor);
    }

    private static int EvaluateGrowth(
        in PlayerSnapshot p,
        PlayerHistoryEntry history,
        int deltaMinutes,
        int maxGrowthAge,
        float facGrowthMult,
        float effFacility,
        ModConfig cfg,
        Random rng,
        out string reason)
    {
        reason = "";

        float minutesFactor = ComputeMinutesFactor(p.SeasonMinutes, cfg.MinSeasonMinutesForGrowth.Value);
        if (minutesFactor <= 0f ||
            deltaMinutes < cfg.MinCycleDeltaMinutesForGrowth.Value ||
            p.AverageRating < cfg.RawMinRatingFloor.Value)
        {
            CoolGrowthRemainder(history);
            return 0;
        }

        float adjRating = GetAdjustedRating(in p, cfg);
        int gap = p.PA - p.CA;
        bool nearCeiling = gap <= cfg.NearCeilingMaxGap.Value || p.CA >= (int)(p.PA * 0.85f);

        bool qualifiesPath1 = nearCeiling && adjRating >= cfg.MinRatingNearCeiling.Value;
        float breakoutThreshold = p.Age <= 17
            ? cfg.MinRatingProdigyU17.Value
            : (p.Age <= 25 ? cfg.MinRatingBreakoutU25.Value : cfg.MinRatingBreakout26To27.Value);
        bool qualifiesPath2 = p.Age <= maxGrowthAge && adjRating >= breakoutThreshold;

        int effectiveHighCycleMins = GetEffectiveHighCycleMinutes(cfg);
        int extremeCycleMins = (int)Math.Round(effectiveHighCycleMins * 1.25f);

        bool qualifiesIronman = cfg.EnableWorkloadBonus.Value &&
                                !qualifiesPath1 &&
                                !qualifiesPath2 &&
                                nearCeiling &&
                                p.Age <= maxGrowthAge &&
                                adjRating >= cfg.IronmanMinRating.Value &&
                                (p.SeasonMinutes >= cfg.IronmanSeasonMinutes.Value || deltaMinutes >= effectiveHighCycleMins);

        if (!qualifiesPath1 && !qualifiesPath2 && !qualifiesIronman)
        {
            CoolGrowthRemainder(history);
            return 0;
        }

        float baseReqRating = qualifiesPath1
            ? cfg.MinRatingNearCeiling.Value
            : (qualifiesPath2 ? breakoutThreshold : cfg.IronmanMinRating.Value);

        float totalReqAdj = ComputeRequiredAdjustedRating(in p, baseReqRating, cfg, out bool isLowerLeagueFarOver);
        if (adjRating < totalReqAdj)
        {
            CoolGrowthRemainder(history);
            return 0;
        }

        double bAge = ComputeAgePlasticity(p.Age, p.IsGoalkeeper);
        if (bAge <= 0.0)
            return 0;

        double mPerf;
        if (qualifiesIronman)
        {
            mPerf = 0.52;
        }
        else
        {
            double er = Math.Max(0.0, adjRating - totalReqAdj);
            mPerf = 0.68 + 1.45 * (er / (er + 0.35));
        }

        double mEffort = 1.0;
        if (cfg.EnableWorkloadBonus.Value && adjRating >= cfg.IronmanMinRating.Value)
        {
            if (deltaMinutes >= extremeCycleMins)
                mEffort = 1.20;
            else if (deltaMinutes >= effectiveHighCycleMins)
                mEffort = 1.12;
        }

        int det = GetOrDefault(p.Determination, 11);
        int prof = GetOrDefault(p.Professionalism, 11);
        int amb = GetOrDefault(p.Ambition, 11);
        float personalityAvg = (det + prof + amb) / 3.0f;
        double mPers = Math.Clamp(0.50f + (personalityAvg - 6.0f) * 0.065f, 0.35f, 1.45f);

        double mLiga = ComputeLeagueMultiplier(in p, cfg);
        double mMundo = ComputeWorldRarityMultiplier(p.PA);
        double periodScale = Math.Clamp(cfg.EvaluationPeriodDays.Value / 30.0, 0.25, 3.0);

        double mu = bAge * mPerf * mLiga * mMundo * minutesFactor * mPers * facGrowthMult * mEffort * periodScale;
        if (mu <= 0.0)
            return 0;

        // Conservação total dos decimais com variância orgânica (limiar mensal [0.80, 1.20])
        double tildeMu = mu * (0.85 + rng.NextDouble() * 0.30);
        double accumulated = history.GrowthRemainder + tildeMu;
        double threshold = 0.80 + rng.NextDouble() * 0.40;

        if (accumulated < threshold)
        {
            history.GrowthRemainder = (float)Math.Clamp(accumulated, -0.25, 0.99);
            return 0;
        }

        int maxAllowedGain = isLowerLeagueFarOver
            ? Math.Min(2, cfg.MaxPAIncreasePerCycle.Value)
            : cfg.MaxPAIncreasePerCycle.Value;

        accumulated -= 1.0;
        int extra = accumulated >= 1.0 ? (int)Math.Floor(accumulated) : 0;
        int gain = Math.Clamp(1 + extra, 1, maxAllowedGain);
        accumulated -= (gain - 1);
        history.GrowthRemainder = (float)Math.Clamp(accumulated, -0.25, 0.99);

        string pathTag = qualifiesIronman
            ? "Ironman"
            : (qualifiesPath1 && !qualifiesPath2
                ? "NearCeiling"
                : (p.Age <= 17 ? "ProdigyU17" : "Breakout"));
        string adjTag = cfg.EnablePositionRatingOffsets.Value && Math.Abs(p.PositionRatingOffset) >= 0.005f
            ? $",adj={adjRating:F2}"
            : "";
        string facTag = cfg.EnableFacilitiesModifier.Value ? $",Fac={effFacility:F0}" : "";
        string repTag = (cfg.EnableLeagueReputationModifier.Value && p.LeagueReputation > 0) ? $",Rep={p.LeagueReputation}" : "";
        reason = $"{pathTag}(rtg={p.AverageRating:F2}{adjTag},mu={mu:F2},min={p.SeasonMinutes},+{deltaMinutes}m{facTag}{repTag})";
        return gain;
    }

    private static void CoolGrowthRemainder(PlayerHistoryEntry history)
    {
        if (history.GrowthRemainder > 0f)
        {
            history.GrowthRemainder *= 0.80f;
            if (history.GrowthRemainder < 0.02f)
                history.GrowthRemainder = 0f;
        }
    }

    public static int GetExpectedLeaguePA(int leagueRep200, int age, int youthFacilityRating = 0)
    {
        int expected = Math.Clamp((int)Math.Round(leagueRep200 * 0.92), 40, 185);
        // Scale U18 youth floor by club youth facilities (protects top academies without inflating District U18s)
        if (age <= 18)
        {
            int youthFloor = youthFacilityRating is >= 1 and <= 20
                ? Math.Clamp(35 + youthFacilityRating * 5, 45, 135)
                : Math.Min(135, expected + 30);
            expected = Math.Max(expected, youthFloor);
        }
        return expected;
    }

    public static int GetLeagueNormalPACap(int leagueRep200, int age, int youthFacilityRating = 0)
    {
        if (leagueRep200 <= 0) return 0;
        return Math.Min(200, GetExpectedLeaguePA(leagueRep200, age, youthFacilityRating) + 15);
    }

    public static float GetLeagueRequiredRatingFloor(in PlayerSnapshot p, ModConfig cfg)
    {
        if (!cfg.EnableLeagueReputationModifier.Value || p.LeagueReputation <= 0 || p.LeagueReputation >= 140)
            return 0f;

        int cap = GetLeagueNormalPACap(p.LeagueReputation, p.Age, p.YouthFacilityRating);
        int over = Math.Max(0, p.PA - cap);
        if (over <= 0) return 0f;
        float penalty = p.LeagueReputation >= 145
            ? Math.Min(0.45f, 0.020f * over)
            : Math.Min(0.90f, 0.040f * over);
        return Math.Min(cfg.OverqualifiedMinRating.Value, cfg.MinRatingNearCeiling.Value + penalty);
    }

    private static int GetEffectiveHighCycleMinutes(ModConfig cfg)
    {
        float periodScale = Math.Clamp(cfg.EvaluationPeriodDays.Value / 30f, 0.25f, 3.0f);
        return Math.Max(
            cfg.MinCycleDeltaMinutesForGrowth.Value,
            (int)Math.Round(cfg.HighEffortCycleMinutes.Value * periodScale));
    }

    public static bool TryClassifyRadar(
        in PlayerSnapshot p,
        PlayerHistoryEntry? history,
        ModConfig cfg,
        out RadarStatus status,
        out string tag,
        out string summary)
    {
        status = RadarStatus.TrendingUp;
        tag = "";
        summary = "";

        if (p.IsRetired || p.PA <= 0 || p.CA <= 0 || p.Age < 16 || p.Age > 29)
            return false;

        if (!p.IsActiveLeague && !p.IsOnActiveLoan)
            return false;

        int deltaMinutes = history != null
            ? Math.Max(0, p.SeasonMinutes - history.LastSeasonMinutes)
            : Math.Min(p.SeasonMinutes, 200);
        int sixMonthMins = history != null
            ? Math.Max(p.SeasonMinutes, history.SixMonthMinutesAccumulator)
            : p.SeasonMinutes;

        float adjRating = GetAdjustedRating(in p, cfg);
        float posOffset = cfg.EnablePositionRatingOffsets.Value ? p.PositionRatingOffset : 0f;

        int maxGrowthAge = p.IsGoalkeeper ? 29 : 27;
        int gap = p.PA - p.CA;
        bool nearCeiling = gap <= cfg.NearCeilingMaxGap.Value || p.CA >= (int)(p.PA * 0.85f);
        float breakoutThreshold = p.Age <= 17
            ? cfg.MinRatingProdigyU17.Value
            : (p.Age <= 25 ? cfg.MinRatingBreakoutU25.Value : cfg.MinRatingBreakout26To27.Value);

        int effectiveHighCycleMins = GetEffectiveHighCycleMinutes(cfg);
        bool qualifiesPath1 = nearCeiling && adjRating >= cfg.MinRatingNearCeiling.Value;
        bool qualifiesPath2 = adjRating >= breakoutThreshold;
        bool meetsIronman = cfg.EnableWorkloadBonus.Value &&
                            !qualifiesPath1 &&
                            !qualifiesPath2 &&
                            nearCeiling &&
                            adjRating >= cfg.IronmanMinRating.Value &&
                            (p.SeasonMinutes >= cfg.IronmanSeasonMinutes.Value || deltaMinutes >= effectiveHighCycleMins);

        float baseReqAdj = qualifiesPath1
            ? cfg.MinRatingNearCeiling.Value
            : (qualifiesPath2 ? breakoutThreshold : cfg.IronmanMinRating.Value);
        float totalReqAdj = ComputeRequiredAdjustedRating(in p, baseReqAdj, cfg, out _);

        bool meetsGrowthRating = (qualifiesPath1 || qualifiesPath2 || meetsIronman) &&
                                 p.AverageRating >= cfg.RawMinRatingFloor.Value &&
                                 adjRating >= totalReqAdj;

        if (p.Age <= maxGrowthAge && p.PA < 200 && p.AverageRating > 0.1f && meetsGrowthRating)
        {
            string rtg = p.AverageRating.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            float requiredRawVal = Math.Max(cfg.RawMinRatingFloor.Value, totalReqAdj - posOffset);
            string reqRtg = requiredRawVal.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            int needSeason = Math.Max(0, cfg.MinSeasonMinutesForGrowth.Value - p.SeasonMinutes);
            int needCycle = Math.Max(0, cfg.MinCycleDeltaMinutesForGrowth.Value - deltaMinutes);

            if (p.SeasonMinutes >= cfg.MinSeasonMinutesForGrowth.Value)
            {
                status = RadarStatus.TrendingUp;
                if (needCycle == 0)
                {
                    tag = meetsIronman ? "Ironman" : "On Track";
                    summary = $"On track ({rtg} avg >= {reqRtg}, {p.SeasonMinutes}m). Maintain form until the next evaluation for a potential boost.";
                }
                else
                {
                    tag = "In Window";
                    summary = $"Needs {needCycle} more cycle mins with avg rating >= {reqRtg} (currently {rtg} avg, {p.SeasonMinutes}m) to remain eligible for a boost.";
                }
                return true;
            }

            if (p.SeasonMinutes >= 90)
            {
                status = RadarStatus.NeedsMinutes;
                tag = "Needs Minutes";
                int neededMins = Math.Max(needSeason, needCycle);
                summary = $"Needs at least {neededMins} more mins with avg rating >= {reqRtg} (currently {rtg} avg, {p.SeasonMinutes}m) to unlock a potential boost.";
                return true;
            }
        }

        if ((p.IsGoalkeeper && cfg.GoalkeepersImmuneToDecay.Value) || p.PA <= p.CA)
            return false;

        int injTier = history?.PenalizedInjuryTierThisSeason ?? 0;
        if (p.Age < 18)
        {
            if (p.DaysMissedThisSeason >= Math.Max(60, cfg.CatastrophicInjuryDays.Value - 30) && injTier < 2)
            {
                status = RadarStatus.InjuryRisk;
                tag = "Medical Alert";
                summary = $"Extended layoff ({p.DaysMissedThisSeason} days missed) is approaching catastrophic risk for a youth player's ceiling.";
                return true;
            }
        }
        else if (p.DaysMissedThisSeason >= Math.Max(60, cfg.SevereInjuryDays.Value - 20) && injTier < 1)
        {
            status = RadarStatus.InjuryRisk;
            tag = "Medical Alert";
            summary = $"Prolonged injury spell ({p.DaysMissedThisSeason} days missed) puts his maximum potential at risk.";
            return true;
        }

        if (p.Age >= cfg.MinAgeForInactivityDecay.Value && p.Age <= cfg.MaxAgeForInactivityDecay.Value)
        {
            if (sixMonthMins < cfg.MinMinutesPer6Months.Value &&
                p.DaysMissedThisSeason < 60 &&
                (p.AverageRating <= 0.1f || adjRating < cfg.ProtectedSubMinRating.Value))
            {
                status = RadarStatus.StagnationRisk;
                tag = "Low Minutes";
                int missing6M = Math.Max(1, cfg.MinMinutesPer6Months.Value - sixMonthMins);
                summary = $"Needs at least {missing6M} more mins (6-month min: {cfg.MinMinutesPer6Months.Value}m) or a loan to avoid potential stagnation.";
                return true;
            }

            if (cfg.EnableFlopDecay.Value &&
                sixMonthMins >= 500 &&
                p.AverageRating > 0.1f &&
                adjRating <= cfg.FlopMaxRating.Value)
            {
                string rtg = p.AverageRating.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                float rawFlopMax = Math.Max(4.00f, cfg.FlopMaxRating.Value - posOffset);
                string flopMax = rawFlopMax.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                status = RadarStatus.FormRisk;
                tag = "Form Alert";
                summary = $"Disastrous form ({rtg} avg <= {flopMax} over {sixMonthMins}m). Needs rating > {flopMax} to avoid potential loss.";
                return true;
            }
        }

        return false;
    }

    private static int EvaluateUnloadedInternationalMicroBuff(
        in PlayerSnapshot p,
        ModConfig cfg,
        Random rng,
        out string reason)
    {
        reason = "";
        int det = GetOrDefault(p.Determination, 11);
        int prof = GetOrDefault(p.Professionalism, 11);
        int amb = GetOrDefault(p.Ambition, 11);
        float personalityMult = Math.Clamp(0.50f + ((det + prof + amb) / 3.0f - 6.0f) * 0.065f, 0.35f, 1.45f);
        float softCapMult = p.PA < 145 ? 0.85f : (p.PA < 165 ? 0.55f : 0.30f);

        double prob = Math.Clamp(0.28 * personalityMult * softCapMult, 0.05, 0.45);
        if (rng.NextDouble() > prob)
            return 0;

        int gain = Math.Clamp(rng.Next(1, 3), 1, cfg.MaxPAIncreasePerCycle.Value);
        reason = $"UnloadedIntl(apps={p.InternationalApps},rtg={p.InternationalRating:F2})";
        return gain;
    }

    private static int EvaluateInjuryDecay(
        in PlayerSnapshot p,
        PlayerHistoryEntry history,
        float facDecayMult,
        float effFacility,
        ModConfig cfg,
        Random rng,
        out string reason)
    {
        reason = "";
        if (p.PA <= p.CA)
            return 0;

        // Sub-18 protegidos contra lesões < 180 dias
        if (p.Age < 18)
        {
            if (p.DaysMissedThisSeason >= cfg.CatastrophicInjuryDays.Value && history.PenalizedInjuryTierThisSeason < 2)
            {
                history.PenalizedInjuryTierThisSeason = 2;
                double probU18 = Math.Clamp(0.40 * facDecayMult, 0.15, 0.65);
                if (rng.NextDouble() > probU18)
                    return 0;

                int rawU18 = rng.Next(1, 3); // -1 a -2
                int finalU18 = Math.Clamp(Math.Max(1, (int)Math.Round(rawU18 * facDecayMult)), 1, cfg.MaxPADecayPerCycle.Value);
                reason = $"CatastrophicInjuryU18({p.DaysMissedThisSeason}d,Fac={effFacility:F0})";
                return -finalU18;
            }
            return 0;
        }

        int rawPenalty = 0;
        double triggerProb = 0.0;
        string tierTag = "";

        if (p.DaysMissedThisSeason >= cfg.CatastrophicInjuryDays.Value && history.PenalizedInjuryTierThisSeason < 2)
        {
            history.PenalizedInjuryTierThisSeason = 2;
            triggerProb = Math.Clamp(0.70 * facDecayMult, 0.25, 0.90);
            rawPenalty = rng.Next(2, 6); // -2 a -5
            tierTag = $"CatastrophicInjury({p.DaysMissedThisSeason}d,Fac={effFacility:F0})";
        }
        else if (p.DaysMissedThisSeason >= cfg.SevereInjuryDays.Value && history.PenalizedInjuryTierThisSeason < 1)
        {
            history.PenalizedInjuryTierThisSeason = 1;
            triggerProb = Math.Clamp(0.45 * facDecayMult, 0.15, 0.70);
            rawPenalty = rng.Next(1, 4); // -1 a -3
            tierTag = $"SevereInjury({p.DaysMissedThisSeason}d,Fac={effFacility:F0})";
        }

        if (rawPenalty <= 0 || rng.NextDouble() > triggerProb)
            return 0;

        int det = GetOrDefault(p.Determination, 11);
        int proneness = GetOrDefault(p.InjuryProneness, 10);
        float resilienceMult = 1.0f;
        if (det >= 15) resilienceMult -= 0.25f;
        if (proneness <= 7) resilienceMult -= 0.20f;
        if (p.Age < 22) resilienceMult -= 0.20f;
        if (p.Age >= 25) resilienceMult += 0.15f;
        resilienceMult = Math.Max(0.35f, resilienceMult) * facDecayMult;

        int finalPenalty = Math.Clamp(Math.Max(1, (int)Math.Round(rawPenalty * resilienceMult)), 1, cfg.MaxPADecayPerCycle.Value);
        reason = tierTag;
        return -finalPenalty;
    }

    private static int GetOrDefault(int attrValue, int fallback) =>
        attrValue is >= 1 and <= 20 ? attrValue : fallback;

    public static bool TryClassifyTraining(
        in PlayerSnapshot p,
        PlayerHistoryEntry? history,
        ModConfig cfg,
        out TrainingAdviceStatus status,
        out string tag,
        out string summary,
        out bool isNearCeiling)
    {
        status = TrainingAdviceStatus.OnSchedule;
        tag = "";
        summary = "";
        isNearCeiling = false;

        int maxProspectAge = p.IsGoalkeeper ? 25 : 23;
        if (p.IsRetired || p.CA <= 0 || p.PA <= 0 || p.Age < 16 || p.Age > maxProspectAge)
            return false;

        int gap = p.PA - p.CA;
        isNearCeiling = gap <= cfg.NearCeilingMaxGap.Value || p.CA >= (int)(p.PA * 0.85f);
        if (gap < 5)
            return false;

        int pp20 = StaffReportStore.NormalizePotential20(p.PA);
        int gp20 = StaffReportStore.NormalizeGrowingPotential20(p.CA, p.PA, p.Age);
        int eg20 = StaffReportStore.ComputeEaseOfGrowth20(p.Age, p.Professionalism, p.Ambition, p.Determination, p.DaysMissedThisSeason);

        int lastSeasonMins = history?.LastSeasonMinutes ?? 0;
        int deltaMinutes = Math.Max(0, p.SeasonMinutes - lastSeasonMins);

        if (p.IsCurrentlyInjured || p.DaysMissedThisSeason >= 45 || (p.InjuryProneness >= 15 && deltaMinutes >= 300))
        {
            status = TrainingAdviceStatus.ManageLoad;
            tag = "Manage Load";
            summary = p.IsCurrentlyInjured
                ? $"Currently injured ({p.DaysMissedThisSeason}d missed) — protect development with lighter training load during recovery."
                : $"High injury load ({p.DaysMissedThisSeason}d missed) — keep training intensity moderate and monitor fatigue.";
            return true;
        }

        // Titulares seniores já afirmados perto do teto não precisam de aparecer em Prospects
        if (isNearCeiling && (gap <= 10 || (p.Age >= 21 && p.SeasonMinutes >= 450)))
            return false;

        int lc20 = StaffReportStore.NormalizeLeagueCap20(p.LeagueReputation, p.Age, p.YouthFacilityRating);
        int topProspectMinPp = lc20 > 0 ? Math.Clamp(lc20, 7, 14) : 14;

        if (!isNearCeiling &&
            pp20 >= topProspectMinPp &&
            gp20 >= 10 &&
            (p.Professionalism == 0 || p.Professionalism >= 12))
        {
            status = TrainingAdviceStatus.PushIntensity;
            tag = "Top Prospect";
            summary = p.SeasonMinutes < 300
                ? $"High-upside prospect (PP {pp20}/20, GP {gp20}/20, EG {eg20}/20) — prioritize competitive minutes (B-Team/Loan) and focused training."
                : $"High-upside prospect (PP {pp20}/20, GP {gp20}/20, EG {eg20}/20) gaining match exposure ({p.SeasonMinutes}m) — keep regular football and high training focus.";
            return true;
        }

        if (!isNearCeiling && p.Age is >= 18 and <= 23 && p.SeasonMinutes < 300)
        {
            status = TrainingAdviceStatus.LoanOrBTeam;
            tag = "Loan / B-Team";
            summary = $"Solid development room (PP {pp20}/20, GP {gp20}/20, EG {eg20}/20) but low minutes ({p.SeasonMinutes}m) — rotate in B-Team/U23 or arrange a loan.";
            return true;
        }

        if (!isNearCeiling && (p.Professionalism is >= 1 and <= 9 || p.Ambition is >= 1 and <= 9))
        {
            status = TrainingAdviceStatus.LowDrive;
            tag = "Needs Mentoring";
            summary = $"Good ceiling (PP {pp20}/20) held back by lower ease of growth (EG {eg20}/20) — pair with a Model Professional mentor.";
            return true;
        }

        status = TrainingAdviceStatus.OnSchedule;
        tag = "Developing";
        summary = $"Developing steadily (PP {pp20}/20, GP {gp20}/20, EG {eg20}/20) toward his projected ceiling.";
        return true;
    }
}

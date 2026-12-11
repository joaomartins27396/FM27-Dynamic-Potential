using System.Globalization;
using System.Text;

namespace FM27DynamicPotential;

internal enum PlayerClubRelation
{
    Squad = 0,
    LoanedOut = 1,
    LoanedIn = 2
}

internal enum ReportCategory
{
    Growth = 0,
    Concern = 1
}

internal enum RadarStatus
{
    TrendingUp = 0,
    NeedsMinutes = 1,
    StagnationRisk = 2,
    FormRisk = 3,
    InjuryRisk = 4
}

internal enum TrainingAdviceStatus
{
    ManageLoad = 0,
    PushIntensity = 1,
    LoanOrBTeam = 2,
    LowDrive = 3,
    OnSchedule = 4
}

internal sealed class ClubTrainingEntry
{
    public int UniqueId { get; init; }
    public string PlayerName { get; init; } = "";
    public int Age { get; init; }
    public PlayerClubRelation Relation { get; init; }
    public TrainingAdviceStatus Status { get; init; }
    public string Tag { get; init; } = "";
    public string Summary { get; init; } = "";
    public int CA { get; init; }
    public int PA { get; init; }
    public bool IsNearCeiling { get; init; }
    public int Professionalism { get; init; }
    public int Ambition { get; init; }
    public int Determination { get; init; }
    public int SeasonMinutes { get; init; }
    public int DaysMissed { get; init; }
    public string TeamName { get; init; } = "";
    public string Position { get; init; } = "";
    public int LeagueReputation { get; init; }
    public float GrowthRemainder { get; init; }
}

internal sealed class ClubRadarEntry
{
    public int UniqueId { get; init; }
    public string PlayerName { get; init; } = "";
    public int Age { get; init; }
    public PlayerClubRelation Relation { get; init; }
    public RadarStatus Status { get; init; }
    public bool IsPositive => Status == RadarStatus.TrendingUp || Status == RadarStatus.NeedsMinutes;
    public string Tag { get; init; } = "";
    public string Summary { get; init; } = "";
    public float AvgRating { get; init; }
    public int SeasonMinutes { get; init; }
    public int DeltaMinutes { get; init; }
    public int DaysMissed { get; init; }
    public int CA { get; init; }
    public int PA { get; init; }
    public string TeamName { get; init; } = "";
    public string Position { get; init; } = "";
    public int LeagueReputation { get; init; }
    public float GrowthRemainder { get; init; }
}

internal sealed class StaffReportEntry
{
    public string GameDate { get; init; } = "";
    public int Cycle { get; init; }
    public int UniqueId { get; init; }
    public string PlayerName { get; init; } = "";
    public int Age { get; init; }
    public PlayerClubRelation Relation { get; init; }
    public ReportCategory Category { get; init; }
    public string ReasonKey { get; init; } = "";
    public string Headline { get; init; } = "";
    public string Message { get; init; } = "";
    public int OldPA { get; init; }
    public int NewPA { get; init; }
    public int CA { get; init; }
    public float AvgRating { get; init; }
    public int SeasonMinutes { get; init; }
    public float FacilityRating { get; init; }
    public string AssistantName { get; init; } = "Coaching Staff";
    public bool IsRead { get; set; }
    public string TeamName { get; init; } = "";
    public string Position { get; init; } = "";
    public int LeagueReputation { get; init; }
    public float GrowthRemainder { get; init; }
}

internal sealed class StaffReportStore
{
    private const int MaxStoredEntries = 200;

    private readonly string _bepInExRootPath;
    private readonly string _stateDir;
    private readonly List<StaffReportEntry> _entries = new();
    private readonly List<ClubRadarEntry> _radarEntries = new();
    private readonly List<ClubTrainingEntry> _trainingEntries = new();
    private readonly List<int> _humanClubDbIndices = new();
    private readonly object _sync = new();

    public string SaveKey { get; private set; } = "default";
    public string ClubName { get; set; } = "Your Club";
    public string AssistantName { get; set; } = "Coaching Staff";
    public string RadarUpdatedDate { get; private set; } = "";
    public int LastRadarRefreshTotalDays { get; set; } = -1;

    public StaffReportStore(string bepInExRootPath)
    {
        _bepInExRootPath = bepInExRootPath;
        _stateDir = Path.Combine(bepInExRootPath, "config", "FM27DynamicPotential_State");
    }

    public int UnreadCount
    {
        get
        {
            lock (_sync)
            {
                int count = 0;
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (!_entries[i].IsRead) count++;
                }
                return count;
            }
        }
    }

    public int TotalCount
    {
        get
        {
            lock (_sync) return _entries.Count;
        }
    }

    public List<StaffReportEntry> GetSnapshot()
    {
        lock (_sync) return new List<StaffReportEntry>(_entries);
    }

    public int RadarCount
    {
        get
        {
            lock (_sync) return _radarEntries.Count;
        }
    }

    public List<ClubRadarEntry> GetRadarSnapshot()
    {
        lock (_sync) return new List<ClubRadarEntry>(_radarEntries);
    }

    public int TrainingCount
    {
        get
        {
            lock (_sync) return _trainingEntries.Count;
        }
    }

    public List<ClubTrainingEntry> GetTrainingSnapshot()
    {
        lock (_sync) return new List<ClubTrainingEntry>(_trainingEntries);
    }

    public void SetTrainingSnapshot(IReadOnlyList<ClubTrainingEntry> entries)
    {
        lock (_sync)
        {
            _trainingEntries.Clear();
            _trainingEntries.AddRange(entries);
            _trainingEntries.Sort((a, b) =>
            {
                int scoreA = ComputeProspectSortScore(a);
                int scoreB = ComputeProspectSortScore(b);
                int cmp = scoreB.CompareTo(scoreA);
                if (cmp != 0) return cmp;
                return string.Compare(a.PlayerName, b.PlayerName, StringComparison.OrdinalIgnoreCase);
            });
            SaveTrainingLocked();
        }
    }

    public static int NormalizePotential20(int pa) =>
        Math.Clamp((int)Math.Round(pa / 10.0), 1, 20);

    public static int NormalizeLeagueCap20(int leagueRep200, int age, int youthFacilityRating = 0)
    {
        int cap = DynamicPotentialEvaluator.GetLeagueNormalPACap(leagueRep200, age, youthFacilityRating);
        return cap > 0 ? Math.Clamp((int)Math.Round(cap / 10.0), 1, 20) : 0;
    }

    public static int NormalizeGrowingPotential20(int ca, int pa, int age)
    {
        int gap = Math.Max(0, pa - ca);
        float ageMult = age <= 18 ? 1.15f : (age <= 20 ? 1.05f : (age <= 22 ? 0.95f : (age <= 24 ? 0.80f : 0.65f)));
        return Math.Clamp((int)Math.Round((gap / 2.5f) * ageMult), 1, 20);
    }

    public static int ComputeEaseOfGrowth20(int age, int prof, int amb, int det, int daysMissed)
    {
        int sum = 0, count = 0;
        if (prof is >= 1 and <= 20) { sum += prof; count++; }
        if (amb is >= 1 and <= 20) { sum += amb; count++; }
        if (det is >= 1 and <= 20) { sum += det; count++; }
        double baseDrive = count > 0 ? (double)sum / count : 10.0;

        double ageAdj = age <= 18 ? 2.5 : (age <= 20 ? 1.5 : (age <= 22 ? 0.0 : (age <= 23 ? -1.5 : -2.5)));
        double injuryAdj = daysMissed >= 60 ? -2.5 : (daysMissed >= 30 ? -1.0 : 0.0);

        return Math.Clamp((int)Math.Round(baseDrive + ageAdj + injuryAdj), 1, 20);
    }

    private static int ComputeProspectSortScore(ClubTrainingEntry e)
    {
        int pp = NormalizePotential20(e.PA);
        int gp = NormalizeGrowingPotential20(e.CA, e.PA, e.Age);
        int eg = ComputeEaseOfGrowth20(e.Age, e.Professionalism, e.Ambition, e.Determination, e.DaysMissed);
        return (pp * 3) + (gp * 2) + eg;
    }

    public List<int> GetHumanClubDbIndicesSnapshot()
    {
        lock (_sync) return new List<int>(_humanClubDbIndices);
    }

    public void SetRadarSnapshot(string gameDate, int totalDays, IReadOnlyList<ClubRadarEntry> entries, IReadOnlyList<int>? humanClubDbIndices = null)
    {
        lock (_sync)
        {
            RadarUpdatedDate = gameDate ?? "";
            if (totalDays >= 0) LastRadarRefreshTotalDays = totalDays;
            _radarEntries.Clear();
            _radarEntries.AddRange(entries);
            _radarEntries.Sort((a, b) =>
            {
                int cmp = a.Status.CompareTo(b.Status);
                if (cmp != 0) return cmp;
                cmp = b.AvgRating.CompareTo(a.AvgRating);
                if (cmp != 0) return cmp;
                return b.SeasonMinutes.CompareTo(a.SeasonMinutes);
            });

            if (humanClubDbIndices != null && humanClubDbIndices.Count > 0)
            {
                _humanClubDbIndices.Clear();
                _humanClubDbIndices.AddRange(humanClubDbIndices);
            }

            SaveRadarLocked();
        }
    }

    public void LoadForSave(string saveKey)
    {
        lock (_sync)
        {
            SaveKey = string.IsNullOrWhiteSpace(saveKey) ? "default" : saveKey;
            _entries.Clear();
            _radarEntries.Clear();
            _trainingEntries.Clear();
            _humanClubDbIndices.Clear();
            RadarUpdatedDate = "";
            LastRadarRefreshTotalDays = -1;

            try
            {
                string path = GetReportFilePath();
                if (File.Exists(path))
                {
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                        string[] cols = line.Split('\t');
                        if (cols.Length < 18) continue;

                        if (!int.TryParse(cols[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cycle)) continue;
                        if (!int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid)) continue;
                        if (!int.TryParse(cols[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int age)) continue;
                        if (!Enum.TryParse<PlayerClubRelation>(cols[5], out var relation)) relation = PlayerClubRelation.Squad;
                        if (!Enum.TryParse<ReportCategory>(cols[6], out var category)) category = ReportCategory.Growth;
                        if (!int.TryParse(cols[10], NumberStyles.Integer, CultureInfo.InvariantCulture, out int oldPa)) continue;
                        if (!int.TryParse(cols[11], NumberStyles.Integer, CultureInfo.InvariantCulture, out int newPa)) continue;
                        if (!int.TryParse(cols[12], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ca)) continue;
                        if (!float.TryParse(cols[13], NumberStyles.Float, CultureInfo.InvariantCulture, out float avgRtg)) avgRtg = 0f;
                        if (!int.TryParse(cols[14], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mins)) mins = 0;
                        if (!float.TryParse(cols[15], NumberStyles.Float, CultureInfo.InvariantCulture, out float facRtg)) facRtg = 10f;
                        bool isRead = cols[17].Trim() == "1" || cols[17].Trim().Equals("true", StringComparison.OrdinalIgnoreCase);

                        _entries.Add(new StaffReportEntry
                        {
                            GameDate = UnescapeField(cols[0]),
                            Cycle = cycle,
                            UniqueId = uid,
                            PlayerName = UnescapeField(cols[3]),
                            Age = age,
                            Relation = relation,
                            Category = category,
                            ReasonKey = UnescapeField(cols[7]),
                            Headline = UnescapeField(cols[8]),
                            Message = UnescapeField(cols[9]),
                            OldPA = oldPa,
                            NewPA = newPa,
                            CA = ca,
                            AvgRating = avgRtg,
                            SeasonMinutes = mins,
                            FacilityRating = facRtg,
                            AssistantName = UnescapeField(cols[16]),
                            IsRead = isRead,
                            TeamName = cols.Length > 18 ? UnescapeField(cols[18]) : "",
                            Position = cols.Length > 19 ? UnescapeField(cols[19]) : ""
                        });
                    }

                    if (_entries.Count > 0 && !string.IsNullOrWhiteSpace(_entries[0].AssistantName))
                        AssistantName = _entries[0].AssistantName;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[DynamicPotential] Failed to load staff reports: {ex.Message}");
            }

            LoadRadarLocked();
            LoadTrainingLocked();
        }
    }

    public void AddCycleEntries(IReadOnlyList<StaffReportEntry> newEntries, bool writeTextFile)
    {
        if (newEntries.Count == 0) return;

        lock (_sync)
        {
            // Insert newest cycle entries at the front so newest always appear first
            for (int i = newEntries.Count - 1; i >= 0; i--)
                _entries.Insert(0, newEntries[i]);

            if (_entries.Count > MaxStoredEntries)
                _entries.RemoveRange(MaxStoredEntries, _entries.Count - MaxStoredEntries);

            SaveLocked();
            if (writeTextFile)
                WriteTextSummaryLocked();
        }
    }

    public void MarkAllRead()
    {
        lock (_sync)
        {
            bool changed = false;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!_entries[i].IsRead)
                {
                    _entries[i].IsRead = true;
                    changed = true;
                }
            }
            if (changed) SaveLocked();
        }
    }

    public static StaffReportEntry BuildReportEntry(
        string gameDate,
        int cycle,
        int uniqueId,
        string playerName,
        int age,
        PlayerClubRelation relation,
        int ca,
        int oldPa,
        int newPa,
        float avgRating,
        int seasonMinutes,
        int injuredDays,
        float facilityRating,
        string reason,
        string assistantName,
        string teamName,
        string position)
    {
        int delta = newPa - oldPa;
        string reasonKey = ExtractReasonKey(reason);
        ReportCategory category = delta >= 0 ? ReportCategory.Growth : ReportCategory.Concern;
        string staff = string.IsNullOrWhiteSpace(assistantName) ? "Coaching Staff" : assistantName;

        string relationContext = relation switch
        {
            PlayerClubRelation.LoanedOut => " while out on loan",
            PlayerClubRelation.LoanedIn => " during his loan spell with us",
            _ => ""
        };

        var (headline, message) = BuildNarrative(
            reasonKey, delta, playerName, age, avgRating, seasonMinutes, injuredDays, relationContext);

        return new StaffReportEntry
        {
            GameDate = gameDate,
            Cycle = cycle,
            UniqueId = uniqueId,
            PlayerName = playerName,
            Age = age,
            Relation = relation,
            Category = category,
            ReasonKey = reasonKey,
            Headline = headline,
            Message = message,
            OldPA = oldPa,
            NewPA = newPa,
            CA = ca,
            AvgRating = avgRating,
            SeasonMinutes = seasonMinutes,
            FacilityRating = facilityRating,
            AssistantName = staff,
            IsRead = false,
            TeamName = teamName,
            Position = position
        };
    }

    private static (string Headline, string Message) BuildNarrative(
        string reasonKey,
        int delta,
        string name,
        int age,
        float avgRating,
        int seasonMinutes,
        int injuredDays,
        string relationContext)
    {
        string rtg = avgRating.ToString("F2", CultureInfo.InvariantCulture);

        return reasonKey switch
        {
            "ProdigyU17" => (
                "Academy Prodigy Surging",
                $"Your coaching staff believes {name} ({age}) is developing far ahead of schedule{relationContext}. Performances at this level ({rtg} avg over {seasonMinutes} mins) suggest a genuinely higher ceiling than previously projected."
            ),
            "Breakout" when delta >= 3 => (
                "Major Breakthrough",
                $"Scouts and coaches are raving about {name}'s ({age}) remarkable leap in form{relationContext} ({rtg} avg over {seasonMinutes} mins). His long-term potential appears to have risen significantly."
            ),
            "Breakout" => (
                "Exceeding Expectations",
                $"{name} ({age}) has consistently impressed in recent matches{relationContext} ({rtg} avg over {seasonMinutes} mins). Staff reports indicate encouraging signs of a higher development ceiling."
            ),
            "NearCeiling" => (
                "Pushing Past Projected Ceiling",
                $"Despite already approaching his earlier projection, {name}'s ({age}) strong form{relationContext} ({rtg} avg) suggests he still has room to grow further."
            ),
            "Ironman" => (
                "Relentless Workrate & Consistency",
                $"Coaches highlight {name}'s ({age}) remarkable durability and relentless workload{relationContext} ({seasonMinutes} mins, {rtg} avg). His sustained competitive exposure is pushing his development ceiling higher."
            ),
            "CatastrophicInjury" or "CatastrophicInjuryU18" => (
                "Severe Setback to Potential",
                $"Following a devastating injury spell ({injuredDays} days out), medical and coaching staff fear {name} ({age}) may struggle to reach his original projected ceiling."
            ),
            "SevereInjury" => (
                "Injury Development Concern",
                $"The medical and coaching staff warn that {name}'s ({age}) prolonged layoff ({injuredDays} days missed) may have slightly curtailed his maximum development ceiling."
            ),
            "Inactivity" => (
                "Stagnation Warning",
                $"Coaches are concerned that {name}'s ({age}) severe lack of competitive football over the past 6 months is starting to erode his long-term potential. Consider a loan or more minutes."
            ),
            "Flop" => (
                "Form & Trajectory Warning",
                $"After a difficult run of performances{relationContext} ({rtg} avg across regular minutes), the coaching staff has revised down expectations for {name}'s ({age}) ultimate ceiling."
            ),
            _ when delta > 0 => (
                "Positive Development Trend",
                $"Your coaching staff reports encouraging development from {name} ({age}){relationContext}, whose overall trajectory appears stronger than earlier estimates."
            ),
            _ => (
                "Development Concern",
                $"Your coaching staff notes a slight dip in {name}'s ({age}) long-term development outlook{relationContext}."
            )
        };
    }

    private static string ExtractReasonKey(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return "Unknown";
        int idx = reason.IndexOf('(');
        return idx > 0 ? reason.Substring(0, idx).Trim() : reason.Trim();
    }

    private string GetReportFilePath() => Path.Combine(_stateDir, $"{SaveKey}.reports.tsv");

    private void SaveLocked()
    {
        try
        {
            Directory.CreateDirectory(_stateDir);
            var sb = new StringBuilder();
            sb.AppendLine("# GameDate\tCycle\tUniqueId\tPlayerName\tAge\tRelation\tCategory\tReasonKey\tHeadline\tMessage\tOldPA\tNewPA\tCA\tAvgRating\tSeasonMinutes\tFacilityRating\tAssistantName\tIsRead");

            foreach (var e in _entries)
            {
                sb.Append(EscapeField(e.GameDate)).Append('\t')
                  .Append(e.Cycle.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.UniqueId.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeField(e.PlayerName)).Append('\t')
                  .Append(e.Age.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.Relation.ToString()).Append('\t')
                  .Append(e.Category.ToString()).Append('\t')
                  .Append(EscapeField(e.ReasonKey)).Append('\t')
                  .Append(EscapeField(e.Headline)).Append('\t')
                  .Append(EscapeField(e.Message)).Append('\t')
                  .Append(e.OldPA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.NewPA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.CA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.AvgRating.ToString("F2", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.SeasonMinutes.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.FacilityRating.ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeField(e.AssistantName)).Append('\t')
                  .Append(e.IsRead ? "1" : "0").Append('\t')
                  .Append(EscapeField(e.TeamName)).Append('\t')
                  .Append(EscapeField(e.Position))
                  .AppendLine();
            }

            File.WriteAllText(GetReportFilePath(), sb.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to save staff reports: {ex.Message}");
        }
    }

    private void WriteTextSummaryLocked()
    {
        try
        {
            string outPath = Path.Combine(_bepInExRootPath, "FM27DynamicPotential_StaffReport.txt");
            var sb = new StringBuilder();
            sb.AppendLine($"=== {ClubName} — Staff Development Report ===");
            sb.AppendLine($"From: {AssistantName}");
            sb.AppendLine();

            foreach (var e in _entries)
            {
                string tag = e.Relation switch
                {
                    PlayerClubRelation.LoanedOut => "Loaned Out",
                    PlayerClubRelation.LoanedIn => "Loaned In",
                    _ => "Club"
                };
                sb.AppendLine($"[{e.GameDate} | Cycle #{e.Cycle}] [{tag}] {e.Headline}: {e.PlayerName} ({e.Age}y)");
                sb.AppendLine($"  {e.Message}");
                if (Plugin.ModCfg.ShowExactNumbersInReport.Value)
                {
                    int delta = e.NewPA - e.OldPA;
                    string sign = delta >= 0 ? $"+{delta}" : delta.ToString(CultureInfo.InvariantCulture);
                    sb.AppendLine($"  [Debug PA: {e.OldPA} -> {e.NewPA} ({sign}) | CA: {e.CA} | Facilities: {e.FacilityRating:F1}]");
                }
                sb.AppendLine();
            }

            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to write staff report text file: {ex.Message}");
        }
    }

    private string GetRadarFilePath() => Path.Combine(_stateDir, $"{SaveKey}.radar.tsv");

    private void LoadRadarLocked()
    {
        try
        {
            string path = GetRadarFilePath();
            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("#DATE\t", StringComparison.Ordinal))
                {
                    RadarUpdatedDate = line.Substring(6).Trim();
                    continue;
                }
                if (line.StartsWith("#DAYS\t", StringComparison.Ordinal))
                {
                    if (int.TryParse(line.Substring(6).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int days))
                        LastRadarRefreshTotalDays = days;
                    continue;
                }
                if (line.StartsWith("#INDICES\t", StringComparison.Ordinal))
                {
                    foreach (string tok in line.Substring(9).Split(','))
                    {
                        if (int.TryParse(tok.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) && idx >= 0)
                            _humanClubDbIndices.Add(idx);
                    }
                    continue;
                }
                if (line.StartsWith("#")) continue;

                string[] cols = line.Split('\t');
                if (cols.Length < 12) continue;

                if (!int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid)) continue;
                if (!int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int age)) continue;
                if (!Enum.TryParse<PlayerClubRelation>(cols[3], out var relation)) relation = PlayerClubRelation.Squad;
                if (!Enum.TryParse<RadarStatus>(cols[4], out var status)) status = RadarStatus.TrendingUp;
                if (!float.TryParse(cols[7], NumberStyles.Float, CultureInfo.InvariantCulture, out float avgRtg)) avgRtg = 0f;
                if (!int.TryParse(cols[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mins)) mins = 0;
                if (!int.TryParse(cols[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out int deltaM)) deltaM = 0;
                if (!int.TryParse(cols[10], NumberStyles.Integer, CultureInfo.InvariantCulture, out int daysMissed)) daysMissed = 0;
                if (!int.TryParse(cols[11], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ca)) ca = 0;
                int pa = cols.Length > 12 && int.TryParse(cols[12], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedPa) ? parsedPa : 0;

                _radarEntries.Add(new ClubRadarEntry
                {
                    UniqueId = uid,
                    PlayerName = UnescapeField(cols[1]),
                    Age = age,
                    Relation = relation,
                    Status = status,
                    Tag = UnescapeField(cols[5]),
                    Summary = UnescapeField(cols[6]),
                    AvgRating = avgRtg,
                    SeasonMinutes = mins,
                    DeltaMinutes = deltaM,
                    DaysMissed = daysMissed,
                    CA = ca,
                    PA = pa,
                    TeamName = cols.Length > 13 ? UnescapeField(cols[13]) : "",
                    Position = cols.Length > 14 ? UnescapeField(cols[14]) : "",
                    LeagueReputation = cols.Length > 15 && int.TryParse(cols[15], NumberStyles.Integer, CultureInfo.InvariantCulture, out int lRep) ? lRep : 0,
                    GrowthRemainder = cols.Length > 16 && float.TryParse(cols[16], NumberStyles.Float, CultureInfo.InvariantCulture, out float gRem) ? gRem : 0f
                });
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to load club radar: {ex.Message}");
        }
    }

    private void SaveRadarLocked()
    {
        try
        {
            Directory.CreateDirectory(_stateDir);
            var sb = new StringBuilder();
            sb.Append("#DATE\t").AppendLine(EscapeField(RadarUpdatedDate));
            sb.Append("#DAYS\t").AppendLine(LastRadarRefreshTotalDays.ToString(CultureInfo.InvariantCulture));
            if (_humanClubDbIndices.Count > 0)
                sb.Append("#INDICES\t").AppendLine(string.Join(",", _humanClubDbIndices));
            sb.AppendLine("# UniqueId\tPlayerName\tAge\tRelation\tStatus\tTag\tSummary\tAvgRating\tSeasonMinutes\tDeltaMinutes\tDaysMissed\tCA\tPA\tTeamName\tPosition\tLeagueRep\tGrowthRemainder");

            foreach (var e in _radarEntries)
            {
                sb.Append(e.UniqueId.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeField(e.PlayerName)).Append('\t')
                  .Append(e.Age.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.Relation.ToString()).Append('\t')
                  .Append(e.Status.ToString()).Append('\t')
                  .Append(EscapeField(e.Tag)).Append('\t')
                  .Append(EscapeField(e.Summary)).Append('\t')
                  .Append(e.AvgRating.ToString("F2", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.SeasonMinutes.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.DeltaMinutes.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.DaysMissed.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.CA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.PA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeField(e.TeamName)).Append('\t')
                  .Append(EscapeField(e.Position)).Append('\t')
                  .Append(e.LeagueReputation.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.GrowthRemainder.ToString("F4", CultureInfo.InvariantCulture))
                  .AppendLine();
            }

            File.WriteAllText(GetRadarFilePath(), sb.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to save club radar: {ex.Message}");
        }
    }

    private static string EscapeField(string? value)
        => string.IsNullOrEmpty(value) ? "" : value.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");

    private static string UnescapeField(string? value)
        => string.IsNullOrEmpty(value) ? "" : value.Trim();

    private string GetTrainingFilePath() => Path.Combine(_stateDir, $"{SaveKey}.training.tsv");

    private void LoadTrainingLocked()
    {
        string path = GetTrainingFilePath();
        if (!File.Exists(path)) return;

        try
        {
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 15) continue;

                if (!int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid)) continue;
                if (!int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int age)) continue;
                if (!Enum.TryParse<PlayerClubRelation>(cols[3], out var relation)) relation = PlayerClubRelation.Squad;
                if (!Enum.TryParse<TrainingAdviceStatus>(cols[4], out var status)) status = TrainingAdviceStatus.OnSchedule;
                int.TryParse(cols[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ca);
                int.TryParse(cols[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pa);
                bool nearCeiling = cols[9] == "1";
                int.TryParse(cols[10], NumberStyles.Integer, CultureInfo.InvariantCulture, out int prof);
                int.TryParse(cols[11], NumberStyles.Integer, CultureInfo.InvariantCulture, out int amb);
                int.TryParse(cols[12], NumberStyles.Integer, CultureInfo.InvariantCulture, out int det);
                int.TryParse(cols[13], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mins);
                int.TryParse(cols[14], NumberStyles.Integer, CultureInfo.InvariantCulture, out int daysMissed);

                _trainingEntries.Add(new ClubTrainingEntry
                {
                    UniqueId = uid,
                    PlayerName = UnescapeField(cols[1]),
                    Age = age,
                    Relation = relation,
                    Status = status,
                    Tag = UnescapeField(cols[5]),
                    Summary = UnescapeField(cols[6]),
                    CA = ca,
                    PA = pa,
                    IsNearCeiling = nearCeiling,
                    Professionalism = prof,
                    Ambition = amb,
                    Determination = det,
                    SeasonMinutes = mins,
                    DaysMissed = daysMissed,
                    TeamName = cols.Length > 15 ? UnescapeField(cols[15]) : "",
                    Position = cols.Length > 16 ? UnescapeField(cols[16]) : "",
                    LeagueReputation = cols.Length > 17 && int.TryParse(cols[17], NumberStyles.Integer, CultureInfo.InvariantCulture, out int tRep) ? tRep : 0
                });
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to load club training: {ex.Message}");
        }
    }

    private void SaveTrainingLocked()
    {
        try
        {
            Directory.CreateDirectory(_stateDir);
            var sb = new StringBuilder();
            sb.AppendLine("# UniqueId\tPlayerName\tAge\tRelation\tStatus\tTag\tSummary\tCA\tPA\tNearCeiling\tProf\tAmb\tDet\tSeasonMinutes\tDaysMissed\tTeamName\tPosition\tLeagueRep");

            foreach (var e in _trainingEntries)
            {
                sb.Append(e.UniqueId.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeField(e.PlayerName)).Append('\t')
                  .Append(e.Age.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.Relation.ToString()).Append('\t')
                  .Append(e.Status.ToString()).Append('\t')
                  .Append(EscapeField(e.Tag)).Append('\t')
                  .Append(EscapeField(e.Summary)).Append('\t')
                  .Append(e.CA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.PA.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.IsNearCeiling ? "1" : "0").Append('\t')
                  .Append(e.Professionalism.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.Ambition.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.Determination.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.SeasonMinutes.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(e.DaysMissed.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(EscapeField(e.TeamName)).Append('\t')
                  .Append(EscapeField(e.Position)).Append('\t')
                  .Append(e.LeagueReputation.ToString(CultureInfo.InvariantCulture))
                  .AppendLine();
            }

            File.WriteAllText(GetTrainingFilePath(), sb.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"[DynamicPotential] Failed to save club training: {ex.Message}");
        }
    }
}

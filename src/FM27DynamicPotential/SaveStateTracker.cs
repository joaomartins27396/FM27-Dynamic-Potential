using System.Globalization;
using System.Text;

namespace FM27DynamicPotential;

internal sealed class PlayerHistoryEntry
{
    public int UniqueId;
    public int LastSeasonMinutes;
    public int SixMonthMinutesAccumulator;
    public int CyclesSinceInactivityCheck;
    public int PenalizedInjuryTierThisSeason; // 0 = none, 1 = >=120d, 2 = >=180d
}

internal sealed class SaveStateTracker
{
    public string SaveKey { get; private set; } = "default";
    public int LastEvaluationTotalDays { get; set; } = -1;
    public int EvaluationCycleCount { get; set; }
    public HashSet<string> ActiveDivisionKeys { get; } = new(StringComparer.Ordinal);

    private readonly Dictionary<int, PlayerHistoryEntry> _players = new();
    private readonly string _stateDir;

    public SaveStateTracker(string bepInExRootPath)
    {
        _stateDir = Path.Combine(bepInExRootPath, "config", "FM27DynamicPotential_State");
    }

    public bool TryGet(int uniqueId, out PlayerHistoryEntry? entry) =>
        _players.TryGetValue(uniqueId, out entry);

    public PlayerHistoryEntry GetOrCreate(int uniqueId, int currentSeasonMinutes)
    {
        if (!_players.TryGetValue(uniqueId, out var entry))
        {
            entry = new PlayerHistoryEntry
            {
                UniqueId = uniqueId,
                // No primeiro ciclo em que vemos o jogador, assumimos até 200 min como delta recente
                // se ele já tiver minutos acumulados na época, sem premiar a época inteira de uma vez.
                LastSeasonMinutes = Math.Max(0, currentSeasonMinutes - Math.Min(currentSeasonMinutes, 200)),
                SixMonthMinutesAccumulator = currentSeasonMinutes,
                CyclesSinceInactivityCheck = 0,
                PenalizedInjuryTierThisSeason = 0
            };
            _players[uniqueId] = entry;
        }
        else if (currentSeasonMinutes < entry.LastSeasonMinutes)
        {
            // Nova época detetada (reset das estatísticas sazonais do FM)
            entry.LastSeasonMinutes = 0;
            entry.PenalizedInjuryTierThisSeason = 0;
        }

        return entry;
    }

    public void RecordCycleMinutesOnly(int uniqueId, int currentSeasonMinutes, int cyclesPer6Months)
    {
        var entry = GetOrCreate(uniqueId, currentSeasonMinutes);
        int deltaMinutes = Math.Max(0, currentSeasonMinutes - entry.LastSeasonMinutes);
        entry.LastSeasonMinutes = currentSeasonMinutes;
        entry.SixMonthMinutesAccumulator += deltaMinutes;
        entry.CyclesSinceInactivityCheck++;

        if (entry.CyclesSinceInactivityCheck >= Math.Max(1, cyclesPer6Months))
        {
            entry.SixMonthMinutesAccumulator = 0;
            entry.CyclesSinceInactivityCheck = 0;
        }
    }

    public void LoadForSave(string saveName)
    {
        SaveKey = SanitizeFileName(string.IsNullOrWhiteSpace(saveName) ? "default" : saveName);
        _players.Clear();
        ActiveDivisionKeys.Clear();
        LastEvaluationTotalDays = -1;
        EvaluationCycleCount = 0;

        string path = GetStateFilePath();
        if (!File.Exists(path))
            return;

        try
        {
            foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;

                if (line.StartsWith("META|", StringComparison.Ordinal))
                {
                    var mp = line.Split('|');
                    if (mp.Length >= 3)
                    {
                        int.TryParse(mp[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int lastDay);
                        int.TryParse(mp[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cycles);
                        LastEvaluationTotalDays = lastDay;
                        EvaluationCycleCount = cycles;
                    }
                    continue;
                }

                if (line.StartsWith("ACTIVEDIVS|", StringComparison.Ordinal))
                {
                    foreach (var divKey in line.Substring(11).Split('|', StringSplitOptions.RemoveEmptyEntries))
                        ActiveDivisionKeys.Add(divKey);
                    continue;
                }

                var parts = line.Split('|');
                if (parts.Length < 5)
                    continue;

                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int uid))
                    continue;

                // Suporta formato v2 (5 colunas) e formato legado v1 (6 colunas)
                int tierIdx = parts.Length >= 6 ? 5 : 4;

                _players[uid] = new PlayerHistoryEntry
                {
                    UniqueId = uid,
                    LastSeasonMinutes = ParseInt(parts[1]),
                    SixMonthMinutesAccumulator = ParseInt(parts[2]),
                    CyclesSinceInactivityCheck = ParseInt(parts[3]),
                    PenalizedInjuryTierThisSeason = ParseInt(parts[tierIdx])
                };
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"Falha ao ler estado do save ({path}): {ex.Message}");
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(_stateDir);
            string path = GetStateFilePath();
            var sb = new StringBuilder();
            sb.AppendLine("# FM27 Dynamic Potential Save State v2");
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"META|{LastEvaluationTotalDays}|{EvaluationCycleCount}"));
            if (ActiveDivisionKeys.Count > 0)
                sb.AppendLine($"ACTIVEDIVS|{string.Join('|', ActiveDivisionKeys)}");

            foreach (var p in _players.Values)
            {
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"{p.UniqueId}|{p.LastSeasonMinutes}|{p.SixMonthMinutesAccumulator}|{p.CyclesSinceInactivityCheck}|{p.PenalizedInjuryTierThisSeason}"));
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"Falha ao gravar estado do save: {ex.Message}");
        }
    }

    private string GetStateFilePath() => Path.Combine(_stateDir, $"{SaveKey}.state");

    private static int ParseInt(string s) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        return sb.ToString();
    }
}

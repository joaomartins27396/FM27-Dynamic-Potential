# FM27 Dynamic Potential

A **BepInEx 6 (Unity IL2CPP)** plugin for **Football Manager 27** that introduces a balanced, performance-driven **Dynamic Potential Ability (PA)** system. Instead of static potential ceilings, players' PA evolves over time based on match ratings, playing time, severe injuries, and club training/youth facilities.

---

## Key Features (`v2.2.0`)

- **Performance-Based PA Growth (Ages 16–29)**
  - **Near-Ceiling & Late Bloomers:** Players close to their current potential (`PA - CA <= 15`) who maintain strong form (`AvgRating >= 7.10`) can push past their original ceiling (outfield up to age 27, goalkeepers up to age 29).
  - **Prodigy & Breakout Paths:** Youngsters (`16–17` with `>= 7.20`, `18–25` with `>= 7.30`, `26–27` with `>= 7.45`) performing well above expectations can unlock higher potential even when far from their current ceiling.
  - **Minutes-Scaled & Workload Bonus (`Ironman`):** Playing time continuously scales growth (`0.40x` to `1.15x`) and requires fresh minutes since the last evaluation cycle (`>= 120` delta minutes). High-workload players playing near the maximum minutes in a cycle (`>= 540` mins in 60 days) receive an effort multiplier (`1.12x–1.20x`), while indispensable starters (`>= 2400` season mins) near their ceiling qualify with a slightly lower rating floor (`>= 6.95`).
- **Fair & Probabilistic PA Decay**
  - **Protected Youth & Subs:** Under-19 players (`<= 19`) never lose PA from inactivity or poor form. Squad/rotation players (`20–25`) with `AvgRating >= 6.75` are fully protected from inactivity decay.
  - **Inactivity & Flop Checks:** Only extreme lack of minutes over a 6-month window (`< 200` mins) or heavy minutes (`>= 500` mins) with disastrous form (`<= 6.00`) trigger probabilistic decay checks—never guaranteed cliff drops.
  - **Severe & Catastrophic Injuries:** Extended layoffs (`>= 120` days / `>= 180` days) can probabilistically reduce PA (once per season per player), while keeping `PA >= CA` by default.
- **Goalkeeper Protection**
  - Goalkeepers are **100% immune to PA decay** by default (`GoalkeepersImmuneToDecay = true`) and retain a late-bloomer growth window up to age **29**.
- **Unloaded Leagues Neutrality**
  - Divisions without active match simulation in your save are automatically detected and kept **neutral** (no unfair inactivity/low-minute nerfs for players in unselected leagues).
- **Club Facilities Correlation**
  - Reads each club's live `TrainingFacilityRating` and `YouthFacilityRating` (using the loan club when on loan; 50/50 Training+Youth for U19s, 100% Training for 20+):
    - Elite facilities (`18–20`) boost PA growth (`up to 1.25x`) and reduce injury/decay risk and severity (`up to -42%`).
    - Poor facilities (`1–7`) dampen growth (`down to 0.78x`) and offer less decay protection.
- **Fast Two-Stage Scanning & Full Auditability**
  - Lightweight pre-filter with player index caching across cycles (`~8–10s` after the initial scan; instant day-to-day progression between cycles).
  - Exports every PA change to `BepInEx/FM27DynamicPotential_Audit.csv` and persists per-save history in `BepInEx/config/FM27DynamicPotential_State/`.
- **In-Game Staff Development Reports & Club Radar (`v2.2.0`)**
  - Resolves your managed club and Assistant Manager / Best Coach automatically (`GameCurrentManagerClubTeam`), filtering reports strictly to **your own club's players** (First Team, Reserves/B, Youth, plus configurable Loaned Out and Loaned In players).
  - **Fog-of-War Friendly:** Displays qualitative coaching/scouting assessments without spoiling raw PA numbers by default (`ShowExactNumbersInReport = false`).
  - **Club Radar Preview & Loan Monitoring:** Includes a dedicated **`Club Radar`** tab inside `F9` with **`All`**, **`Trending Up`**, **`At Risk`**, and **`Loans Only`** filters plus an instant **`Refresh`** button—highlighting youngsters who just need more minutes, indispensable `Ironman` performers, and players at risk of stagnation or injury *before* the next cycle closes.
  - **Sidecar Persistence:** Saves club report history and radar snapshots per save in `BepInEx/config/FM27DynamicPotential_State/<SaveKey>.reports.tsv` and `<SaveKey>.radar.tsv`.

---

## Requirements

- **Football Manager 27** (PC / Steam, Windows or Linux via Proton)
- **BepInEx 6 (Unity IL2CPP)** (`win-x64`)

---

## Installation

1. Install **BepInEx 6 (Unity IL2CPP)** into your `Football Manager 27` game directory.
   - **Linux / Steam (Proton):** Set Steam Launch Options for FM 27 to:
     ```bash
     WINEDLLOVERRIDES="winhttp=n,b" %command%
     ```
2. Copy `FM27DynamicPotential.dll` into:
   ```text
   <Football Manager 27>/BepInEx/plugins/FM27DynamicPotential.dll
   ```
3. Launch the game once to generate the configuration file at:
   ```text
   <Football Manager 27>/BepInEx/config/com.fm27.dynamicpotential.cfg
   ```

---

## Configuration

All thresholds, probabilities, multipliers, and toggles can be customized in `BepInEx/config/com.fm27.dynamicpotential.cfg`:

| Section | Key Options |
| --- | --- |
| `[General]` | `EnableMod`, `EnableDebugLog`, `WriteAuditCsv`, `MaxConsolePlayerLogsPerCycle` |
| `[Evaluation]` | `EvaluationPeriodDays` (default `60`), `ForceEvaluateOnNextDay` (auto-resets to `false`) |
| `[Growth]` | `NearCeilingMaxGap`, `MinRatingNearCeiling`, `MinRatingProdigyU17`, `MinRatingBreakoutU25`, `MinRatingBreakout26To27`, `MaxPAIncreasePerCycle`, `EnableWorkloadBonus`, `HighEffortCycleMinutes`, `IronmanSeasonMinutes`, `IronmanMinRating` |
| `[Decay]` | `MinAgeForInactivityDecay`, `MaxAgeForInactivityDecay`, `MinMinutesPer6Months`, `ProtectedSubMinRating`, `EnableFlopDecay`, `SevereInjuryDays`, `CatastrophicInjuryDays`, `MaxPADecayPerCycle` |
| `[Protections]` | `GoalkeepersImmuneToDecay`, `AllowMinimalUnloadedInternationalBuff` |
| `[Facilities]` | `EnableFacilitiesModifier`, `FacilitiesGrowthImpact`, `FacilitiesDecayProtection` |
| `[Reports]` | `EnableStaffReports`, `ShowInGameNotification`, `ReportToggleKey` (`F9`), `ShowExactNumbersInReport` (`false`), `IncludeLoanedOutPlayers`, `IncludeLoanedInPlayers`, `NotificationDurationSeconds`, `RadarRefreshPeriodDays` (default `7`), `WriteStaffReportTextFile` |
| `[Safety]` | `AllowDecayBelowCA` (default `false`) |

---

## Building from Source

The plugin targets `net6.0` and references BepInEx 6 IL2CPP assemblies plus the game's generated `BepInEx/interop` DLLs.

```bash
# Override FM27InteropDir if your game is installed in a custom location
dotnet build src/FM27DynamicPotential/FM27DynamicPotential.csproj -c Release -p:FM27InteropDir="/path/to/Football Manager 27/BepInEx/interop"
```

---

## Disclaimer

This mod modifies in-memory player `Potential Ability` values via Football Manager 27's internal `SI.Bindable` interop layer. Always keep backups of your save files before using gameplay mods.

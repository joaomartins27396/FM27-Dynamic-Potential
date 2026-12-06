# FM27 Dynamic Potential

A **BepInEx 6 (Unity IL2CPP)** plugin for **Football Manager 27** that introduces a balanced, performance-driven **Dynamic Potential Ability (PA)** system and an in-game **Player Development** hub (`F9`). Instead of static potential ceilings, players' PA evolves organically based on match ratings, playing time, personality (`Professionalism`, `Ambition`, `Determination`), severe injuries, and club training/youth facilities.

---

## Architecture Overview

```mermaid
flowchart TD
    A["FM27 Game Events (Save Load / Date Change)"] --> B{"Days >= EvaluationPeriodDays (60)?"}
    B -- "Yes (Full Cycle)" --> C["Stage 1: Pre-Filter (256 Slots)\nScan Players 16-29yo + Cache Indices"]
    B -- "No, Days >= RadarRefreshPeriodDays (7)\nor Manual Refresh" --> C2["Fast Club Refresh (<0.2s)\nHuman Club Persisted Indices"]

    C --> D["Step 2: Active League Classification\nPersists ActiveDivisionKeys Across Season Rollovers"]
    D --> E["Stage 2a: Club Facilities (32 Slots)\n+ Division Reputation (16 Slots) + Team Cache"]
    C2 --> E2["Stage 2a: Team Name Cache (16 Slots)"]

    E --> F["Stage 2b: Detailed Evaluation (32 Slots)\nCA, PA, Minutes, Rating, Injuries, Prof/Amb/Det"]
    E2 --> F2["Stage 2b: Read-Only Club Snapshot\nGrowth / At Risk / Prospects"]

    F --> G["DynamicPotentialEvaluator\nPA Growth (NearCeiling / Breakout / Ironman)\n& Probabilistic Decay (Inactivity / Flop / Injury)"]
    G --> H["Write Updated PA via SI.Bindable\n+ Audit CSV & Per-Save State"]
    G --> I["StaffReportStore\n(.reports.tsv / .radar.tsv / .training.tsv)"]
    F2 --> I

    I --> J["In-Game F9 Overlay (Player Development)\n4 Tabs: Reports | Growth | At Risk | Prospects\nDynamic Sub-Team Filters + Click Card to Open Profile"]
```

---

## Key Features (`v2.4.0`)

### 1. Performance-Based PA Growth (Ages 16–29)
- **Near-Ceiling & Late Bloomers (Path 1):** Players close to their current potential (`PA - CA <= 15` or `CA >= 85% PA`) who maintain strong form (`AvgRating >= 7.10`) can push past their original ceiling (outfield up to age **27**, goalkeepers up to age **29**).
- **Prodigy & Breakout Paths (Path 2):** Youngsters (`16–17` with `>= 7.20`, `18–25` with `>= 7.30`, `26–27` with `>= 7.45`) performing well above expectations can unlock higher potential even when far from their current ceiling (including players out on loan).
- **Minutes-Scaled & Workload Bonus (`Ironman`):** Playing time continuously scales growth (`0.40x` to `1.15x`) and requires fresh minutes since the previous cycle (`>= 120` delta minutes). High-workload players playing near the maximum minutes in a cycle (`>= 540` mins in 60 days) receive an effort multiplier (`1.12x–1.20x`), while indispensable starters (`>= 2400` season mins) near their ceiling qualify with a slightly lower rating floor (`>= 6.95`).
- **Real Personality Attributes:** Reads `AttributeAmbition`, `AttributeProfessionalism`, `AttributeDetermination`, and `InjuryProneness` (`PropertyValue`) directly from FM27's `DynamicReference` bindings.

### 2. Fair & Probabilistic PA Decay
- **Protected Youth & Subs:** Under-19 players (`<= 19`) never lose PA from inactivity or poor form. Squad/rotation players (`20–25`) with `AvgRating >= 6.75` are fully protected from inactivity decay.
- **Semi-Annual Inactivity & Flop Checks:** Every 6 months (every 3rd 60-day cycle), extreme lack of minutes (`< 200` mins) or heavy minutes (`>= 500` mins) with disastrous form (`<= 6.00`) trigger probabilistic decay checks—never guaranteed cliff drops.
- **Severe & Catastrophic Injuries:** Extended layoffs (`>= 120` / `>= 180` days missed) can probabilistically reduce PA (once per season per player), while keeping `PA >= CA` by default (`AllowDecayBelowCA = false`).
- **Goalkeeper Protection:** Goalkeepers are **100% immune to PA decay** by default (`GoalkeepersImmuneToDecay = true`) and retain a growth window up to age **29**.

### 3. Active League & Season-Rollover Protection
- Divisions without active match simulation in your save are automatically detected and kept **neutral** (zero unfair nerfs for unloaded leagues).
- Confirmed active divisions are persisted per save (`ACTIVEDIVS` in `.state`) so European end-of-season stat resets (`ClubApps = 0` in June/July) never cause active leagues to be skipped.

### 4. League Reputation & Lower-League *Late Bloomer* Rules (`v2.4.0`)
- Reads each division's live `CompReference.Reputation` (cached per division) and maps it to an expected competitive ceiling (`ExpectedPA`).
- **Punching Above Weight:** Players performing strongly in a division stronger than their current PA receive a challenge bonus (`up to 1.18x`).
- **Overqualified Anti-Farming:** Players well above their league's level (`PA > ExpectedPA + 15`) face progressively stricter rating floors; when far above their league (`PA > ExpectedPA + 25`), routine `7.x` ratings only grow CA—exceeding PA requires **extraordinary, sustained dominance (`>= 8.00` avg, `>= 900m` season, `>= 240m` cycle)**.
- **Youth Protection:** U18 prospects playing in low-reputation youth leagues receive a minimum `ExpectedPA` floor (`135`), and lower-league *late bloomers* starting at modest PA (`105–130`) grow normally until they outgrow their division.

### 5. Club Facilities Correlation
- Reads each club's live `TrainingFacilityRating` and `YouthFacilityRating` (using the loan club when on loan; 50/50 Training+Youth for U19s, 100% Training for 20+):
  - Elite facilities (`18–20`) boost PA growth (`up to 1.25x`) and reduce injury/decay risk and severity (`up to -42%`).
  - Poor facilities (`1–7`) dampen growth (`down to 0.78x`) and offer less decay protection.

### 6. In-Game `F9` Player Development Hub (`v2.3.0+`)
Press **`F9`** (configurable) to open the draggable in-game hub scoped strictly to your managed club:
- **4 Dedicated Tabs:**
  - **`Reports`:** Historical log of PA increases and concerns for your club's players (with `All / Growth / Concerns` and cycle filters).
  - **`Growth`:** Actionable preview of players projected for a potential boost (`On Track`, `Ironman`, `In Window`, `Needs Minutes`) with exact minute/rating targets.
  - **`At Risk`:** Players at risk of potential loss (`Low Minutes`, `Form Alert`, `Medical Alert`).
  - **`Prospects`:** Ranked development list of your club's high-upside youth/young players (`<= 23`, or `<= 25` for GKs) using **FM-style `0–20` normalized metrics** with a footer legend:
    - **`PP`** (*Player Potential*): Normalized ceiling (`PA / 10`).
    - **`GP`** (*Growing Potential*): Remaining `CA -> PA` headroom weighted by age plasticity.
    - **`EG`** (*Ease of Growth*): Combined personality (`Prof / Amb / Det`), age plasticity, and injury availability.
- **Dynamic Sub-Team Filters:** Automatically detects your club's squads (`All`, First Team, `B-Team`, `Sub-23`/`U23`, `Sub-19`/`U19`, `Loans`) using a deterministic `TeamReference` cache.
- **Click-to-Profile Navigation:** Click any player card in any tab to close the overlay and jump straight to that player's FM27 profile.
- **Instant Weekly Auto-Refresh:** Refreshes `Growth`, `At Risk`, and `Prospects` automatically every **7 in-game days** (and on-demand via **Refresh**) in **`< 0.2s`**.
- **Fog-of-War Friendly:** Hides raw `CA`/`PA` numbers by default (`ShowExactNumbersInReport = false`).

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

## How to Enable / Disable Features

Edit `<Football Manager 27>/BepInEx/config/com.fm27.dynamicpotential.cfg` (restart FM 27 after saving changes):

| Goal | Config Key | Value |
| --- | --- | --- |
| Disable the entire mod | `[General] EnableMod` | `false` |
| Disable the `F9` overlay & staff reports (keep PA engine) | `[Reports] EnableStaffReports` | `false` |
| Disable the top-right notification toast | `[Reports] ShowInGameNotification` | `false` |
| Change the overlay hotkey (e.g., to `F10`) | `[Reports] ReportToggleKey` | `F10` |
| Show exact `CA` / `PA` debug numbers in cards | `[Reports] ShowExactNumbersInReport` | `true` |
| Disable weekly automatic refresh (only refresh at cycles or manually) | `[Reports] RadarRefreshPeriodDays` | `0` |
| Exclude loaned-out or loaned-in players from `F9` | `[Reports] IncludeLoanedOutPlayers` / `IncludeLoanedInPlayers` | `false` |
| Disable `Ironman` / high-minutes workload bonus | `[Growth] EnableWorkloadBonus` | `false` |
| Disable decay for poor form (flops) | `[Decay] EnableFlopDecay` | `false` |
| Allow goalkeepers to suffer PA decay | `[Protections] GoalkeepersImmuneToDecay` | `false` |
| Disable club facilities multiplier | `[Facilities] EnableFacilitiesModifier` | `false` |
| Disable league reputation scaling | `[LeagueReputation] EnableLeagueReputationModifier` | `false` |
| Lower or raise the `8.00` overqualified rating floor | `[LeagueReputation] OverqualifiedMinRating` | e.g. `7.80` |
| Disable CSV audit export | `[General] WriteAuditCsv` | `false` |
| Force a full evaluation cycle on the next in-game day | `[Evaluation] ForceEvaluateOnNextDay` | `true` *(auto-resets)* |

---

## Full Configuration Reference (`com.fm27.dynamicpotential.cfg`)

### `[General]`
| Key | Default | Description |
| --- | --- | --- |
| `EnableMod` | `true` | Master switch to enable or disable the plugin. |
| `EnableDebugLog` | `true` | Logs detailed diagnostics and cycle summaries to `BepInEx/LogOutput.log`. |
| `WriteAuditCsv` | `true` | Records 100% of PA changes to `BepInEx/FM27DynamicPotential_Audit.csv`. |
| `DumpDiscoveryOnBoot` | `false` | Exports `PropertyID` metadata to `FM27DynamicPotential_Discovery.txt` on startup. |
| `MaxConsolePlayerLogsPerCycle` | `25` | Max individual `[DynamicPotential:PA]` lines logged per cycle (CSV always logs 100%). |

### `[Evaluation]`
| Key | Default | Description |
| --- | --- | --- |
| `EvaluationPeriodDays` | `60` | In-game days between full PA evaluation cycles (`60` = bi-monthly). |
| `ForceEvaluateOnNextDay` | `false` | Triggers an immediate cycle on the next day advance, then resets to `false`. |

### `[Growth]`
| Key | Default | Description |
| --- | --- | --- |
| `NearCeilingMaxGap` | `15` | Maximum `PA - CA` gap to consider a player near their ceiling (also true if `CA >= 85% PA`). |
| `MinRatingNearCeiling` | `7.10` | Minimum average rating for near-ceiling growth (Path 1). |
| `MinRatingProdigyU17` | `7.20` | Minimum average rating for 16–17yo prodigies far from ceiling. |
| `MinRatingBreakoutU25` | `7.30` | Minimum average rating for 18–25yo breakout players (including loans). |
| `MinRatingBreakout26To27` | `7.45` | Minimum average rating for 26–27yo outfielders (26–29yo GKs) not near ceiling. |
| `MinSeasonMinutesForGrowth` | `300` | Minimum accumulated season minutes required for PA growth. |
| `MinCycleDeltaMinutesForGrowth` | `120` | Minimum fresh minutes played since the previous evaluation cycle. |
| `MaxPAIncreasePerCycle` | `8` | Hard cap on PA increase in a single cycle. |
| `EnableWorkloadBonus` | `true` | Enables effort multiplier and `Ironman` near-ceiling path for heavy minutes. |
| `HighEffortCycleMinutes` | `540` | Cycle minutes (scaled with `EvaluationPeriodDays`) to trigger effort multiplier. |
| `IronmanSeasonMinutes` | `2400` | Season minutes threshold (~27 full matches) for `Ironman` near-ceiling eligibility. |
| `IronmanMinRating` | `6.95` | Minimum average rating required for `Ironman` eligibility. |

### `[Decay]`
| Key | Default | Description |
| --- | --- | --- |
| `MinAgeForInactivityDecay` | `20` | Minimum age for inactivity/flop decay (U19 players are protected). |
| `MaxAgeForInactivityDecay` | `25` | Maximum age for inactivity/flop decay. |
| `MinMinutesPer6Months` | `200` | Minimum 6-month minutes to avoid extreme inactivity decay. |
| `ProtectedSubMinRating` | `6.75` | Minimum rating that protects rotation/substitute players from inactivity decay. |
| `EnableFlopDecay` | `true` | Enables mild probabilistic decay for heavy-minute players with disastrous form. |
| `FlopMaxRating` | `6.00` | Rating at or below which players with `>= 500` half-year minutes may decay. |
| `SevereInjuryDays` | `120` | Season days missed to trigger severe injury decay check (once per season). |
| `CatastrophicInjuryDays` | `180` | Season days missed to trigger catastrophic injury decay check (once per season). |
| `MaxPADecayPerCycle` | `5` | Hard cap on PA loss in a single cycle. |

### `[Protections]`
| Key | Default | Description |
| --- | --- | --- |
| `GoalkeepersImmuneToDecay` | `true` | Makes goalkeepers 100% immune to all PA decay. |
| `AllowMinimalUnloadedInternationalBuff` | `false` | Allows micro-buffs (`+1..+2`) for players in unloaded leagues with `>= 4` caps and `>= 7.35` rating. |

### `[Facilities]`
| Key | Default | Description |
| --- | --- | --- |
| `EnableFacilitiesModifier` | `true` | Correlates PA growth and decay protection with club Training/Youth facilities. |
| `FacilitiesGrowthImpact` | `1.0` | Weight of facilities on PA growth (`0.78x`–`1.25x` at `1.0`). |
| `FacilitiesDecayProtection` | `1.0` | Weight of facilities on decay reduction (up to `-42%` at level 20 clubs). |

### `[LeagueReputation]`
| Key | Default | Description |
| --- | --- | --- |
| `EnableLeagueReputationModifier` | `true` | Scales PA growth and rating floors using the division's live reputation. |
| `LeagueReputationWeight` | `1.0` | Weight of the league challenge bonus/dampener (`0.0` = neutral, `1.0` = default). |
| `OverqualifiedMinRating` | `8.00` | Extraordinary rating required for players far above their league (`PA > ExpectedPA + 25`) to exceed their PA. |

### `[Reports]`
| Key | Default | Description |
| --- | --- | --- |
| `EnableStaffReports` | `true` | Enables the in-game `F9` Player Development hub and club tracking. |
| `ShowInGameNotification` | `true` | Shows a top-right toast badge when new club reports arrive. |
| `ReportToggleKey` | `F9` | Hotkey to toggle the Player Development window. |
| `ShowExactNumbersInReport` | `false` | Shows exact `CA` / `PA` / `Prof/Amb/Det` debug lines on cards when `true`. |
| `IncludeLoanedOutPlayers` | `true` | Includes your club's players currently out on loan. |
| `IncludeLoanedInPlayers` | `true` | Includes players currently loaned in to your club. |
| `NotificationDurationSeconds` | `15` | Toast auto-hide duration in seconds (`0` = stay until dismissed). |
| `WriteStaffReportTextFile` | `false` | Also writes a text summary to `BepInEx/FM27DynamicPotential_StaffReport.txt`. |
| `RadarRefreshPeriodDays` | `7` | Days between automatic fast club refreshes (`0` = cycle-only). |

### `[Safety]`
| Key | Default | Description |
| --- | --- | --- |
| `AllowDecayBelowCA` | `false` | Prevents PA from ever dropping below current CA (strongly recommended). |

---

## Saved Files & Persistence

Per-save data is stored under `<Football Manager 27>/BepInEx/config/FM27DynamicPotential_State/`:
- `<SaveKey>.state` — Cycle counter, last evaluation date, per-player 6-month minutes, and persisted active divisions (`ACTIVEDIVS`).
- `<SaveKey>.reports.tsv` — Club PA change report history.
- `<SaveKey>.radar.tsv` — Latest `Growth` / `At Risk` snapshot + persisted human club player indices (`#INDICES`).
- `<SaveKey>.training.tsv` — Latest `Prospects` (`PP / GP / EG`) snapshot.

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

# Configuration Guide (`com.fm27.dynamicpotential.cfg`)

The configuration file is generated automatically on first launch at:
```text
<Football Manager 27>/BepInEx/config/com.fm27.dynamicpotential.cfg
```
Restart Football Manager 27 after saving changes.

---

## Quick Toggle Guide (Enable / Disable Features)

| Goal | Section & Key | Value |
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
| Adjust the `8.00` overqualified lower-league rating floor | `[LeagueReputation] OverqualifiedMinRating` | e.g. `7.80` |
| Disable CSV audit export | `[General] WriteAuditCsv` | `false` |
| Force a full evaluation cycle on the next in-game day | `[Evaluation] ForceEvaluateOnNextDay` | `true` *(auto-resets)* |

---

## Full Parameter Reference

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

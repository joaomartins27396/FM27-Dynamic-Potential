# Architecture & Pipeline (`v2.4.0`)

## End-to-End Pipeline

```mermaid
flowchart TD
    A["FM27 Game Events (Save Load / Date Change)"] --> B{"Days >= EvaluationPeriodDays (60)?"}
    B -- "Yes (Full Cycle)" --> C["Stage 1: Pre-Filter (256 Slots)\nScan Players 16-29yo + Cache Indices"]
    B -- "No, Days >= RadarRefreshPeriodDays (7)\nor Manual Refresh" --> C2["Fast Club Refresh (<0.2s)\nHuman Club Persisted Indices"]

    C --> D["Step 2: Active League Classification\nPersists ActiveDivisionKeys Across Season Rollovers"]
    D --> E["Stage 2a: Club Facilities (32 Slots)\n+ Division Reputation (16 Slots) + Team Cache (16 Slots)"]
    C2 --> E2["Stage 2a: Team Name Cache (16 Slots)"]

    E --> F["Stage 2b: Detailed Evaluation (32 Slots)\nCA, PA, Minutes, Rating, Injuries, Prof/Amb/Det"]
    E2 --> F2["Stage 2b: Read-Only Club Snapshot\nGrowth / At Risk / Prospects"]

    F --> G["DynamicPotentialEvaluator\nPA Growth (NearCeiling / Breakout / Ironman + League Rep)\n& Probabilistic Decay (Inactivity / Flop / Injury)"]
    G --> H["Write Updated PA via SI.Bindable\n+ Audit CSV & Per-Save State"]
    G --> I["StaffReportStore\n(.reports.tsv / .radar.tsv / .training.tsv)"]
    F2 --> I

    I --> J["In-Game F9 Overlay (Player Development)\n4 Tabs: Reports | Growth | At Risk | Prospects\nDynamic Sub-Team Filters + Click Card to Open Profile"]
```

---

## Performance & Scanning Design

- **Stage 1 (Pre-Filter — 256 Slots):** Reads lightweight properties (`IsPlayer`, `Age`, `UniqueId`, `Club`, `LoanClub`, `Team`, `Division`, appearances/ratings, `TimeMissedThisSeason`) and caches eligible player indices (`<= 30yo`) for faster subsequent cycles (`~8–14s` full cycle; zero overhead between cycles).
- **Step 2 (Active League Detection):** Automatically distinguishes simulated/active leagues from unselected leagues in RAM (`< 5 ms`). Confirmed active divisions are persisted per save (`ACTIVEDIVS` in `.state`) so European season rollovers (`ClubApps = 0` in June/July) never cause active leagues to be skipped.
- **Stage 2a (Caches — Facilities, Divisions, Teams):**
  - `ClubReference` (32 slots): `TrainingFacilityRating` and `YouthFacilityRating`.
  - `CompReference` (16 slots): `Reputation` (with `ReputationStars` fallback), cached per division.
  - `TeamReference` (16 slots): `Name` / `ShortDisplayName`, cached per team for deterministic sub-team filtering.
- **Stage 2b (Detailed Evaluation — 32 Slots):** Reads `CA`, `PA`, `Minutes`, `PositionCombinedString`, `IsInjured`, international stats, and real personality attributes (`AttributeAmbition`, `AttributeProfessionalism`, `AttributeDetermination`, `InjuryProneness` via their `DynamicReference -> PropertyValue` child).
- **Fast Club Refresh (`< 0.2s`):** Uses persisted human-club player indices (`#INDICES` in `.radar.tsv`) to refresh `Growth`, `At Risk`, and `Prospects` weekly or on-demand without scanning the full database.

---

## Saved Files & Persistence

All per-save files are stored in `<Football Manager 27>/BepInEx/config/FM27DynamicPotential_State/`:

| File | Purpose |
| --- | --- |
| `<SaveKey>.state` | Evaluation cycle counter, last evaluation date, per-player 6-month minutes, and persisted active divisions (`ACTIVEDIVS`). |
| `<SaveKey>.reports.tsv` | Historical log of PA changes for your managed club. |
| `<SaveKey>.radar.tsv` | Latest `Growth` / `At Risk` snapshot + persisted human club player indices (`#INDICES`). |
| `<SaveKey>.training.tsv` | Latest `Prospects` (`PP / GP / EG`) snapshot. |

Additionally, global audit logs are written to:
- `<Football Manager 27>/BepInEx/FM27DynamicPotential_Audit.csv` (100% of PA changes across all leagues).
- `<Football Manager 27>/BepInEx/FM27DynamicPotential_StaffReport.txt` (optional human-readable club report summary when `WriteStaffReportTextFile = true`).

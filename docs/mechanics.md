# Gameplay Mechanics & In-Game Hub (`v0.2.5`)

## 1. Performance-Based PA Growth (Ages 16–29)

Players in active leagues (or on active loans) can increase their `Potential Ability (PA)` through three balanced paths:

- **Near-Ceiling & Late Bloomers (Path 1):** Players close to their current ceiling (`PA - CA <= 15` or `CA >= 85% PA`) who maintain strong form (`AvgRating >= 7.10`) can push past their original ceiling (outfield up to age **27**, goalkeepers up to age **29**).
- **Prodigy & Breakout Paths (Path 2):** Youngsters performing well above expectations can unlock higher potential even when far from their current ceiling (including players out on loan):
  - Ages `16–17`: `AvgRating >= 7.20`
  - Ages `18–25`: `AvgRating >= 7.30`
  - Ages `26–27` (or `26–29` GKs): `AvgRating >= 7.45`
- **Minutes-Scaled & Workload Bonus (`Ironman`):**
  - Playing time continuously scales growth (`0.40x` to `1.15x`) and requires fresh minutes since the previous cycle (`>= 120` delta minutes).
  - High-workload players logging heavy cycle minutes (`>= 540` mins in 60 days) receive an effort multiplier (`1.12x–1.20x`).
  - Indispensable starters (`>= 2400` season mins) near their ceiling qualify with a slightly lower rating floor (`>= 6.95`).
- **Personality Scaling:** Reads real `Professionalism`, `Ambition`, and `Determination` (`1–20`) to scale both trigger probability and gain magnitude.

---

## 2. League Reputation & Lower-League *Late Bloomers* (`v0.2.5`)

Each division's live `CompReference.Reputation` (normalized to `1–200`) is mapped to an expected competitive ceiling (`ExpectedPA = Clamp(round(Rep * 0.92), 40, 185)`):

| Scenario (`diff = ExpectedPA - PlayerPA`) | Effect |
| --- | --- |
| **Punching above weight (`diff >= +10`)** | Challenge bonus (`1.05x`–`1.18x`) for performing in a stronger league. |
| **Appropriate level (`-15 <= diff < +10`)** | Neutral (`1.00x`). Naturally allows lower-league *late bloomers* to climb until they outgrow their tier. |
| **Above a top-tier league (`Rep >= 140`, `over > 15`)** | Gentle dampener (`0.78x`–`0.88x`) + existing elite soft caps (`7.38` / `7.45`), so Champions League contenders outside the Top 5 (e.g. Liga Portugal) can still progress naturally. |
| **Moderately above a lower-tier league (`Rep < 140`, `over = 16..25`)** | Stricter rating floor (`~7.60–7.80`) and dampened multiplier (`0.75x`). |
| **Far above a lower-tier league (`Rep < 140`, `over > 25`)** | Routine `7.x` ratings only grow CA—exceeding PA requires **extraordinary, sustained dominance (`AvgRating >= 8.00`, `SeasonMinutes >= 900`, `DeltaMinutes >= 240`, capped at `+2 PA/cycle`)**. |

- **Youth Protection:** U18 prospects receive a youth floor scaled by their club's `YouthFacilityRating` (`45–135`), protecting elite academies without inflating amateur/district U18s.

---

## 3. Fair & Probabilistic PA Decay

- **Protected Youth (`<= 19`) & Rotation Subs:** Under-19 players are **100% protected** from inactivity and poor-form decay (`MinAgeForInactivityDecay = 20`). Players aged `20–25` with `AvgRating >= 6.75` are fully protected from inactivity decay.
- **Semi-Annual Inactivity & Flop Checks:** Every 6 months (every 3rd 60-day cycle), players aged `20–25` with extreme inactivity (`< 200` mins) or heavy minutes (`>= 500` mins) with disastrous form (`<= 6.00`) face probabilistic decay checks—never guaranteed cliff drops.
- **Severe & Catastrophic Injuries:** Extended layoffs (`>= 120` / `>= 180` days missed in a season) can probabilistically reduce PA (once per season per tier), while keeping `PA >= CA` by default (`AllowDecayBelowCA = false`).
- **Goalkeeper Immunity:** Goalkeepers are **100% immune to all PA decay** by default (`GoalkeepersImmuneToDecay = true`).

---

## 4. Club Facilities Correlation

Reads each club's live `TrainingFacilityRating` and `YouthFacilityRating` (using the loan club when on loan; 50/50 Training+Youth for U19s, 100% Training for 20+):
- Elite facilities (`18–20`) boost PA growth (`up to 1.25x`) and reduce decay risk/severity (`up to -42%`).
- Poor facilities (`1–7`) dampen growth (`down to 0.78x`) and offer less decay protection.

---

## 5. In-Game `F9` Player Development Hub

Press **`F9`** (configurable) to open the draggable overlay scoped strictly to your managed club:

- **`Reports`:** History of PA increases and concerns for your club's players (`All / Growth / Concerns` + cycle selector).
- **`Growth`:** Live preview of players projected for a potential boost (`On Track`, `Ironman`, `In Window`, `Needs Minutes`) with exact minute/rating targets.
- **`At Risk`:** Players at risk of potential loss (`Low Minutes`, `Form Alert`, `Medical Alert`).
- **`Prospects`:** Ranked list of your club's high-upside youth/young players (`<= 23`, or `<= 25` for GKs) using **FM-style `0–20` normalized metrics**:
  - **`PP`** (*Player Potential*): Normalized ceiling (`PA / 10`).
  - **`GP`** (*Growing Potential*): Remaining `CA -> PA` headroom weighted by age plasticity.
  - **`EG`** (*Ease of Growth*): Combined `Prof / Amb / Det`, age plasticity, and injury availability.
  - **`LC`** (*League Cap*): Normal PA ceiling of the player's current division (`ExpectedPA + 15`, normalized `1–20`).
- **Dynamic Sub-Team Filters:** Automatically detects your club's squads (`All`, First Team, `B`, `Sub-23`, `Sub-19`, `Loans`) with counts.
- **Click-to-Profile:** Click any player card in any tab to close the overlay and jump directly to that player's FM27 profile.
- **Weekly Auto-Refresh:** Automatically updates every **7 in-game days** (or manually via **Refresh**) in `< 0.2s`.

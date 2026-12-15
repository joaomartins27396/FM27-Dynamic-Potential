# FM27 Dynamic Potential

A **BepInEx 6 (Unity IL2CPP)** plugin for **Football Manager 27** that adds a balanced, performance-driven **Dynamic Potential Ability (PA)** system and an in-game **Player Development** hub (`F9`).

---

## Highlights (`v0.2.5`)

- **Dynamic PA Growth (30-Day Continuous Model):** Players aged 16–27 (16–29 for GKs) can push past their original potential ceiling through standout match ratings, heavy workloads (`Ironman`), or breakout/prodigy seasons (including loans), with a persistent `GrowthRemainder` accumulator and weighted personality attributes (`Professionalism`, `Ambition`, `Determination`).
- **Position-Adjusted 3-Zone Balance (Growth / Neutral / Decay):** Match ratings are normalized by natural position (`GK +0.30`, `DC/DM +0.20`, `MC +0.10`, `FB/AMC 0.00`, `W -0.05`, `ST -0.10`) for both growth and decay, with a wide **Neutral Zone** (`6.51` up to growth thresholds) where regular performers keep a stable PA without inflating the database.
- **League Reputation Scaling:** Compares each player's PA against their division's live reputation—rewarding strong performances in top leagues, supporting lower-league *late bloomers*, and requiring extraordinary dominance (`>= 8.00`) for overqualified players to exceed their PA in weaker divisions.
- **Fair Probabilistic Decay:** Protects U19 youth (`<= 19`), goalkeepers, unloaded leagues, and good rotation subs (`>= 6.75`), while applying mild semi-annual decay for extreme inactivity, poor form (`<= 6.50` position-adjusted), or severe injuries—never dropping PA below CA by default.
- **Club Facilities Correlation:** Elite training and youth facilities boost PA growth and shield against decay.
- **Verified Native PA Writes (`Stage 2c`):** Writes PA changes directly through FM 27's native In-Game Editor field binding (`Editor -> PlayerAttributeSections -> PPAB -> PropertyValue`) with post-write verification and automatic retry/backfill protection.
- **In-Game `F9` Player Development Hub:** Draggable overlay for your managed club featuring 4 tabs (**`Reports`**, **`Growth`**, **`At Risk`**, and **`Prospects`** with FM-style `0–20` **`PP / GP / EG / LC`** scores), dynamic sub-team filters (`First Team`, `B`, `Sub-23`, `Sub-19`, `Loans`), weekly auto-refresh, and **click-to-profile** navigation.

---

## Documentation

- **[Gameplay Mechanics & `F9` Hub](docs/mechanics.md)** — Detailed PA growth/decay formulas, League Reputation rules, Facilities, and the `Prospects` (`PP / GP / EG`) scale.
- **[Configuration & Feature Toggles](docs/configuration.md)** — Quick cheat-sheet to enable/disable any feature plus the full `com.fm27.dynamicpotential.cfg` reference.
- **[Architecture & Persistence](docs/architecture.md)** — End-to-end Mermaid pipeline diagram, two-stage scanning, and per-save files.

---

## Download & Quick Installation

### Requirements
- **Football Manager 27** with the **In-Game Editor enabled** in your save (required for native PA writes to persist).
- **[BepInEx 6 (Unity IL2CPP `win-x64`)](https://builds.bepinex.net/projects/bepinex_be)** — make sure to download the **`BepInEx-Unity.IL2CPP-win-x64`** build (not Mono).

### Steps
1. **Download and extract BepInEx 6:**
   - Download the latest **`BepInEx-Unity.IL2CPP-win-x64`** archive from **[builds.bepinex.net](https://builds.bepinex.net/projects/bepinex_be)** and extract its contents into your `Football Manager 27` directory (where `fm.exe` is located).
   - **Windows:** No launch options needed.
   - **Linux / Steam Deck (Proton):** Add to Steam Launch Options:
     ```bash
     WINEDLLOVERRIDES="winhttp=n,b" %command%
     ```
2. **Download the plugin DLL:**
   - Direct download: **[FM27DynamicPotential.dll (v0.2.5)](https://github.com/joaomartins27396/FM27-Dynamic-Potential/raw/main/releases/FM27DynamicPotential.dll)**
3. **Copy `FM27DynamicPotential.dll`** into:
   ```text
   <Football Manager 27>/BepInEx/plugins/FM27DynamicPotential.dll
   ```
4. **Launch FM 27** and load your save:
   - First launch generates `<Football Manager 27>/BepInEx/config/com.fm27.dynamicpotential.cfg` (optional settings).
   - Press **`F9`** in-game to open the **Player Development** hub.
   - PA evaluations run automatically every **30 in-game days**.

---

## Building from Source

```bash
dotnet build src/FM27DynamicPotential/FM27DynamicPotential.csproj -c Release -p:FM27InteropDir="/path/to/Football Manager 27/BepInEx/interop"
```

---

## Disclaimer

This mod modifies in-memory player `Potential Ability` values via Football Manager 27's internal `SI.Bindable` interop layer. Always keep backups of your save files before using gameplay mods.

# FM27 Dynamic Potential

A **BepInEx 6 (Unity IL2CPP)** plugin for **Football Manager 27** that adds a balanced, performance-driven **Dynamic Potential Ability (PA)** system and an in-game **Player Development** hub (`F9`).

---

## Highlights (`v0.2.4`)

- **Dynamic PA Growth:** Players aged 16–29 can push past their original potential ceiling through consistent match ratings, heavy workloads (`Ironman`), or breakout/prodigy seasons (including loans), weighted by real personality attributes (`Professionalism`, `Ambition`, `Determination`).
- **League Reputation Scaling:** Compares each player's PA against their division's live reputation—rewarding strong performances in top leagues, supporting lower-league *late bloomers*, and requiring extraordinary dominance (`>= 8.00`) for overqualified players to exceed their PA in weaker divisions.
- **Fair Probabilistic Decay:** Protects U19 youth (`<= 19`), goalkeepers, unloaded leagues, and good rotation subs, while applying mild semi-annual decay for extreme inactivity, disastrous form (`<= 6.00`), or severe injuries—never dropping PA below CA by default.
- **Club Facilities Correlation:** Elite training and youth facilities boost PA growth and shield against decay.
- **In-Game `F9` Player Development Hub:** Draggable overlay for your managed club featuring 4 tabs (**`Reports`**, **`Growth`**, **`At Risk`**, and **`Prospects`** with FM-style `0–20` **`PP / GP / EG / LC`** scores), dynamic sub-team filters (`First Team`, `B`, `Sub-23`, `Sub-19`, `Loans`), weekly `< 0.2s` auto-refresh, and **click-to-profile** navigation.

---

## Documentation

- **[Gameplay Mechanics & `F9` Hub](docs/mechanics.md)** — Detailed PA growth/decay formulas, League Reputation rules, Facilities, and the `Prospects` (`PP / GP / EG`) scale.
- **[Configuration & Feature Toggles](docs/configuration.md)** — Quick cheat-sheet to enable/disable any feature plus the full `com.fm27.dynamicpotential.cfg` reference.
- **[Architecture & Persistence](docs/architecture.md)** — End-to-end Mermaid pipeline diagram, two-stage scanning, and per-save files.

---

## Quick Installation

1. Install **BepInEx 6 (Unity IL2CPP `win-x64`)** into your `Football Manager 27` directory.
   - **Linux / Steam (Proton):** Add to Steam Launch Options:
     ```bash
     WINEDLLOVERRIDES="winhttp=n,b" %command%
     ```
2. Copy `FM27DynamicPotential.dll` into:
   ```text
   <Football Manager 27>/BepInEx/plugins/FM27DynamicPotential.dll
   ```
3. Launch the game once to generate `<Football Manager 27>/BepInEx/config/com.fm27.dynamicpotential.cfg`, then press **`F9`** in-game to open the Player Development hub.

---

## Building from Source

```bash
dotnet build src/FM27DynamicPotential/FM27DynamicPotential.csproj -c Release -p:FM27InteropDir="/path/to/Football Manager 27/BepInEx/interop"
```

---

## Disclaimer

This mod modifies in-memory player `Potential Ability` values via Football Manager 27's internal `SI.Bindable` interop layer. Always keep backups of your save files before using gameplay mods.

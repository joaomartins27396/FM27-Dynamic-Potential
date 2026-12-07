# Contexto do Projeto — FM 27 Dynamic Potential Mod

## Objetivo
Criar um mod para **Football Manager 27** que torna o **Potential Ability (PA)** dinâmico e volátil:
- **Subida de PA:** jogadores (incluindo ligas inferiores/distritais, prodígios e *late bloomers*) podem evoluir o `PA` se jogarem bem próximo do seu teto (`CA` perto do `PA`) ou tiverem rendimento excecional, com escala contínua de minutos (amiga da rotação) e correlação com as instalações do clube.
- **Descida de PA:** o `PA` pode cair de forma suave e probabilística por inatividade extrema (`20–25` anos, `< 200` min em 6 meses e nota `< 6.75`), flop consistente ou lesões graves (`>= 120d` / `>= 180d`), com **imunidade total para Guarda-Redes** e **proteção para ligas não selecionadas**.
- **Invariante de segurança:** nunca reduzir `PA` abaixo do `CA` atual (`PA >= CA`).

Documentos de design e plano: `docs/dynamic_potential_analysis.md`.

---

## Ambiente & Caminhos
- **Workspace (Vault isolado):** `/mnt/LinWinShare/FM27 Mod`
  - `.dotnet/` — reservado para instalação isolada do .NET SDK (`dotnet-install.sh`)
  - `tools/` — reservado para BepInEx 6 IL2CPP e ferramentas de inspeção
  - `src/` — código-fonte C# do plugin
  - `scripts/` — scripts de build/deploy
  - `docs/` — documentação e design
- **Instalação do FM 27 (Steam / Proton Linux):**
  - Diretório: `~/.local/share/Steam/steamapps/common/Football Manager 27`
  - Engine: **Unity IL2CPP (`win-x64`)** (`GameAssembly.dll` + `fm.exe`)
  - Steam AppID: `4530370`
  - Launch option necessária na Steam para BepInEx no Proton: `WINEDLLOVERRIDES="winhttp=n,b" %command%`

---

## Estado Atual
- [x] Vault isolado criado em `/mnt/LinWinShare/FM27 Mod`
- [x] Análise de mecânicas e balanceamento documentada em `docs/dynamic_potential_analysis.md`
- [x] Instalar `.NET SDK` localmente em `.dotnet/`
- [x] Baixar **BepInEx 6 (`Unity.IL2CPP` `win-x64` Bleeding Edge)** em `tools/` e preparar deploy para a pasta do FM 27
- [x] Abrir o FM 27 1x para gerar `BepInEx/interop/*.dll`
- [x] Inspecionar as DLLs de `interop/` e `game_plugin.dll` para mapear classes de Jogador (`CA`, `PA`, idade, personalidade, minutos, lesões), escrita nativa de `PA` (`PPAB`) e o ciclo de calendário (`GameDate`)
- [x] Criar projeto C# completo e evoluir continuamente na série `0.2.x` até **`v0.2.5`** (pipeline em 4 passos, ligas ativas persistidas na viragem de época, imunidade GR, escala de minutos + `Ironman`, instalações de clubes, reputação das divisões calibrada da Distrital até à Champions com regra `8.00` em escalões inferiores, leitura real de personalidade via `PropertyValue`, e overlay `F9` com 4 abas `Reports / Growth / At Risk / Prospects` (`PP / GP / EG / LC`), sub-filtros dinâmicos por equipa e clique para abrir perfil)
- [ ] Validar em jogo o painel `F9` (`Reports` + `Club Radar`) e o bónus `Ironman` antes de decidir merge para `main`

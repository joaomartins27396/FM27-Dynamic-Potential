# Análise de Design: Potencial Dinâmico / Volátil (FM 27)

Este documento detalha como estruturar um sistema realista e equilibrado de **Potential Ability (PA) dinâmico** para o **Football Manager 27**, permitindo tanto a **subida** (ex.: jogadores da distrital que explodem) quanto a **descida** (falta de minutos e lesões graves), sem quebrar a economia do jogo.

---

## 1. O Problema Central: Equilíbrio vs. Inflação de Estrelas

No Football Manager padrão, o `PA` (1–200) é estático após a criação do save. Ao torná-lo dinâmico, existem dois riscos opostos:
1. **Inflação de PA:** Se subir fácil demais, após 5–10 temporadas dezenas de jogadores medianos atingem PA 170+, desvalorizando talentos raros e inflacionando salários/transferências.
2. **Punição Excessiva:** Se cair rápido demais por qualquer lesão curta ou época no banco, jovens promessas são destruídas antes mesmo de estrear na equipa principal.

A solução é usar **janelas de avaliação longas (mensais/semestrais/anuais)** com **filtros de contexto** e **tetos suaves (soft caps)**.

---

## 2. Quando o Potencial Deve SUBIR (Distrital, *Late Bloomers*, Prodígios e Empréstimos)

Para um jogador evoluir o `PA`, ele precisa **provar em campo** através de um de dois caminhos:

### Critérios Principais (Dois Caminhos de Subida)
- **Caminho 1 — Proximidade do Teto (`CA` perto do `PA`):**
  - Se o jogador já está próximo do limite atual (`PA - CA <= 15` ou `CA >= 85% do PA`), precisa de rendimento sólido acima da zona neutra (`>= 7.25` ajustado, ou `>= 7.10` em regime *Ironman*) para expandir o teto. Ideal para jogadores da distrital e *late bloomers*.
- **Caminho 2 — Rendimento Excecional / Revelação ("Caso Yamal" e Empréstimos de Destaque):**
  - Mesmo que ainda tenha margem para crescer (`PA - CA > 15`), um jogador pode subir o `PA` se tiver atuações claramente acima da média para a idade:
    - **16–17 anos ("Caso Yamal"):** nota ajustada `>= 7.30` em futebol competitivo.
    - **18–25 anos:** nota ajustada `>= 7.45` (ex.: jogador emprestado que explode numa época extraordinária e regressa como opção real de primeira equipa).
    - **26–27 anos:** nota ajustada `>= 7.60` (época fora de série).
- **Normalização de Nota por Posição (`PositionOffsets`) & Zona Neutra:**
  - As 14 aptidões posicionais nativas (`Ability*` em `PersonReference`) ajustam a nota média ($R_{\text{adj}} = R_{\text{raw}} + \Delta_{\text{pos}}$) **tanto na subida como na descida (`Flop6M` e proteção de suplentes)**: **GR (`+0.30`)**, **DC/DM (`+0.20`)**, **MC (`+0.10`)**, **Laterais/AMC (`0.00`)**, **Extremos (`-0.05`)**, **ST (`-0.10`)**, com piso absoluto de nota real `6.95` para subir.
  - **Zona Neutra (`6.51` até ao limiar de subida):** jogadores com rendimento regular não sobem nem descem de PA, e o saldo `GrowthRemainder` arrefece suavemente (`× 0.80`/ciclo).
  - **Polivalência híbrida (`Natural == 20`):** defesas/médios/laterais sem `ST=20` recebem o offset natural mais vantajoso; atacantes (`ST=20` ou apenas `AMC/Extremos/ST`) usam a média simples das suas posições naturais.
- **Minutos na Época + Escala Contínua (Ciclo Mensal de 30 Dias):**
  - Amostra mínima acumulada na época: `>= 300` minutos (~3–4 jogos) e `>= 120` minutos no ciclo mensal (`30` dias), com `HighEffortCycleMinutes = 270` (~3 jogos/mês).
  - **Escala contínua (`minutesFactor`):** varia suavemente de `0.45x` (aos `300m`) até `1.15x` (aos `2400m+`), sem degraus bruscos.
- **Equivalência Contínua (Performance × Liga vs. PA × Raridade Mundial) & Acumulador `GrowthRemainder`:**
  - O ganho esperado mensal $\mu_{\text{30d}}$ combina curvas contínuas de plasticidade etária (`1.25` aos 16a até `0.35` aos 27a campo / 29a GR), excesso de rendimento côncavo, margem até ao teto da liga ($PA_{\text{cap}} = PA_{\text{liga}} + 15$, com aceleração abaixo da liga e trava suave acima do teto), raridade mundial logística e instalações/personalidade.
  - **Conservação total dos decimais:** cada jogador acumula o saldo fracionário em `GrowthRemainder` (persistido em `<SaveKey>.state` v3), disparando `+1 PA` com limiar orgânico `[0.80, 1.20]` e descontando exatamente `1.00`, com teto mensal `MaxPAIncreasePerCycle = 4` (`2` para outliers acima de ligas `< 145`).
- **Instalações de Treino & Camadas Jovens (`TrainingFacilityRating` / `YouthFacilityRating`):**
  - Sub-19 (`16–19`): `50%` Treino + `50%` Camadas Jovens; Seniores (`20+`): `100%` Treino (usa o clube de empréstimo se emprestado).
  - Impacto moderado na subida (`0.78x` a `1.25x`) para manter possível a revelação de craques em clubes pequenos.
- **Modificadores de Personalidade:**
  - *Determinação*, *Profissionalismo* e *Ambição* altos aumentam o ganho mensal esperado.
  - Jogadores acomodados (*Baixa Ambição / Baixo Profissionalismo*) raramente superam o teto inicial.

### Curva de Idade (Subida — Ciclos de 30 Dias)
| Faixa Etária | Plasticidade ($B_{\text{idade}}$) | Ganho Típico por Época (~8 ciclos) | Observação |
| :--- | :--- | :--- | :--- |
| **16 – 21 anos** | Alta (`1.25 → 0.91`) | `+2` a `+18` (cap `+4`/mês) | Convergência rápida em ligas superiores ao PA atual |
| **22 – 25 anos** | Média (`0.83 → 0.55`) | `+2` a `+8` | Janela clássica de *late bloomers* e afirmação |
| **26 – 27 anos (26–29 GR)** | Baixa (`0.45 → 0.35`) | `+1` a `+4` | Exige consistência próxima do teto ou época de elite |
| **28+ anos (30+ GR)** | Nula (`0`) | `0` | Jogador já atingiu maturidade física/técnica |

> **Soft Cap (Teto Suave):** Não há limite rígido abaixo de `200`, mas quanto maior o `PA` atual, menor e mais exigente é a subida:
> - `PA < 110` (distrital / divisões inferiores): `+4` a `+8` acessível para quem domina a liga.
> - `PA 110 – 145`: subida moderada (`+2` a `+5`).
> - `PA 145 – 170`: exigente (`+1` a `+3`).
> - `PA 170 – 185+` (nível Bola de Ouro): muito raro (`+1` a `+2`), exigindo rendimento de elite (`>= 7.45`), evitando inflação de estrelas no mundo.

---

## 3. Quando o Potencial Deve DESCER (Apenas Ligas Ativas, Não-GR)

A descida do `PA` é o contrapeso essencial para manter o mundo realista, mas **sem punir injustamente**:
- **Guarda-Redes (`GR`):** **100% imunes** a qualquer descida de `PA` (`GoalkeepersImmuneToDecay = true`).
- **Ligas não selecionadas:** **0% de nerf** e **0% de buff** por defeito (detetadas automaticamente por atividade de clubes/divisões).

### A. Falta de Minutos Competitivos & Proteção de Suplentes (a cada ~180 dias)
- **Proteção absoluta de bons suplentes:** qualquer jogador com `AverageRating >= 6.75` **nunca** sofre queda por inatividade.
- **Quem avaliar:** Jogadores de campo em ligas ativas entre **20 e 25 anos** (Sub-19 totalmente protegidos).
- **Inatividade extrema:** `< 200` minutos em **6 meses** e nota `< 6.75` (sem lesão prolongada) → probabilidade `70%` (`45%` se `Det + Prof >= 30`), penalidade suave `-1` a `-3`.
- **Flop consistente (ajustado por posição):** `>= 500` min semestrais com nota ajustada `<= 6.50` (`DC/DM <= 6.30`, `MC <= 6.40`, `FB/AMC <= 6.50`, `W <= 6.55`, `ST <= 6.60` em nota real) → probabilidade `50%`, penalidade `-1` a `-2`.

### B. Lesões Graves (Suaves e Probabilísticas)
- **Sub-18 (`16–17` anos):** protegidos contra lesões `< 180` dias (`>= 180d`: prob. `40%`, `-1` a `-2`).
- **Lesão grave (`120–179` dias perdidos na época):** máx. 1x/época, prob. **`45%`**, perda base `-1` a `-3`.
- **Lesão catastrófica (`>= 180` dias perdidos na época):** máx. 1x/época, prob. **`70%`**, perda base `-2` a `-5`.
- **Amortecimento & Instalações:** *Determinação* `>= 15`, *Tendência a Lesões* `<= 7`, idade `< 22` e **boas instalações de treino** (`facilitiesDecayMult` até `0.62x` em clubes nível 20) reduzem significativamente a probabilidade e a severidade da queda.

---

## 4. Invariantes e Regras de Segurança no Motor do FM

> **Regra Inegociável (`PA >= CA`):** No Football Manager, o `Potential Ability` nunca deve ficar abaixo do `Current Ability` (`PA < CA`). Se isso acontecer, o motor de evolução do jogo força uma regressão acelerada e artificial dos atributos do jogador.

Para evitar bugs no save:
1. Sempre aplicar `novoPA = Math.Clamp(novoPA, jogador.CA, 200)`.
2. Em casos de lesão catastrófica, limitar sempre a queda do `PA` ao `CA` atual (`AllowDecayBelowCA = false`).
3. **Não alterar jogadores aposentados** ou `staff` sem carreira ativa de jogador.

---

## 5. Arquitetura e Performance (Unity IL2CPP + BepInEx 6)

Um save de FM pode conter **60.000+ jogadores** na base de dados. Na `v2.0.0`, o ciclo completo corre em **~3–7 segundos** através de um pipeline em 4 passos sobre `SI.Bindable.Bindings`:
- **Passo 1 (Fase 1 Leve — 256 *slots*):** recolhe apenas 11 propriedades de triagem com conclusão por âncora (`IsPlayer` + 1 *settle tick*) e cache de índices por save.
- **Passo 2 (Classificação de Ligas & Filtro em RAM):** deteta divisões ativas vs. não selecionadas e filtra apenas ~2.000–5.000 candidatos reais para a Fase 2.
- **Passo 2.5 (Cache de Clubes — 32 *club-slots*):** lê `TrainingFacilityRating -> Rating` e `YouthFacilityRating -> Rating` apenas para os ~150–450 clubes únicos dos candidatos.
- **Passo 3 (Fase 2 Detalhada — 32 *detail-slots*):** avalia e escreve `PlayerPotentialAbility` com `Bindings.SetFlags.UpdateHandler`, gravando 100% no `FM27DynamicPotential_Audit.csv`.
- **Relatórios In-Game & Club Radar (`v2.1.0` / `v2.2.0`):** resolve o clube humano (`GameCurrentManagerClubTeam -> Club`) e o adjunto/melhor preparador (`AssistantManagerOrBestCoach -> Name`), filtrando apenas jogadores do clube humano (Plantel, B, Sub-19 e emprestados) para um *overlay* Unity IMGUI (`F9`, usando exclusivamente `GUI.Box`, `GUI.Label`, `Mouse.current` e `Keyboard.current`) com separadores `Reports` e `Club Radar` (`Trending Up`, `At Risk`, `Loans Only`, `Refresh` rápido) e persistência lateral em `<SaveKey>.reports.tsv` / `<SaveKey>.radar.tsv`. Inclui ainda o bónus de carga competitiva (`WorkloadBonus` / `Ironman`).

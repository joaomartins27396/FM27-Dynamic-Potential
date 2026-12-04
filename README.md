# FM 27 — Dynamic / Volatile Potential Mod

Projeto isolado (*vault*) para desenvolvimento do mod de **Potencial Dinâmico / Volátil** para **Football Manager 27** (Unity IL2CPP + BepInEx 6).

## Estrutura Isolada do Projeto

- `.dotnet/` — Instalação local e isolada do .NET SDK (sem poluir o sistema global)
- `tools/` — Ferramentas locais (BepInEx 6 IL2CPP, utilitários de inspeção)
- `src/` — Código-fonte C# do plugin BepInEx
- `scripts/` — Scripts de build e deploy para a pasta do FM 27
- `docs/` — Documentação e design das mecânicas

# anTILTote — Roadmap v1.1 (Ideias da Comunidade & Matriz de Replayers)

Ideias e decisões técnicas registradas para próximas versões após o lançamento da **v1.0**:

---

## 1. Novos Modos de Antídoto (60fps)
- **🌴 Praiano:** fundo tropical animado com ondas suaves na areia, sombra de coqueiro, água de coco e som procedural de mar/brisa para desarmar o tilt na hora.
- **🌌 Guerra nas Estrelas (Espacial):** túnel de hiperespaço com estrelas acelerando em 60fps, feixes laser estilizados e efeito sonoro sci-fi procedural.
- **🔮 Relax Zen Esotérico:** paleta mística suave com respiração guiada (4-4-4), mandala/halo pulsante lento e sino tibetano / tigela de meditação procedural.

---

## 2. Matriz Completa: Links Públicos de Replayer vs. Export `.txt` (Salas Tier-1, Apps BR & HUDs)

Avaliação técnica para o **Mural da UTI v1.1** (classificação automática de bad beats reais sem campos manuais fakes):

| Plataforma / HUD | Gera link web público nativo? | Dá pra ler cartas / `%` direto do HTML do link? | Exporta Hand History `.txt`? | Veredito para v1.1 |
|---|---|---|---|---|
| **GGPoker (`gg.gl`)** | ✅ Sim (PokerCraft Share) | ❌ Não — protegido por anti-bot Cloudflare + SPA JS/imagem | ✅ Sim (download `.txt` via PokerCraft) | Aceitar link `gg.gl` na v1.0; na v1.1, parse automático via `.txt` |
| **PokerStars** | ❌ BOOM! foi descontinuado; usa terceiros como `pokerstarsreplayer.com/hands/<id>` | ⚠️ Depende de SPA terceiro (`pokerstarsreplayer.com` carrega estado via JS/API interna sem API pública garantida) | ✅ Sim (formato padrão da indústria, `Ctrl+I` / pasta local) | Aceitar `pokerstarsreplayer.com` na v1.0; `.txt` é o padrão-ouro na v1.1 |
| **ACR / YaPoker / WPN** | ✅ Sim! Link web nativo do cliente (`play.americascardroom.eu` / `acrpoker.eu` / `yapoker.com` / `blackchippoker.eu` com `/online-poker-hand-replayer/poker/<id>.html?hhtoken=...`) | ⚠️ Replayer JS com token (`hhtoken`) — melhor não depender de scraping | ✅ Sim (salva `.txt` local padrão) | **Já liberado na whitelist v1.0** (+ `checkreplay.com` / `weaktight.com`); parse automático via `.txt` na v1.1 |
| **CoinPoker** | ❌ Não nativamente (jogadores sobem no `checkreplay.com`) | ❌ Sem link nativo | ✅ Sim (download por e-mail / `.txt`) | Parse automático via `.txt` na v1.1 |
| **WPT Global** | ❌ Confirmado: replayer (*Reveal Hands*) é 100% interno no app desktop/mobile, sem link web público | ❌ Não | ⚠️ Restrito / muda formato com frequência | Suporte best-effort via `.txt` na v1.1 |
| **Suprema Poker / PPPoker** | ✅ Tem replay/compartilhamento in-app (exige estar sentado em uma mesa para abrir o replay; coletar 1 link de exemplo real na próxima sessão para liberar na whitelist!) | ⚠️ Replayer web/app protegido — coletar 1 link real antes de testar parse | ⚠️ Via conversor de terceiros (ex.: Asian Hand Converter) | Adicionar domínio real na whitelist assim que tivermos 1 URL de exemplo; parse `.txt` na v1.1 via conversor |
| **Hand2Note (H2N)** | ❌ Não hospeda link web público | ❌ Não | ✅ Sim (Export `.txt` em formato padrão) | 100% compatível com o parser `.txt` v1.1 |
| **PokerTracker 4 (PT4)** | ❌ Não gera link replayer web (só exporta vídeo `.webm`/YouTube ou texto) | ❌ Não | ✅ Sim (Copy / Export `.txt` em 1 clique) | 100% compatível com o parser `.txt` v1.1 |
| **Holdem Manager 3 (HM3)** | ❌ Não gera link replayer web | ❌ Não | ✅ Sim (Copy to Clipboard `.txt` em 1 clique) | 100% compatível com o parser `.txt` v1.1 |
| **DriveHUD 2** | ❌ Não gera link replayer web | ❌ Não | ✅ Sim (Export `.txt` / 3rd Party Apps) | 100% compatível com o parser `.txt` v1.1 |
| **WeakTight / HandConverter / PokerHandReplays / CheckReplay** | ✅ Replayers web públicos (gerados a partir de `.txt`) | ⚠️ Alguns têm HTML/embed (`weaktight`), mas scraping de terceiros quebra sem aviso | — (recebem `.txt` como entrada) | Links aceitos na whitelist oficial do Mural v1.0! |

### Conclusão Arquitetural para v1.1 (O Caminho de Ouro)
- **Por que NÃO fazer scraping de links de terceiros:** `gg.gl` tem anti-bot Cloudflare, `pokerstarsreplayer.com` e `checkreplay.com` são SPAs JS sem API pública documentada, e quase nenhuma sala/HUD gera link web nativo fora do GGPoker.
- **O grande denominador comum de TODOS os HUDs (H2N, PT4, HM3, DriveHUD) e salas Tier-1 (PokerStars, GG PokerCraft, WPN/ACR, CoinPoker, conversores Suprema/PPPoker):** **Hand History em texto puro (`.txt`)!**
- **Plano v1.1:** Adicionar uma aba opcional **"📋 Colar Hand History (.txt)"** rodando **100% no navegador (client-side)** usando nosso avaliador Hold'em determinístico já pronto (`mural-worker/src/poker.mjs` — `evaluate7` + cálculo exato de equity no flop/turn/preflop):
  1. Usuário cola a mão `.txt` (copiada em 1 clique do PT4/HM3/H2N/DriveHUD/PokerStars/GG/ACR/CoinPoker).
  2. O parser lê **somente as 9 cartas + rua do all-in** (descarta nicks e valores reais automaticamente = privacidade 100% + zero texto livre!).
  3. Carimba automaticamente o selo matemático verificado (`2,27% · 1-OUTER`, `0,10% · RUNNER-RUNNER`, `4,55% · 2-OUTER`) e renderiza um mini-replayer visual nativo no Mural!

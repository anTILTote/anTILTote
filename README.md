# anTILTote v1.0 💊🫀

> **O Antídoto Oficial Contra o River de 2,27% (1-Outer)**
> Micro-app portátil, 100% gratuito, open-source (MIT) e 60fps nativo para Windows 10/11 (64-bit).

---

## ✨ O que é o anTILTote?

O **anTILTote** é um brinquedo visual recreativo anti-tilt 100% offline para Windows (sem instalar `.NET`, Java, Flash nem Python). Com atalhos globais reconfiguráveis por pressão de tecla, ele aplica máscaras animadas em 60fps sobre qualquer janela do sistema — ignorando o desktop vazio, respeitando **no máximo 1 máscara de board por janela**, encerrando automaticamente se a janela minimizar/fechar, e aprendendo proporções `(rx, ry, rw, rh)` para escalar sozinho em qualquer monitor ou DPI (`PerMonitorV2`).

### Destaques da v1.0
- **🫀 Modo UTI · SOS River (Carro-Chefe):** Monitor hospitalar real em 60fps com traçado de ECG ao vivo, bipes cardíacos sincronizados ao pico R, BPM subindo de `82 → 115 → 165 → 215` + micro-tremor `1,5px`, linha reta (`piiiiiii`) e flash de desfibrilador **`⚡ AFASTA!`** ao revelar!
- **6 Temas Clicáveis em 60fps:**
  1. `🫀 UTI · SOS River`
  2. `🎰 Reza Forte` (roleta Raffle Spin de 5 rolos com os 9 símbolos clássicos da sorte + 4 estilos)
  3. `🚧 Censurado pelo EV` (fita policial diagonal animada · Área de 1-Outer `2,27%`)
  4. `🤡 Modo TantoFaz` (frases hilárias rotativas em PT-BR/EN, 100% editáveis)
  5. `🧘 Capacete Zen` (preto fosco ou cor sólida + barra timer neon de `2px`)
  6. `🖼️ Foto / GIF` (arraste qualquer PNG/JPG/GIF local direto no app em 60fps offline)
- **🧿 Carimbo Zica Inteligente (`Alt+Z`) + 8 Zonas Calibradas:** Ativa exclusivamente dentro das 8 zonas perimetrais de assento, pousando direto sobre o balão de `%`/outs, empilhando carimbos com variação alternada de `±15°` ao metralhar em cima, redimensionando proporcionalmente pelo **canto superior esquerdo** colado à borda (ou scroll) sem nunca cortar ícone/texto, e memorizando tamanho e posição independentes para cada assento!
- **🔒 Cofre do River (`Alt+S`) & ⚡ Modo Combo (`Alt+C`):** Porta de cofre blindada com volante giratório 60fps e 5 frases motivacionais/meme dedicada à carta gigante de revelação lenta — ou **Modo Combo** em 1 tecla (blinda o Board com troca sem gap `0 ms` + Carimbo Zica no Hero/Vilão + desce o **Cofre do River** automaticamente no terço final calibrado!).
- **🔥 Squeeze em 3 Tempos + Timers Independentes:** Revelação cinematográfica (`60%` → pausa `0,55s` → `80%` → micro-tremor `0,75s` → `100%`), timers independentes (`2s–25s` ou `∞ Manual`) para Board e Carimbo Zica, clique normal fecha na hora, e **Espiar (`F9`)** cristalino!
- **🔊 16 Efeitos Sonoros 100% Procedurais (Zero Copyright):** WAV PCM 44.1 kHz gerados matematicamente em memória (bipes de UTI, alarme, linha reta, desfibrilador, roleta Raffle, batida de carimbo Zica, fanfarra `👑 Cravei!`, trompete triste `💀 2,27%`).
- **🩺 Atestado de Papel em 1 Clique (10 Variações):** Gera em memória um PNG `1200×630` estilo receituário de UPA em caneta BIC azul com **10 receitas, CIDs, médicos e carimbos diferentes** (PT-BR e EN), pronto para `Ctrl+V` no WhatsApp, Discord ou X.

---

## 🔒 Transparência Total & Arquitetura Agnóstica

| Critério | Postura do anTILTote v1.0 |
| :--- | :--- |
| **Conexões de Rede / Telemetria** | **ZERO.** Nenhuma chamada HTTP, socket, analytics ou atualização silenciosa no executável. |
| **Leitura de Memória / OCR / Injeção** | **ZERO.** Nunca lê memória, nunca faz captura de tela/OCR, nunca injeta DLLs. |
| **Hooks Globais de Teclado/Mouse** | **ZERO.** Não usa `SetWindowsHookEx` nem intercepta cliques de apps terceiros. |
| **Posicionamento & Janela** | 100% genérico via Win32 padrão (`WindowFromPoint` + `GetAncestor` + `DWMWA_EXTENDED_FRAME_BOUNDS`), ignora desktop vazio, encerra ao minimizar/fechar a janela-alvo, e oferece filtro de título opcional definido pelo próprio usuário. |
| **Dados Locais** | Apenas `config.json`, `stats.json` e PNGs salvos localmente em `%LOCALAPPDATA%\anTILTote\`. |

---

## ⌨️ Atalhos Padrão (Gravador por Pressão de Tecla em `⚙ Personalizar Tudo`)

- **`Alt + A`** — Aplica 1 dose no board da janela sob o ponteiro (troca instantânea sem gap `0 ms` ao re-disparar!)
- **`Alt + Z`** — **Carimbo Zica** nas 8 zonas de assento (empilha alternando `±15°` no mesmo lugar; arraste ou puxe pelo canto superior esquerdo colado à borda mantendo a proporção ideal — tamanho e posição independentes por assento!)
- **`Alt + S`** — **🔒 Cofre do River** (cofre blindado giratório dedicado à carta gigante de revelação lenta)
- **`Alt + C`** — **Modo Combo** (blinda Board + Carimbo Zica no Hero/Vilão + desce o **Cofre do River** no terço final calibrado em 1 aperto!)
- **Clique Normal** *(ou `Shift + Q` / Clique do Meio)* — Encerra imediatamente a animação ou pilha sob o cursor
- **`F9` (segurar)** — **👁 Espiar:** deixa a máscara 95% cristalina e pausa o timer enquanto segurado
- **Arrastar / Puxar Bordas / Scroll** — Move e redimensiona **ao vivo** (pausa o timer e salva automaticamente)
- **`✕` Minimiza pra Bandeja · `⏻` (ou Tray → Sair) Encerra 100%**

---

## 🛡️ Verificação de Integridade (SHA-256) & SmartScreen

```powershell
Get-FileHash .\anTILTote.exe -Algorithm SHA256
```

- **SHA-256 (`anTILTote.exe` v1.0.0):**
  `5F4A35A8BF8A2D8DB6E446F98BA827311BCCB1FF50A29C9B9A3F6F7E4AD612D4`

> **Nota sobre o Windows SmartScreen:** Apps open-source gratuitos recém-lançados sem certificado pago podem exibir *"O Windows protegeu o computador"* na primeira execução. Clique em **Mais informações → Executar assim mesmo**, ou compile diretamente a partir deste código fonte abaixo.

---

## 🛠️ Compilar do Zero (.NET 10 LTS · Windows)

```powershell
# Rodar todos os testes automatizados (xUnit, 0 warnings)
dotnet test tests/anTILTote.Tests/anTILTote.Tests.csproj -c Release

# Publicar executável único portátil self-contained (win-x64)
dotnet publish src/anTILTote/anTILTote.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=true -p:SelfContained=true `
  -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=none -p:DebugSymbols=false -o release/publish

# Smoke test automatizado
.\release\publish\anTILTote.exe --self-test
```

---

## 📄 Licença & Contato

Distribuído sob a licença **MIT**. Veja [LICENSE](LICENSE) para detalhes.
Parcerias, sugestões ou contato: **anTILTote@proton.me**

---

### English Summary

**anTILTote v1.0** is a free, open-source (MIT), 100% offline Windows 10/11 (x64) 60fps recreational anti-tilt overlay toy featuring a live River ICU ECG monitor (`82 → 215 BPM` + defibrillator reveal), 5-reel Lucky Spin, 3-stage Squeeze reveal, 8 calibrated seat-zone Jinx Stamps (`Alt+Z`), dedicated Giant Slow-Roll Shield (`Alt+S`), 1-key Combo Mode (`Alt+C`), crystal-clear hold-to-peek (`F9`), click-to-dismiss, auto-close when target window minimizes/closes, 16 procedural WAV SFX cues, and 10 rotating `1200×630` PNG Paper Medical Clearance cards (EN & PT-BR). Zero network calls, zero memory reading, zero OCR, single portable `.exe`.

// Strict zero-free-text / zero-NSFW validator for official public hand-replayer links.
// Accepts ONLY whitelisted official public replayer URLs — no manual nicks, captions, or fake odds.

const ALLOWED_REPLAYER_RULES = [
  {
    host: "gg.gl",
    rx: /^https:\/\/gg\.gl\/([A-Za-z0-9_-]{3,16})$/i,
    formatLabel: (m) => `gg.gl/${m[1]}`
  },
  {
    host: "pokerstarsreplayer.com",
    rx: /^https:\/\/(?:www\.)?pokerstarsreplayer\.com\/hands\/([A-Za-z0-9_-]{4,32})$/i,
    formatLabel: (m) => `pokerstarsreplayer.com/hands/${m[1]}`
  },
  {
    host: "checkreplay.com",
    rx: /^https:\/\/(?:www\.)?checkreplay\.com\/hands\/([A-Za-z0-9_-]{4,32})$/i,
    formatLabel: (m) => `checkreplay.com/hands/${m[1]}`
  },
  {
    host: "weaktight.com",
    rx: /^https:\/\/(?:www\.)?weaktight\.com\/h\/([A-Za-z0-9_-]{4,32})$/i,
    formatLabel: (m) => `weaktight.com/h/${m[1]}`
  },
  {
    host: "handconverter.com",
    rx: /^https:\/\/(?:www\.)?handconverter\.com\/hands\/([0-9]{4,14})$/i,
    formatLabel: (m) => `handconverter.com/#${m[1]}`
  },
  {
    host: "wpn-replayer",
    rx: /^https:\/\/(?:play|www)\.(americascardroom\.eu|acrpoker\.eu|yapoker\.com|blackchippoker\.eu)\/online-poker-hand-replayer\/poker\/([A-Za-z0-9_-]{4,32})\.html(?:\?hhtoken=[A-Za-z0-9_%-]{6,128})?$/i,
    formatLabel: (m) => `${m[1].toLowerCase()}/#${m[2]}`
  },
  {
    host: "pokerhandreplays.com",
    rx: /^https:\/\/(?:www\.)?pokerhandreplays\.com\/view\.php\/id\/([0-9]{4,14})$/i,
    formatLabel: (m) => `pokerhandreplays.com/#${m[1]}`
  }
];

export const ALLOWED_IDEA_IDS = new Set(["praia", "espacial", "esoterico"]);

export function parseAllowedReplayerUrl(rawUrl) {
  if (typeof rawUrl !== "string") return null;
  const trimmed = rawUrl.trim();
  for (const rule of ALLOWED_REPLAYER_RULES) {
    const match = trimmed.match(rule.rx);
    if (match) {
      return {
        replayerUrl: trimmed,
        sourceHost: rule.host,
        shortLabel: rule.formatLabel(match)
      };
    }
  }
  return null;
}

export function isAllowedReplayerUrl(rawUrl) {
  return parseAllowedReplayerUrl(rawUrl) !== null;
}

export function validateMuralSubmission(input) {
  if (!input || typeof input !== "object") {
    return { ok: false, error: "Dados inválidos." };
  }

  const parsed = parseAllowedReplayerUrl(input.replayerUrl);
  if (!parsed) {
    return {
      ok: false,
      error: "Cole um link público oficial de replayer (gg.gl, pokerstarsreplayer.com, checkreplay.com ou weaktight.com)."
    };
  }

  return { ok: true, data: parsed };
}

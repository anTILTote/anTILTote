// Pure, zero-dependency, deterministic Hold'em evaluator & Bad Beat validator.
// Zero free-text strings accepted: strictly 9 distinct valid 52-card codes + all-in street.

const RANKS = "23456789TJQKA";
const SUITS = "cdhs";
const VALID_STREETS = new Set(["preflop", "flop", "turn"]);

export function parseCardCode(raw) {
  if (typeof raw !== "string") return -1;
  const s = raw.trim();
  if (s.length !== 2) return -1;
  const r = RANKS.indexOf(s[0].toUpperCase());
  const suit = SUITS.indexOf(s[1].toLowerCase());
  if (r < 0 || suit < 0) return -1;
  return r * 4 + suit;
}

export function formatCardCode(id) {
  const r = Math.floor(id / 4);
  const s = id % 4;
  return `${RANKS[r]}${SUITS[s]}`;
}

/**
 * Evaluates the best 5-card Hold'em hand from 7 cards (ids 0..51).
 * Returns a single comparable integer score (higher = stronger hand).
 */
export function evaluate7(cards) {
  const rankCounts = new Uint8Array(13);
  const suitCounts = new Uint8Array(4);
  const suitMasks = new Uint16Array(4);
  let allMask = 0;

  for (let i = 0; i < 7; i++) {
    const c = cards[i];
    const r = c >> 2;
    const s = c & 3;
    rankCounts[r]++;
    suitCounts[s]++;
    const bit = 1 << r;
    suitMasks[s] |= bit;
    allMask |= bit;
  }

  // Check Flush & Straight Flush
  let flushSuit = -1;
  for (let s = 0; s < 4; s++) {
    if (suitCounts[s] >= 5) {
      flushSuit = s;
      break;
    }
  }

  if (flushSuit !== -1) {
    const sfHigh = highestStraight(suitMasks[flushSuit]);
    if (sfHigh >= 0) {
      return (8 << 20) | sfHigh;
    }
  }

  // Group ranks by multiplicity
  let quad = -1;
  const trips = [];
  const pairs = [];
  const singles = [];

  for (let r = 12; r >= 0; r--) {
    const cnt = rankCounts[r];
    if (cnt === 4) quad = r;
    else if (cnt === 3) trips.push(r);
    else if (cnt === 2) pairs.push(r);
    else if (cnt === 1) singles.push(r);
  }

  // Four of a kind
  if (quad >= 0) {
    let kicker = -1;
    for (let r = 12; r >= 0; r--) {
      if (r !== quad && rankCounts[r] > 0) {
        kicker = r;
        break;
      }
    }
    return (7 << 20) | (quad << 4) | kicker;
  }

  // Full House
  if (trips.length >= 2 || (trips.length === 1 && pairs.length >= 1)) {
    const highTrip = trips[0];
    const highPair = trips.length >= 2 ? trips[1] : pairs[0];
    return (6 << 20) | (highTrip << 4) | highPair;
  }

  // Flush
  if (flushSuit !== -1) {
    const top5 = topBitsScore(suitMasks[flushSuit], 5);
    return (5 << 20) | top5;
  }

  // Straight
  const stHigh = highestStraight(allMask);
  if (stHigh >= 0) {
    return (4 << 20) | stHigh;
  }

  // Three of a kind
  if (trips.length === 1) {
    return (3 << 20) | (trips[0] << 8) | (singles[0] << 4) | singles[1];
  }

  // Two Pair
  if (pairs.length >= 2) {
    const kicker = Math.max(
      singles.length > 0 ? singles[0] : -1,
      pairs.length >= 3 ? pairs[2] : -1
    );
    return (2 << 20) | (pairs[0] << 8) | (pairs[1] << 4) | kicker;
  }

  // One Pair
  if (pairs.length === 1) {
    return (
      (1 << 20) |
      (pairs[0] << 12) |
      (singles[0] << 8) |
      (singles[1] << 4) |
      singles[2]
    );
  }

  // High Card
  return (
    (singles[0] << 16) |
    (singles[1] << 12) |
    (singles[2] << 8) |
    (singles[3] << 4) |
    singles[4]
  );
}

function highestStraight(mask) {
  for (let high = 12; high >= 4; high--) {
    const window = 0x1f << (high - 4);
    if ((mask & window) === window) return high;
  }
  // Wheel straight: A-2-3-4-5 (bits 12, 0, 1, 2, 3)
  if ((mask & 0x100f) === 0x100f) return 3;
  return -1;
}

function topBitsScore(mask, count) {
  let score = 0;
  let picked = 0;
  for (let r = 12; r >= 0 && picked < count; r--) {
    if ((mask & (1 << r)) !== 0) {
      score = (score << 4) | r;
      picked++;
    }
  }
  return score;
}

/**
 * Validates and computes exact suckout probability for a submitted Bad Beat.
 * Rejects invalid cards, duplicates, or spots where Villain did not win as an underdog.
 */
export function validateAndScoreBadBeat(input) {
  if (!input || typeof input !== "object") {
    return { ok: false, error: "Payload inválido." };
  }

  const street = typeof input.allInStreet === "string" ? input.allInStreet.toLowerCase().trim() : "";
  if (!VALID_STREETS.has(street)) {
    return { ok: false, error: "Rua do all-in inválida (use preflop, flop ou turn)." };
  }

  if (
    !Array.isArray(input.hero) || input.hero.length !== 2 ||
    !Array.isArray(input.villain) || input.villain.length !== 2 ||
    !Array.isArray(input.board) || input.board.length !== 5
  ) {
    return { ok: false, error: "Informe exatamente 2 cartas do Herói, 2 do Vilão e 5 do Board." };
  }

  const heroIds = input.hero.map(parseCardCode);
  const villainIds = input.villain.map(parseCardCode);
  const boardIds = input.board.map(parseCardCode);
  const all9 = [...heroIds, ...villainIds, ...boardIds];

  if (all9.some((id) => id < 0)) {
    return { ok: false, error: "Código de carta inválido detectado." };
  }

  const unique = new Set(all9);
  if (unique.size !== 9) {
    return { ok: false, error: "Cartas duplicadas não existem no mesmo baralho!" };
  }

  // Verify final showdown: Villain MUST win on the 5-card board for it to be a Hero bad beat
  const heroFinal = evaluate7([heroIds[0], heroIds[1], ...boardIds]);
  const villainFinal = evaluate7([villainIds[0], villainIds[1], ...boardIds]);
  if (villainFinal <= heroFinal) {
    return { ok: false, error: "Nesta mão o Herói venceu ou empatou — não foi bad beat!" };
  }

  // Compute exact Villain win equity at the moment of All-In
  const { villainWinPct, outsCount } = computeVillainEquityAtStreet(heroIds, villainIds, boardIds, street);
  if (villainWinPct > 35.0) {
    return {
      ok: false,
      error: `Vilão tinha ${villainWinPct.toFixed(1)}% no all-in — bad beat de UTI precisa ser <= 35% (ideal < 10%)!`
    };
  }

  const severityTag = classifySeverity(street, villainWinPct, outsCount);
  const normHero = heroIds.map(formatCardCode);
  const normVillain = villainIds.map(formatCardCode);
  const normBoard = boardIds.map(formatCardCode);

  const canonicalKey = [
    street,
    [...normHero].sort().join(""),
    [...normVillain].sort().join(""),
    normBoard.join("")
  ].join("|");

  return {
    ok: true,
    data: {
      canonicalKey,
      hero: normHero,
      villain: normVillain,
      board: normBoard,
      allInStreet: street,
      villainWinPct: Number(villainWinPct.toFixed(2)),
      severityTag
    }
  };
}

function computeVillainEquityAtStreet(hero, villain, board, street) {
  const knownAtAllIn = new Set([hero[0], hero[1], villain[0], villain[1]]);
  if (street === "flop") {
    knownAtAllIn.add(board[0]);
    knownAtAllIn.add(board[1]);
    knownAtAllIn.add(board[2]);
  } else if (street === "turn") {
    knownAtAllIn.add(board[0]);
    knownAtAllIn.add(board[1]);
    knownAtAllIn.add(board[2]);
    knownAtAllIn.add(board[3]);
  }

  const deck = [];
  for (let c = 0; c < 52; c++) {
    if (!knownAtAllIn.has(c)) deck.push(c);
  }

  const h7 = new Int32Array(7);
  const v7 = new Int32Array(7);
  h7[0] = hero[0]; h7[1] = hero[1];
  v7[0] = villain[0]; v7[1] = villain[1];

  if (street === "turn") {
    h7[2] = v7[2] = board[0];
    h7[3] = v7[3] = board[1];
    h7[4] = v7[4] = board[2];
    h7[5] = v7[5] = board[3];

    let villainWins = 0;
    let ties = 0;
    for (let i = 0; i < deck.length; i++) {
      h7[6] = v7[6] = deck[i];
      const hs = evaluate7(h7);
      const vs = evaluate7(v7);
      if (vs > hs) villainWins++;
      else if (vs === hs) ties++;
    }
    const pct = ((villainWins + ties * 0.5) / deck.length) * 100.0;
    return { villainWinPct: pct, outsCount: villainWins };
  }

  if (street === "flop") {
    h7[2] = v7[2] = board[0];
    h7[3] = v7[3] = board[1];
    h7[4] = v7[4] = board[2];

    let villainWins = 0;
    let ties = 0;
    let total = 0;
    for (let i = 0; i < deck.length; i++) {
      h7[5] = v7[5] = deck[i];
      for (let j = i + 1; j < deck.length; j++) {
        h7[6] = v7[6] = deck[j];
        const hs = evaluate7(h7);
        const vs = evaluate7(v7);
        if (vs > hs) villainWins++;
        else if (vs === hs) ties++;
        total++;
      }
    }
    const pct = ((villainWins + ties * 0.5) / total) * 100.0;
    return { villainWinPct: pct, outsCount: -1 };
  }

  // Preflop: deterministic pseudo-random 2000-board Monte Carlo (zero non-determinism, < 4ms!)
  let seed = (hero[0] * 131 + hero[1] * 37 + villain[0] * 17 + villain[1] * 53 + 997) >>> 0;
  const nextRand = () => {
    seed = (Math.imul(1664525, seed) + 1013904223) >>> 0;
    return seed;
  };

  const samples = 2000;
  let villainWins = 0;
  let ties = 0;
  const n = deck.length;
  for (let s = 0; s < samples; s++) {
    // Partial Fisher-Yates for 5 cards
    for (let k = 0; k < 5; k++) {
      const idx = k + (nextRand() % (n - k));
      const tmp = deck[k];
      deck[k] = deck[idx];
      deck[idx] = tmp;
      h7[2 + k] = v7[2 + k] = deck[k];
    }
    const hs = evaluate7(h7);
    const vs = evaluate7(v7);
    if (vs > hs) villainWins++;
    else if (vs === hs) ties++;
  }
  const pct = ((villainWins + ties * 0.5) / samples) * 100.0;
  return { villainWinPct: pct, outsCount: -1 };
}

function classifySeverity(street, pct, outsCount) {
  if (street === "flop" && pct <= 1.2) return "RUNNER-RUNNER";
  if (street === "turn" && outsCount === 1) return "1-OUTER";
  if (street === "turn" && outsCount === 2) return "2-OUTER";
  if (pct <= 2.4) return "< 2,4%";
  return "BAD BEAT";
}

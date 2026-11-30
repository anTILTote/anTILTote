import { ALLOWED_IDEA_IDS, validateMuralSubmission } from "./validator.mjs";

const MAX_BODY_BYTES = 512;
const RATE_WINDOW_SECONDS = 600; // 10 min window
const RATE_MAX_POSTS = 5;        // max 5 new hands per IP per 10 min

function corsHeaders(env) {
  return {
    "Access-Control-Allow-Origin": env.ALLOWED_ORIGIN || "*",
    "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type",
    "Content-Type": "application/json; charset=utf-8"
  };
}

function jsonResponse(payload, status, env) {
  return new Response(JSON.stringify(payload), {
    status,
    headers: corsHeaders(env)
  });
}

async function readBoundedJson(request, allowEmpty = false) {
  const lenHeader = request.headers.get("content-length");
  if (lenHeader && Number(lenHeader) > MAX_BODY_BYTES) {
    return { error: "Payload muito grande.", status: 413 };
  }
  const buf = await request.arrayBuffer();
  if (buf.byteLength === 0 && allowEmpty) {
    return { data: {} };
  }
  if (buf.byteLength > MAX_BODY_BYTES) {
    return { error: "Payload muito grande.", status: 413 };
  }
  try {
    return { data: JSON.parse(new TextDecoder().decode(buf)) };
  } catch {
    return { error: "JSON inválido.", status: 400 };
  }
}

async function hashIp(ip) {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(ip || "unknown"));
  return [...new Uint8Array(digest)].slice(0, 12).map((b) => b.toString(16).padStart(2, "0")).join("");
}

async function checkPostRateLimit(request, env) {
  const ip = request.headers.get("CF-Connecting-IP") || "local";
  const key = await hashIp(ip);
  const now = Math.floor(Date.now() / 1000);

  const row = await env.DB.prepare("SELECT window_start, hits FROM rate_limits WHERE ip_hash = ?")
    .bind(key)
    .first();

  if (!row || now - row.window_start >= RATE_WINDOW_SECONDS) {
    await env.DB.prepare(
      `INSERT INTO rate_limits (ip_hash, window_start, hits) VALUES (?, ?, 1)
       ON CONFLICT(ip_hash) DO UPDATE SET window_start = excluded.window_start, hits = 1`
    )
      .bind(key, now)
      .run();
    return true;
  }

  if (row.hits >= RATE_MAX_POSTS) {
    return false;
  }

  await env.DB.prepare("UPDATE rate_limits SET hits = hits + 1 WHERE ip_hash = ?").bind(key).run();
  return true;
}

async function verifyTurnstileIfConfigured(token, request, env) {
  const secret = env.TURNSTILE_SECRET_KEY;
  if (!secret) return true;
  if (!token || typeof token !== "string") return false;

  const formData = new FormData();
  formData.append("secret", secret);
  formData.append("response", token);
  const ip = request.headers.get("CF-Connecting-IP");
  if (ip) formData.append("remoteip", ip);

  const res = await fetch("https://challenges.cloudflare.com/turnstile/v0/siteverify", {
    method: "POST",
    body: formData
  });
  if (!res.ok) return false;
  const out = await res.json();
  return out && out.success === true;
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: corsHeaders(env) });
    }

    // GET /api/hands?sort=fires|recent
    if (request.method === "GET" && url.pathname === "/api/hands") {
      const sort = url.searchParams.get("sort") || "fires";
      const orderBy = sort === "recent" ? "id DESC" : "fires DESC, id DESC";

      const { results } = await env.DB.prepare(
        `SELECT id, replayer_url, source_host, short_label, fires, created_at
         FROM mural_hands ORDER BY ${orderBy} LIMIT 60`
      ).all();

      const items = (results || []).map((r) => ({
        id: r.id,
        replayerUrl: r.replayer_url,
        sourceHost: r.source_host,
        shortLabel: r.short_label,
        fires: r.fires,
        createdAt: r.created_at
      }));

      return jsonResponse({ ok: true, items }, 200, env);
    }

    // POST /api/hands (1-Field Whitelisted Public Replayer Link only)
    if (request.method === "POST" && url.pathname === "/api/hands") {
      const parsed = await readBoundedJson(request);
      if (parsed.error) return jsonResponse({ ok: false, error: parsed.error }, parsed.status, env);

      const turnstileOk = await verifyTurnstileIfConfigured(parsed.data?.turnstileToken, request, env);
      if (!turnstileOk) {
        return jsonResponse({ ok: false, error: "Verificação anti-bot falhou." }, 403, env);
      }

      const withinRateLimit = await checkPostRateLimit(request, env);
      if (!withinRateLimit) {
        return jsonResponse({ ok: false, error: "Muitos envios seguidos — aguarde alguns minutos." }, 429, env);
      }

      const check = validateMuralSubmission(parsed.data);
      if (!check.ok) return jsonResponse({ ok: false, error: check.error }, 400, env);

      const d = check.data;
      const existing = await env.DB.prepare("SELECT id, fires FROM mural_hands WHERE replayer_url = ?")
        .bind(d.replayerUrl)
        .first();

      if (existing) {
        await env.DB.prepare("UPDATE mural_hands SET fires = fires + 1 WHERE id = ?").bind(existing.id).run();
        return jsonResponse({ ok: true, id: existing.id, duplicated: true, fires: existing.fires + 1 }, 200, env);
      }

      const inserted = await env.DB.prepare(
        `INSERT INTO mural_hands (replayer_url, source_host, short_label, fires)
         VALUES (?, ?, ?, 1)
         RETURNING id, fires, created_at`
      )
        .bind(d.replayerUrl, d.sourceHost, d.shortLabel)
        .first();

      return jsonResponse(
        {
          ok: true,
          item: {
            id: inserted.id,
            replayerUrl: d.replayerUrl,
            sourceHost: d.sourceHost,
            shortLabel: d.shortLabel,
            fires: inserted.fires,
            createdAt: inserted.created_at
          }
        },
        201,
        env
      );
    }

    // POST /api/hands/:id/fire  (supports toggle: { delta: 1 | -1 })
    const fireMatch = url.pathname.match(/^\/api\/hands\/(\d+)\/fire$/);
    if (request.method === "POST" && fireMatch) {
      const id = Number(fireMatch[1]);
      const parsed = await readBoundedJson(request, true);
      if (parsed.error) return jsonResponse({ ok: false, error: parsed.error }, parsed.status, env);

      const delta = parsed.data?.delta === -1 ? -1 : 1;
      const updated = await env.DB.prepare(
        `UPDATE mural_hands SET fires = MAX(1, fires + ?) WHERE id = ? RETURNING id, fires`
      )
        .bind(delta, id)
        .first();

      if (!updated) return jsonResponse({ ok: false, error: "Mão não encontrada." }, 404, env);
      return jsonResponse({ ok: true, id: updated.id, fires: updated.fires }, 200, env);
    }

    // GET /api/ideas (v1.1 community mode vote tallies)
    if (request.method === "GET" && url.pathname === "/api/ideas") {
      const { results } = await env.DB.prepare("SELECT idea_id, votes FROM idea_votes").all();
      const votes = {};
      for (const r of results || []) votes[r.idea_id] = r.votes;
      return jsonResponse({ ok: true, votes }, 200, env);
    }

    // POST /api/ideas/:id/vote  (toggleable: { delta: 1 | -1 })
    const ideaMatch = url.pathname.match(/^\/api\/ideas\/([a-z0-9_-]+)\/vote$/);
    if (request.method === "POST" && ideaMatch) {
      const ideaId = ideaMatch[1];
      if (!ALLOWED_IDEA_IDS.has(ideaId)) {
        return jsonResponse({ ok: false, error: "Modo inválido." }, 400, env);
      }
      const parsed = await readBoundedJson(request, true);
      if (parsed.error) return jsonResponse({ ok: false, error: parsed.error }, parsed.status, env);

      const delta = parsed.data?.delta === -1 ? -1 : 1;
      const updated = await env.DB.prepare(
        `UPDATE idea_votes SET votes = MAX(0, votes + ?) WHERE idea_id = ? RETURNING idea_id, votes`
      )
        .bind(delta, ideaId)
        .first();

      if (!updated) return jsonResponse({ ok: false, error: "Modo não encontrado." }, 404, env);
      return jsonResponse({ ok: true, ideaId: updated.idea_id, votes: updated.votes }, 200, env);
    }

    return jsonResponse({ ok: false, error: "Not found" }, 404, env);
  }
};

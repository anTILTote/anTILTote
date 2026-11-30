-- anTILTote Mural da UTI v2.1 (1-Field Official Replayer Links + Zero Free-Text + Toggleable Idea Votes + IP Rate Limit)
CREATE TABLE IF NOT EXISTS mural_hands (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  replayer_url TEXT NOT NULL UNIQUE,
  source_host TEXT NOT NULL,
  short_label TEXT NOT NULL,
  fires INTEGER NOT NULL DEFAULT 1,
  created_at TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE INDEX IF NOT EXISTS idx_mural_fires ON mural_hands (fires DESC, id DESC);
CREATE INDEX IF NOT EXISTS idx_mural_recent ON mural_hands (id DESC);

CREATE TABLE IF NOT EXISTS idea_votes (
  idea_id TEXT PRIMARY KEY,
  votes INTEGER NOT NULL DEFAULT 0
);

INSERT OR IGNORE INTO idea_votes (idea_id, votes) VALUES
  ('praia', 38),
  ('espacial', 29),
  ('esoterico', 24);

CREATE TABLE IF NOT EXISTS rate_limits (
  ip_hash TEXT PRIMARY KEY,
  window_start INTEGER NOT NULL,
  hits INTEGER NOT NULL DEFAULT 1
);

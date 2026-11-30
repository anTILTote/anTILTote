import test from "node:test";
import assert from "node:assert/strict";
import { isAllowedReplayerUrl, parseAllowedReplayerUrl, validateMuralSubmission } from "../src/validator.mjs";

test("Accepts official public replayer shortlinks (gg.gl, pokerstarsreplayer, checkreplay, weaktight, WPN ACR/YaPoker)", () => {
  assert.equal(isAllowedReplayerUrl("https://gg.gl/v7axv"), true);
  assert.equal(isAllowedReplayerUrl("https://www.pokerstarsreplayer.com/hands/2d53618e51"), true);
  assert.equal(isAllowedReplayerUrl("https://www.checkreplay.com/hands/abc12345"), true);
  assert.equal(isAllowedReplayerUrl("https://weaktight.com/h/64a1bc23d"), true);
  assert.equal(isAllowedReplayerUrl("https://play.americascardroom.eu/online-poker-hand-replayer/poker/123456789.html?hhtoken=abcDEF123"), true);
  assert.equal(isAllowedReplayerUrl("https://play.yapoker.com/online-poker-hand-replayer/poker/987654321.html?hhtoken=xyz987"), true);
  assert.equal(isAllowedReplayerUrl("https://play.acrpoker.eu/online-poker-hand-replayer/poker/555111222.html?hhtoken=tok_42"), true);

  const parsed = parseAllowedReplayerUrl("https://www.pokerstarsreplayer.com/hands/2d53618e51");
  assert.deepEqual(parsed, {
    replayerUrl: "https://www.pokerstarsreplayer.com/hands/2d53618e51",
    sourceHost: "pokerstarsreplayer.com",
    shortLabel: "pokerstarsreplayer.com/hands/2d53618e51"
  });
});

test("Rejects arbitrary, phishing, HTTP, or non-whitelisted links", () => {
  assert.equal(isAllowedReplayerUrl("http://gg.gl/v7axv"), false);
  assert.equal(isAllowedReplayerUrl("https://evil.com/gg.gl/v7axv"), false);
  assert.equal(isAllowedReplayerUrl("https://gg.gl/v7axv?redirect=evil"), false);
  assert.equal(isAllowedReplayerUrl("javascript:alert(1)"), false);
  assert.equal(isAllowedReplayerUrl("https://imgur.com/abc123"), false);
});

test("Validates 1-field submission without free-text nick or manual fields", () => {
  const ok = validateMuralSubmission({ replayerUrl: "  https://gg.gl/v7axv  " });
  assert.equal(ok.ok, true);
  assert.equal(ok.data.replayerUrl, "https://gg.gl/v7axv");
  assert.equal(ok.data.sourceHost, "gg.gl");
  assert.equal(ok.data.shortLabel, "gg.gl/v7axv");

  const bad = validateMuralSubmission({ replayerUrl: "https://spam.example/abc" });
  assert.equal(bad.ok, false);
});

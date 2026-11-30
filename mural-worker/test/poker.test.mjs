import test from "node:test";
import assert from "node:assert/strict";
import { validateAndScoreBadBeat } from "../src/poker.mjs";

test("detects AA vs KK flop runner-runner quads at exact 0.10%", () => {
  const res = validateAndScoreBadBeat({
    hero: ["As", "Ah"],
    villain: ["Kd", "Kc"],
    board: ["Ac", "7h", "2d", "Ks", "Kh"],
    allInStreet: "flop"
  });
  assert.equal(res.ok, true);
  assert.equal(res.data.villainWinPct, 0.1);
  assert.equal(res.data.severityTag, "RUNNER-RUNNER");
});

test("detects turn 1-outer quads over full house at exact 2.27%", () => {
  const res = validateAndScoreBadBeat({
    hero: ["Qs", "Qh"],
    villain: ["7d", "7c"],
    board: ["Qd", "7s", "2s", "9c", "7h"],
    allInStreet: "turn"
  });
  assert.equal(res.ok, true);
  assert.equal(res.data.villainWinPct, 2.27);
  assert.equal(res.data.severityTag, "1-OUTER");
});

test("detects turn 2-outer at exact 4.55%", () => {
  const res = validateAndScoreBadBeat({
    hero: ["Ac", "Kc"],
    villain: ["Js", "Jd"],
    board: ["Ah", "Kd", "5s", "3c", "Jh"],
    allInStreet: "turn"
  });
  assert.equal(res.ok, true);
  assert.equal(res.data.villainWinPct, 4.55);
  assert.equal(res.data.severityTag, "2-OUTER");
});

test("rejects duplicate cards and fake non-bad-beats", () => {
  const dup = validateAndScoreBadBeat({
    hero: ["As", "Ah"],
    villain: ["As", "Kc"],
    board: ["Ac", "7h", "2d", "Ks", "Kh"],
    allInStreet: "flop"
  });
  assert.equal(dup.ok, false);

  const heroWon = validateAndScoreBadBeat({
    hero: ["As", "Ah"],
    villain: ["Kd", "Kc"],
    board: ["Ac", "7h", "2d", "9s", "3h"],
    allInStreet: "turn"
  });
  assert.equal(heroWon.ok, false);
});

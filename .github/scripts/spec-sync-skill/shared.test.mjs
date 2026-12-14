import { test } from "node:test";
import assert from "node:assert/strict";
import { formatMarker, parseMarkers, isWorkflowBot, writeOutputs } from "./shared.mjs";

const F = "a".repeat(64);
const H = "b".repeat(40);

test("marker round-trips", () =>
  assert.deepEqual(parseMarkers(`x ${formatMarker({ fingerprint: F, head: H })} y`), [
    { fingerprint: F, head: H },
  ]));

test("a missing head renders as - and parses to null", () =>
  assert.deepEqual(parseMarkers(formatMarker({ fingerprint: F })), [{ fingerprint: F, head: null }]));

test("malformed markers are ignored", () =>
  assert.deepEqual(parseMarkers("<!-- emporix-api-sync-skill fingerprint=abc head=- -->"), []));

test("isWorkflowBot accepts GitHub Actions' login forms only", () => {
  for (const l of ["app/github-actions", "github-actions", "github-actions[bot]"]) {
    assert.equal(isWorkflowBot(l), true, l);
  }
  for (const l of ["app/github-actions-evil", "github-actions-bot", "dominic", ""]) assert.equal(isWorkflowBot(l), false, l);
});

// With the App configured, both PRs and the publish comments carry its login.
// GitHub Actions stays accepted: PRs opened before the App keep counting.
test("isWorkflowBot accepts the App's login forms only when its slug is given", () => {
  for (const l of ["app/viu-spec-sync", "viu-spec-sync[bot]", "github-actions[bot]"]) {
    assert.equal(isWorkflowBot(l, "viu-spec-sync"), true, l);
  }
  for (const l of ["viu-spec-sync", "app/viu-spec-sync-evil", "app/other[bot]", "dominic"]) {
    assert.equal(isWorkflowBot(l, "viu-spec-sync"), false, l);
  }
  for (const slug of ["", undefined]) assert.equal(isWorkflowBot("app/", slug), false, String(slug));
  assert.equal(isWorkflowBot("[bot]", ""), false);
});

test("writeOutputs rejects a multi-line value", () =>
  assert.throws(() => writeOutputs({ a: "x\ny" }, "/dev/null")));

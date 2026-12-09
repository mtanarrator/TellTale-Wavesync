# WaveSync Roadmap — architecture, matching, and test seams

Status: active · Created 2026-12-07 · Baseline: v2.0.2 (commit `762203f`) + UI commit `4700687`
Tracker: [`WAVESYNC_ROADMAP_TRACKER.csv`](WAVESYNC_ROADMAP_TRACKER.csv)

2.0.3 published 2026-12-09: GitHub release and Gumroad are live; the website deploy is in flight.

This roadmap fixes the debts identified in the architecture review, in dependency order.
It is deliberately not a feature roadmap. Every item has an exit criterion that can be
checked from a command, a test, or a release artifact — not from opinion.

## Ground rules

1. **`main` is what shipped.** No uncommitted tuning. No "which build is this?".
2. **Decision before mutation.** The engine decides; the applier executes. Nothing that
   can move a clip is untested by construction.
3. **Refuse rather than guess.** An unaligned clip is recoverable. A wrongly moved clip
   costs the editor an afternoon and a support thread.
4. **Additive schema first.** New manifest fields are optional with defaults so a mixed
   DLL/UI pair degrades clearly instead of silently.
5. **No rewrite.** The seams are sound; the mass is the problem.

## Phase map

| Phase | Theme | Ships as | Est. | Gate |
|---|---|---|---|---|
| P0 | Tree hygiene, evidence, and one honest release | 2.0.3 | 1–1.5 d | `git status` clean; a run leaves a log file on disk |
| P1 | Structured outcomes (kill the string protocol) | 2.1.0 | 2–3 d | Manifest round-trip + summary parity test |
| P2 | Ambiguity as first-class (music) | 2.1.0 | 3–5 d | Fixture gate passes, or documented fallback |
| P3 | Test seams and coverage where the risk is | 2.2.0 | 4–6 d | Pikmeir case is a named passing test |
| P4 | Deferred decomposition | 2.3.0, only if touched | — | Modules split without behaviour change |
| P5 | Product/ops decision gate | parallel | — | Pricing experiment has a pre-written outcome |

P1 and P2 ship together because the ambiguity fix needs the structured outcome to report
itself. P3 must not start before P1, or the coordinator seam will be built around the
string protocol that P1 removes.

---

## P0 — Tree hygiene, evidence, and one honest release

The tree carried six modified files from Dec 5 (candidate caps, weight scaling, lane
naming, and `EnableGroupLaneMove = true`) that were in no release and no commit. On
2026-12-07 they were preserved on branch `wip/dec5-tuning` (commit `44b2333`) and `main`
was returned to the shipped 2.0.2 behaviour plus the UI commit. `main` now matches what was
released.

Two findings from that triage, both of which justify the branch-and-reset rather than a
straight commit:

- `TimelineExtractor` reintroduced a **whole-master-track fallback** for selected runs —
  the exact behaviour 2.0.2 removed after the Pikmeir 5→22 report.
- `EnableGroupLaneMove` was flipped back to `true` without host validation.

The rest of the snapshot is real work (ambiguity filter, recorder bridges, overlap guard,
lane naming) and is triaged in P0-7.

**P0-1 — Decide `EnableGroupLaneMove`.** **Done 2026-12-07: `false`.** The shipped value is
restored on `main`; the snapshot's `true` is not merged. It stays `false` until a host test
proves grouped lane relocation preserves `TrackEventGroup` membership and does not move
companion video.

**P0-2 — Commit or revert the Dec 5 work.** **Done 2026-12-07.** The snapshot is preserved
on `wip/dec5-tuning` (`44b2333`) with a message naming both regressions; `main` is clean and
builds. Nothing is lost and nothing unreviewed ships.

**P0-3 — Build provenance.** Put the git SHA (and `dirty` flag) into the assembly
informational version and print it next to the engine version in the status line.
*Exit:* log shows `ext 2.0.3+<sha>` and engine `v0.2.x`; a stale DLL is visible.

**P0-4 — 2.0.3: consolidate the Reference log.** **Done 2026-12-07.** The run now emits one
Reference line after the manifest arrives, from the path the engine actually took: global
reports "no master anchor", legacy reports the reference track. The pre-run duplicate and
the stale "the selected master only pins the gauge" claim are gone, and the result-summary
comment no longer describes a pin.
*Exit met:* one log line per run; no wording that contradicts the README.

**P0-5 — Fix the release surface.** The Gumroad listing still says v2.0.0 and links the
v2.0.0 release. Align product page, website card, and README with the current version.
*Exit:* all three show the same version and the same download.

**P0-6 — Write the open decisions down.** The four below, before P1 starts.
*Exit:* this file's decision log updated with answers and dates.

**P0-7 — Triage `wip/dec5-tuning` into keep/drop.** Classify every hunk rather than merging
the branch wholesale. Known-good candidates: the lane naming/reuse cluster (fixes duplicate
`Video (Sync Lane 2)` names and stops Sync Lanes inheriting Mute/Solo), the per-(source,
track) overlap guard, and the unaligned diagnostics. The pipeline work overlaps P2 and must
be reconciled there, not applied twice. The extractor fallback and the group-move flag are
dropped.
*Exit:* each hunk has a keep/drop note; keeps land as small reviewed commits with tests.
*Release:* 2.1.0.

**P0-8 — Persistent session log.** The Activity Log lives only inside the panel
(`AppendLog` appends to in-memory lists that feed `TxtLog`), so closing VEGAS discards it.
Copy Log is the only export, which is why support reports arrive without evidence. Write a
daily rolling file at `%LOCALAPPDATA%\TellTale\WaveSync\wavesync-YYYYMMDD.log` (append,
cap ~2 MB, keep a week), and start every run with a header: extension and engine version,
project name, track/event counts, options, and the path the engine took. Keep the panel
unchanged. Log identifiers and counts only — never audio, never file contents — and never
upload anything.
*Exit:* a completed run leaves the header, one line per event, every warning, and the
summary in the file; a second run appends to the same day file; rotation bounds disk use;
nothing leaves the machine.
*Release:* 2.0.3. Unblocks the evidence side of P2-8.

### Open decisions

| ID | Question | Recommendation | Needs |
|---|---|---|---|
| D1 | `EnableGroupLaneMove`: on or off? | **answered: off** (2026-12-07) | done — `main` is `false`; snapshot is `true` on `wip/dec5-tuning` |
| D2 | Low-margin match: refuse or move with warning? | **refuse**, report `ambiguous` | agreement that unaligned is acceptable UX |
| D3 | 2.0.3 as a separate release, or fold into 2.1.0? | separate; it is 1 hour and stops the bleeding | release slot |
| D4 | Pricing experiment in P5? | yes, 30 days, $9 suggested | decision to test revenue at all |

---

## P1 — Structured outcomes

Today the UI reconstructs what happened by substring-matching English notes
(`SummarizeManifest` → `"global audio graph"`, `"clock-placed"`, `"Aligned via "`,
`"Master reference"`). Copy changes silently change counts. `master_track_id` is empty in
global mode and the UI papers over it. This is the root of the "master vs reference"
confusion and it blocks P2.

**P1-1 — Add outcome fields to `EventSyncResult`** (additive, serde defaults):
`mode` = `global|legacy`; `placement` = `audio|clock|broll|anchor|unaligned`;
`reason` = `audio_graph|audio_legacy|clock_trusted|clock_sequence|broll|ambiguous|no_overlap|weak|refused_compression|refused_overlap`.
Strings, not numeric enums, because `DataContractJsonSerializer` would encode enums as
integers and the two languages would drift.

**P1-2 — Emit them at every branch** in `build_results` and the fallback paths. Keep
`is_aligned` and `notes` for compatibility; `notes` becomes human detail only.

**P1-3 — Replace the substring classifier** in the UI with a switch over `placement` and
`reason`. Delete `NoteContains` from the categorization path.

**P1-4 — One Reference line**, derived from `mode`; delete the duplicate strings.

**P1-5 — Golden contract test.** A request and a manifest JSON checked into the repo; a
Rust test parses the request and emits the manifest, a C# test parses both. Renaming any
field or vocabulary value fails a test instead of a user's run.

**P1-6 - ABI bump.** `ExpectedVersionPrefix` to `telltale_sync_core v0.3.` and the crate
version with it, so a UI/DLL mismatch is reported instead of half-working.

**P1-7 - Make the reference explicit in the manifest.** `master_track_id` is empty in global
mode and the UI infers a label from it. Add an optional `reference_track_id` plus the
already-added `mode`, keep `master_track_id` for legacy readers, and let the UI print the
reference without guessing.
*Exit:* a global run and a legacy run both report an unambiguous reference label.

**Gate:** on a known project, summary counts are identical before and after; the contract
test fails when a field is renamed; a mismatched DLL produces the version error, not a
silent default.

---

## P2 — Ambiguity as a first-class outcome

The parked fixture (`_fixtures/music/`, git-ignored) already localizes the music failure:
music pairs tie to within 0.003–0.007 NCC, speech separates by 0.721, and the PA pair locks
onto a coarse lag that refinement cannot escape because the search radius is ±0.75 s.

**P2-1 — Return top-k peaks from the coarse scan.** `pick_best_lag` currently yields a
single winner. Return the best few distinct lags with NCC and overlap so downstream can see
that a tie exists. Keep `find_envelope_lag` as a wrapper.

**P2-2 — Fix the coarse ranking bias.** `rank = ncc * sqrt(overlap/base)` lets a lag that
hides most of the shorter file beat the truth by 0.007 NCC. Rank by NCC with a minimum
overlap requirement and use overlap as a tiebreak, not a multiplier.
*Exit:* the `pa` fixture chooses `+7.12 ± 0.02`.

**P2-3 — Carry ambiguity in the model.** `AudioEvidence` gains `margin`,
`second_lag_seconds`, `overlap_ratio`; the manifest can report `reason=ambiguous`.

**P2-4 — Gate ambiguity inside the pair.** Compare the winner to the best runner-up at
least 2 s away; reject or defer below threshold. `HIGH_NCC_BYPASS = 0.65` must also require
a margin, otherwise the `loop` fixture (0.985 vs 0.985) wins by default.

**P2-5 — Bounded escape hatch.** When the margin is low, re-probe up to three coarse peaks
and refine each; pick the survivor by refined NCC and confidence. Never accept a candidate
silently when two survive.

**P2-6 — Report and refuse.** Emit `reason=ambiguous`; the UI lists those clips as left
unaligned with a plain explanation. No move, no crossfade, no lane.

**P2-7 — Fixture gate.** Add `--assert` to `check_fixture.py` and require:
`pa` |error| ≤ 20 ms · `loop` refused or flagged · `speech` unchanged · `control` rejected ·
`close`/`pad` accepted within 20 ms **or** flagged ambiguous (policy: never a wrong lag).
The script exits non-zero on failure.

**P2-8 - One real project.** The forum reviewer's music-heavy project, or a local
equivalent, with per-edge margins logged for the first time. This is the hold-out set that
stops us overfitting the synthetic fixture. Collect the evidence with the P0-8 session log
rather than asking anyone to click Copy Log before closing VEGAS.

**Fallback if P2-7 fails twice:** ship the ambiguity gate only (refuse ties), document the
limitation, and treat a different matching approach as a later module swap — not a rewrite.

**Gate:** fixture assertions pass, the hold-out project improves or is honestly unchanged,
and no previously passing speech project regresses.

---

## P3 — Test seams and coverage where the risk is

The highest-churn, most destructive file (`TimelineApplier`, 1,983 lines) has no automated
coverage because it needs a live VEGAS. The fix is a seam, not a mock of the whole host.

**P3-1 — Extract `SyncRunCoordinator`** from the control: build request → run engine →
apply → summarize. The control keeps handlers and presentation. Introduce `ISyncEngine`
and `IApplyTimeline` at that boundary so the flow can run with fakes.

**P3-2 — Split the applier into plan and execute.** `ApplyPlanner` takes the manifest plus a
timeline snapshot DTO and returns a plan (moves, lane inserts, refusals). `ApplyExecutor`
performs the VEGAS mutation from the plan. The planner is pure and unit-testable.

**P3-3 — Characterization tests first.** Capture current behaviour before changing it:
selected-scope expansion (5 selected → 5, the Pikmeir case), grouped lane moves,
crossfade prevention, negative-start shift, unaffected tracks, re-run idempotence.

**P3-4 — One gate script.** `cargo test`, `dotnet build`, the existing static gates, the
golden contract test, the applier planner tests, and (opt-in) the fixture assertions.
One command, one exit code.

**P3-5 — Regression fixtures from user reports.** A timeline snapshot + manifest pair per
reported bug, added to the planner tests. "Pikmeir 5→22" becomes a named test that cannot
regress.

**Gate:** the coordinator runs headless with a fake engine; the planner covers the named
regressions; the gate script is what CI (or a pre-release checklist) runs.

---

## P4 — Deferred decomposition (only when touched)

Do not start these for their own sake.

- **P4-1** Split `global_pipeline.rs` (2,963 lines; `run_global` 421, `build_results` 354)
  into `candidates.rs`, `measure.rs`, `solve.rs`, `assemble.rs` at the next structural
  change. Move tests with the code.
- **P4-2** Re-check `VegasAudioSyncControl.xaml.cs` after P3-1; split further only if still
  above ~800 lines.
- **P4-3** Move tuned constants into a documented `Thresholds` struct with a changelog of
  values and the fixture that justified each change. The Dec 5 tuning currently has no
  record of why the numbers moved.

---

## P5 — Product/ops decision gate (parallel, non-code)

- **P5-1** Pricing experiment: keep the free download, add a clear $9 suggestion at
  checkout. 30 days.
- **P5-2** Write the outcome before the experiment: e.g. "no paid sales and flat downloads
  after 30 days → maintenance-only mode (no deletion, no new features)". Decommissioning is
  a business decision with a trigger, not a reaction to one bug.
- **P5-3** Support path: one documented place for logs and project samples so reports are
  reproducible.

---

## Non-goals

- No rewrite. No DI container. No interface per service. No event bus.
- No splitting the FFI further; the C ABI is already the right seam.
- No new matching algorithm family before P2 is measured against the hold-out project.
- No real-time preview, GPU work, or standalone app in this roadmap.

## Risks

| Risk | Mitigation |
|---|---|
| Additive schema still breaks an old DLL/UI pair | ABI prefix bump + defaults + contract test |
| Ambiguity gate too strict, refuses good music | Fixture thresholds + one real project + "refuse, don't move" policy |
| Applier split changes destructive behaviour | Characterization tests first; same entry point; ship behind 2.2.0 |
| Fixture overfitting | Hold-out project in P2-8; never tune to a single synthetic pair |
| Hygiene work stalls the fix | P0 is time-boxed to 1.5 days; if it overruns, park tuning in a branch |

## Definition of done

An item is done only with one of: a named passing test, a recorded command output, a
release artifact hash, or a dated decision in the log. "Works on my machine" is not an exit
criterion.

# Roda: notes for Claude sessions

**Newest wins.** the owner decides; the most recent decision is the true one. Before recommending anything about Roda's
look or use, read `docs/design.md`, then the newest merged PRs and the "Decided, not built" list at the top of
`docs/ROADMAP.md`. Older roadmap sections and the handovers (`docs/*-handover.md`) are dated history: where a later
card or PR changed them, they are out of date. If a recommendation would undo a recent decision, say so and name the
decision.

**Make shit just work (MSJW)** (the owner, 11 Dec 2026): "Don't be cruel to the user when we can fix events with code."
When Roda can handle something in code (an error, a question, a setup step, a fallback), it does; the user is told only
what they must decide or know, with the fix as a button. See `docs/design.md`, section 1.

**The direction** (11 Dec 2026): a streamlined, art deco inspired look; friendly and easier for a novice than Windows
or Linux; a graphical identity of its own, distinct from Windows. Details and what is still open: `docs/design.md`.

**Roda, Egypt** (11 Dec 2026): "Roda, Egypt - it is very 1920s by design." Named after Roda Island in Cairo; art
deco's Egyptian strand (stepped forms, sunburst) fits. Ornament, never costume. Type: Jost, and Atkinson Hyperlegible
Next at 11 px and below (2725).

**The owner's taste** (11 Dec 2026): a fan of old desktops and technology. Parts from BeOS and the likes are welcome (the
volume control's stepped wedge is the model). Overlap with other systems, Apple's included, is fine; only what a company
owns in law stays out (names, logos, registered designs, its icons, fonts and sounds). Depth shows what can be pressed (the old Mac OS X look's best idea, `docs/design.md`). On the bars that means flat at rest and raised under the pointer (2590A as the owner meant it, 11 Dec 2026): not a box all the time, and not flat on hover. Flat needs room: keep the minimum width and gap (`BarLayout`), fold what does not fit, never squeeze or box instead. Corners are cut (45°), not rounded; ornament is thin double lines (2722, 2723). Round icon buttons were not taken ("I am not sold on round icons yet", 2724); circles stay for the wheel, switches and dials. Metal Light is the theme in daily use, so show it first in mockups.

**Android as on the phone** (11 Dec 2026): "We need to keep the android experience the same as on the phone. Msjw".
Apps found, installed, updated and used as on the person's phone; no engine words; an app that cannot run is said so
before install. Gaps: ROADMAP 3ad, "As on the phone".

**Choices, not fixes.** A change to what Roda looks like is the owner's choice: a decision page with mockups first, then the
build. Question numbers are claimed in `docs/action-centre-handover.md` before a page uses them.

**Keep what we have first.** Before recommending a new library, port or rewrite, first check what already exists across
Roda, its Spokes, Ianitor, Dossier and sibling repositories in the workspace. Start every evaluation with "Keep / extend
what we have" as the baseline, naming the smallest change to it (lines of code, runtime, ongoing maintenance) and the
real gap it cannot close. Prefer a surgical slice or a small flag on an existing engine over importing a whole app.
"Skip this repo; what we have is simpler" is a good answer.

**Public repository.** No drive paths or personal details from the owner's PCs in code, tests or docs.

**Builds.** The desktop build. Never build RodaPE (`-p:RodaPE=true`) here, not even to check a change: only Ianitor builds
it, when Ianitor needs a newer one (the owner, 26 and 27 Dec 2026). Do not offer it or list it as untested. A break in it
is found and fixed when Ianitor builds it. Its `#if RODAPE` code stays, and it keeps its own bars unless a card says otherwise.

**The change board** is its own program, [Spoke-Tabula](https://github.com/Erlbon/Spoke-Tabula). Move a card on `docs/board.json`
with `Tabula move <number> <column> docs/board.json [--link <PR or commit>]`, not by editing the file.

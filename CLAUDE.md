# Roda: notes for Claude sessions

**Newest wins.** Erlend decides; the most recent decision is the true one. Before recommending anything about Roda's
look or use, read `docs/design.md`, then the newest merged PRs and the "Decided, not built" list at the top of
`docs/ROADMAP.md`. Older roadmap sections and the handovers (`docs/*-handover.md`) are dated history: where a later
card or PR changed them, they are out of date. If a recommendation would undo a recent decision, say so and name the
decision.

**Make shit just work (MSJW)** (Erlend, 11 Dec 2026): "Don't be cruel to the user when we can fix events with code."
When Roda can handle something in code (an error, a question, a setup step, a fallback), it does; the user is told only
what they must decide or know, with the fix as a button. See `docs/design.md`, section 1.

**The direction** (11 Dec 2026): a streamlined, art deco inspired look; friendly and easier for a novice than Windows
or Linux; a graphical identity of its own, distinct from Windows. Details and what is still open: `docs/design.md`.

**Choices, not fixes.** A change to what Roda looks like is Erlend's choice: a decision page with mockups first, then the
build. Question numbers are claimed in `docs/action-centre-handover.md` before a page uses them.

**Public repository.** No drive paths or personal details from Erlend's PCs in code, tests or docs.

**Builds.** The desktop build and RodaPE (`-p:RodaPE=true`); RodaPE keeps its own bars unless a card says otherwise.

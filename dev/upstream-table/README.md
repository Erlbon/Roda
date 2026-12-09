# Upstream table

Which open-source projects Roda is built on or has ported code from, which version of each, and how far upstream has moved on.

- `programs.json`: edited by hand. One entry per program: the GitHub repo, the version we use (`ours_ref`), our patches, what went upstream, whether its open issues were read. For ported code, `ported` names the file and the day of the port; the table then counts later upstream changes to that file.
- `update.py`: `python -I dev/upstream-table/update.py` (needs `gh`, logged in; every call is read-only). `--offline` rebuilds the pages from the last data. It also scans the `.csproj` and `.props` files and warns when a package is new or its pinned version no longer matches `programs.json`.
- Output, in `out/` (not in git): `index.html` (open it in a browser), `TABLE.md`, `CHANGES.md` (what moved since the last run), `data.json`.

The same script and layout are used by [Ianitor](https://github.com/Erlbon/Ianitor/tree/main/dev/upstream-table), which ships RodaPE.

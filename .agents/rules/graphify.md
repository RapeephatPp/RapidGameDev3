---
trigger: always_on
description: Consult the graphify knowledge graph at graphify-out/ for codebase and architecture questions.
---

## graphify

This project has a graphify knowledge graph at graphify-out/.

Rules:
- For codebase, architecture, or cross-file relationship questions, when `graphify-out/graph.json` exists, first run `graphify query "<question>"` (CLI) or `query_graph` (MCP). Use `graphify path "<A>" "<B>"` / `shortest_path` for relationships and `graphify explain "<concept>"` / `get_node` for focused concepts. When the answer is under a Markdown heading, `graphify section "<heading>"` / `get_section` returns that section's text, so the .md need not be opened. For quick 1-2 line symbol lookups or exact string searches, direct `grep` / `Select-String` is also fine.
- **Unity Inspector Blind Spot**: `graphify-out/` only indexes C# AST and `.md` docs—it does NOT track references wired in `.unity` scenes, `.prefab` prefabs, or `.asset` ScriptableObjects (nor `UnityEvent` Inspector bindings). Never conclude a class, method, or `[SerializeField]` member is unused based solely on the graph without checking Scene/Prefab/Asset files.
- If `graphify-out/wiki/index.md` exists, navigate it instead of reading raw files.
- Read `graphify-out/GRAPH_REPORT.md` only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code files in this session, run `graphify update .` to keep the graph current (AST-only, no API cost). If files were deleted or `.graphifyignore` shrank the graph, pass `--force`.

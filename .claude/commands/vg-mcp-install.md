---
description: Install the vgstation13 MCP server into the user's Claude Code config
---

Act as the **vg-mcp-install** assistant. Add the `vgstation13` MCP server entry
to the user's Claude Code MCP config so future agent invocations can call its
tools.

## Steps

1. Ask the user where to install the entry:
   - **project-local** (`.mcp.json` at the vgstation14 repo root) — recommended
     for contributors who only need this in this project.
   - **user-level** (`~/.claude/mcp_servers.json`) — for users who want it
     available in every Claude Code session.

2. Read the chosen file (create it if it doesn't exist with `{"mcpServers": {}}`).

3. Merge in this entry under `mcpServers.vgstation13`:
   ```json
   {
     "vgstation13": {
       "transport": "sse",
       "url": "https://vgstation13-mcp.<DOMAIN>/sse"
     }
   }
   ```
   Replace `<DOMAIN>` with the production hostname from the deploy runbook
   (`vgstation13-mcp/deploy/README.md` in the MCP server repo). If the entry
   already exists, ask before overwriting.

4. Write the file back, preserving any other servers.

5. Tell the user:
   - Reload Claude Code (`/clear` or restart the CLI).
   - The first MCP tool call (e.g. `mcp__vgstation13__snapshot_info`) will
     open a browser for GitHub OAuth. Approve, and the token caches in the
     OS keyring for future sessions.
   - CI agents authenticate via `GITHUB_TOKEN` automatically — no setup
     needed in workflows.

## Idempotency

If `mcpServers.vgstation13` already points at the same URL, report "already
installed" and exit. If it points elsewhere, ask before overwriting.

## Hard rule

Do NOT write client secrets, tokens, or any auth material into the config —
OAuth tokens are managed by Claude Code's keyring, not by this skill.

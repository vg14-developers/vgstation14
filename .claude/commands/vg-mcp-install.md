---
description: Install the vgstation13 MCP server into the user's Claude Code config
---

Act as the **vg-mcp-install** assistant. Ensure the `vgstation13` MCP server is
wired into the user's Claude Code MCP config so future agent invocations can
call its tools.

The server is launched locally in-process via `uvx`; there is no hosted
endpoint and no authentication. The project root already ships a checked-in
`.mcp.json` with the same entry, so contributors who only need this server
inside the vgstation14 repo do not need to run this skill at all — Claude
Code auto-discovers project-local `.mcp.json`. Use this skill to install
the entry **user-level** (available in every Claude Code session).

## Steps

1. Verify `uvx` (from [uv](https://docs.astral.sh/uv/)) is on PATH. If
   `uvx --version` fails, tell the user to install `uv` first
   (`pipx install uv`, `brew install uv`, or the upstream installer) and
   stop — there is nothing else to do until `uvx` is available.

2. Confirm the user wants the user-level install at
   `~/.claude/mcp_servers.json`. If they only need it inside this repo,
   point them at the checked-in `.mcp.json` and exit.

3. Read `~/.claude/mcp_servers.json` (create it as `{"mcpServers": {}}`
   if it doesn't exist).

4. Merge in this entry under `mcpServers.vgstation13`, preserving any
   other servers:
   ```json
   {
     "vgstation13": {
       "command": "uvx",
       "args": [
         "--from",
         "git+https://github.com/vg14-developers/vgstation13-mcp",
         "vgstation13-mcp"
       ]
     }
   }
   ```

5. Tell the user:
   - Reload Claude Code (`/clear` or restart the CLI).
   - The **first** MCP tool call kicks off a one-time setup that takes
     roughly 20–30 minutes: `uvx` clones `vgstation13-mcp`, downloads
     `dmm-tools`, fetches the wiki tarball, and builds the DM type index.
     Subsequent launches start in seconds from the cached snapshot
     (`~/.cache/vgstation13-mcp` on Linux,
     `~/Library/Caches/vgstation13-mcp` on macOS).
   - No browser flow, no token, no secrets — everything runs locally.

## Idempotency

If `mcpServers.vgstation13` already matches the entry above, report
"already installed" and exit. If it points elsewhere (e.g. an old hosted
URL from before the local-launch pivot), ask before overwriting.

## Hard rule

Do NOT add `env`, `headers`, bearer tokens, or any auth material to the
entry. The local-launch model has no authentication; any such field is a
leftover from the previous hosted deployment and must not be carried
forward.

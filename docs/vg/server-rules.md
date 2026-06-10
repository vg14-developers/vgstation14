# Server rules and `server.rules_file`

This documents how the in-client server rules work on vgstation14 and how a
server operator points the client at the /vg/-authored ruleset.

## How the rules system works

When a player connects, the server tells the client which rules guide entry to
show (see `Content.Server/Info/RulesManager.cs`). The client then resolves that
entry and renders it in the rules popup and the Rules & Info window (see
`Content.Client/UserInterface/Systems/Info/InfoUIController.cs`).

The wiring has three layers:

1. **The CVar** — `server.rules_file` (defined in
   `Content.Shared/CCVar/CCVars.Server.cs`). Its value is the **id of a
   `guideEntry` prototype**, *not* a file path. On vgstation14 it defaults to
   `vgStationRuleset` (the /vg/-authored ruleset below), so the fork ships with
   the /vg/ rules active out of the box. Upstream's default is `DefaultRuleset`,
   the placeholder "this server has not written any rules" stub.
2. **The `guideEntry` prototype** — a prototype whose `text` field is the
   `ResPath` of the actual rules document under `Resources/ServerInfo/`.
3. **The rules document** — an `.xml` Guidebook document containing the rules
   text in Guidebook markup.

### The "DefaultRuleset" fallback

If `server.rules_file` is set to a prototype id that does not exist, the client
cannot index it, logs an error, and falls back to `DefaultRuleset`:

```
Couldn't find the following prototype: <id>. Falling back to DefaultRuleset,
please check that the server has the rules set up correctly
```

(see `InfoUIController.GetCoreRuleEntry`). This is the failure mode behind the
"rules render as DefaultRuleset" bug: the CVar must be set to a **prototype
id**, not a file name or a path. Setting it to e.g.
`"Resources/ServerInfo/.../Rules.xml"` will silently render the default stub.

## The /vg/ ruleset

The /vg/-authored ruleset ships as:

| Layer | Path |
| --- | --- |
| `guideEntry` prototype (`id: vgStationRuleset`) | `Resources/Prototypes/_vg/Guidebook/rules.yml` |
| Rules document | `Resources/ServerInfo/Guidebook/ServerRules/_vg/Rules.xml` |
| Entry name (localized) | `Resources/Locale/en-US/_vg/guidebook/guides.ftl` |

## Pointing a server at the /vg/ ruleset

Set the CVar to the prototype **id** `vgStationRuleset`. Either:

**Via a config preset** (recommended). A ready-made example ships at
`Resources/ConfigPresets/_vg/vgstation.toml`:

```toml
[server]
rules_file = "vgStationRuleset"
```

Load it by adding it to `config.presets` (path is relative to the
`ConfigPresets/` resource dir, without the `.toml` extension):

```toml
[config]
presets = "_vg/vgstation"
```

**Directly in your server config** (`server_config.toml`):

```toml
[server]
rules_file = "vgStationRuleset"
```

After changing this, restart the server. New connections will see the /vg/
ruleset; clients cache "rules last seen" per `server.id`, so to re-prompt
yourself locally either change `server.id` or clear the cooldown.

## Authoring or amending the rules

Edit `Resources/ServerInfo/Guidebook/ServerRules/_vg/Rules.xml` using Guidebook
markup (headings with `#`/`##`, `[color]`, `[textlink]`, lists). The
`GuideEntryPrototypeTests.Validate` integration test parses every `guideEntry`
document, so a malformed rules document fails CI rather than rendering broken
in-client.

> The exact policy wording in `Rules.xml` mirrors the /vg/station rule
> *categories* (admin discretion, IC/OOC, "don't be a dick", metagaming /
> powergaming, antagonists, silicons, bans). The authoritative rules live on
> the /vg/station wiki; confirm verbatim wording with /vg/ staff before treating
> this document as canonical.

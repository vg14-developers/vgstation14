<div class="header" align="center">

# vgstation14

</div>

vgstation14 is a fork of [Space Station 14](https://github.com/space-wizards/space-station-14),
the C# / [RobustToolbox](https://github.com/space-wizards/RobustToolbox) remake
of Space Station 13. It is maintained by the /vg/station13 community as the
successor to [vgstation13](https://github.com/vgstation-coders/vgstation13) — its
BYOND-based SS13 codebase — and ports content forward from it.

During the soft-fork era the project tracks upstream Space Station 14 closely;
all divergence is deliberate and recorded. See [`docs/vg/`](docs/vg/) for the
design pillars and divergence policy.

## Prior SS14 attempts

vgstation14 is the /vg/ community's third attempt at moving the codebase to
SS14. Two earlier, now-dormant repos remain useful as prior art when porting
features and are cited from this repo's parity issues:

- [vgstation-coders/vgstation14](https://github.com/vgstation-coders/vgstation14) —
  the earliest attempt, built directly on upstream Space Station 14 (the
  Space Wizards / "WizDen" codebase). Predates the 13.5 attempt.
- [vgstation-coders/vgstation13.5](https://github.com/vgstation-coders/vgstation13.5) —
  the next attempt, based on the [Einstein Engines](https://github.com/Simple-Station/Einstein-Engines)
  fork rather than upstream SS14. Cited as "13.5 prior art" on many parity
  issues in this repo.

## Contributing

Contributions are welcome. Before you start, read:

- [AGENTS.md](AGENTS.md) — the golden rule, build/test commands, PR conventions.
- [CONTRIBUTING.md](CONTRIBUTING.md) — contribution guidelines.
- [docs/vg/divergence-policy.md](docs/vg/divergence-policy.md) — how divergence
  is kept isolated so upstream merges stay cheap.

## AI-generated contributions

Upstream Space Station 14 [does not accept AI-generated
contributions](https://github.com/space-wizards/space-station-14#ai-generated-contributions-disclaimer).
vgstation14 takes the opposite position: **AI-generated and AI-assisted code is
explicitly allowed and welcome.** The fork is built with agentic development by
design.

The reasoning is practical. vgstation14 is re-implementing a large BYOND/SS13
game in an entirely new C#/ECS codebase, and the volume of features to port
forward is enormous. Modern LLMs are genuinely good at writing C# — a
statically typed, well-tooled language with a large training corpus — and they
let that backlog move at a realistic pace. Crucially, this is only safe because
**every LLM-produced change passes through the same high level of human review,
build, and CI as any other contribution.** Generated code earns its merge on
merit; how it was produced gives it no shortcut.

This permission is not unconditional:

- **Code only — assets are still prohibited.** AI-generated artwork, sprites,
  sound files, or other assets are not accepted, exactly as upstream forbids
  them. This section covers code (including YAML prototypes) only.
- **Review and understand what you submit.** You are responsible for every line
  in your PR. Read the generated diff, confirm it does what you intend, and be
  ready to explain and defend it in review. Do not fire off PRs you have not
  read and understood.
- **Upstream's rules still bind upstream.** Any contribution forwarded to
  [Space Station 14](https://github.com/space-wizards/space-station-14) must
  comply with upstream's AI-generated contributions disclaimer. Because that
  disclaimer forbids AI-generated code, this repository explicitly blocks
  agents from opening pull requests against upstream — a `PreToolUse` hook in
  [`.claude/settings.json`](.claude/settings.json) enforces it, and
  [AGENTS.md](AGENTS.md) documents the rule.

## Building

Requires the .NET 10 SDK.

1. Clone the repository:
   ```shell
   git clone https://github.com/vg14-developers/vgstation14.git
   ```
2. Initialise submodules and the engine:
   ```shell
   cd vgstation14
   python RUN_THIS.py
   ```
3. Build:
   ```shell
   dotnet build
   ```

For detailed setup, the upstream [SS14 setup guide](https://docs.spacestation14.com/en/general-development/setup.html)
applies — the codebase and engine are shared.

## License

Code in this repository is licensed under the [MIT license](LICENSE.TXT).

Most assets are licensed under [CC-BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/)
unless stated otherwise; some are under the non-commercial
[CC-BY-NC-SA 3.0](https://creativecommons.org/licenses/by-nc-sa/3.0/). Each
asset's license and copyright are recorded in its `meta.json`.

vgstation14 is derived from Space Station 14 by the Space Wizards Federation and
retains all upstream attribution.

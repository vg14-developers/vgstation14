#!/usr/bin/env python
"""Build a before/after review gallery for the icons a PR changes.

For every PNG a pull request modifies, extract the BEFORE version (the tree the
PR diffs against = merge-base of its base and head) and the AFTER version (the
PR's head), drop both into <out>/before and <out>/after as <idx>.png, and emit
<out>/manifest.json. `serve_review.py` then serves the gallery and `index.html`
lets a human tick "cancel" boxes; `apply_cancellations.py` reverts the ticked
icons.

Baseline = merge-base(base.sha, head.sha) resolved from the GitHub PR, NOT
`git merge-base master HEAD`: a local master ref is often stale (squash merges
orphan a branch's base), which would drag unrelated already-merged PRs into the
diff. Resolving the SHAs from the PR mirrors exactly what GitHub shows.

Usage:
    python build_review.py --pr 465 [--repo vg14-developers/vgstation14] [--out DIR]
    python build_review.py --base <ref> --head <ref> [--out DIR]   # manual refs

The gallery is a runtime artifact (876+ PNGs) and must not be committed; the
default --out (.gallery next to this script) is .gitignored.
"""
import argparse
import io
import json
import os
import subprocess
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_REPO = "vg14-developers/vgstation14"
DEFAULT_GLOB = "Resources/Textures/**/*.png"


def run(args, repo_root, binary=False, check=True):
    r = subprocess.run(["git", *args], cwd=repo_root, capture_output=True)
    if check and r.returncode != 0:
        raise RuntimeError(f"git {' '.join(args)} failed: {r.stderr.decode('utf-8', 'replace')}")
    return r if binary else r.returncode, (r.stdout.decode("utf-8") if not binary else r.stdout)


def git_out(args, repo_root):
    r = subprocess.run(["git", *args], cwd=repo_root, capture_output=True)
    if r.returncode != 0:
        raise RuntimeError(f"git {' '.join(args)} failed: {r.stderr.decode('utf-8', 'replace')}")
    return r.stdout.decode("utf-8")


def git_show(ref, path, repo_root):
    r = subprocess.run(["git", "show", f"{ref}:{path}"], cwd=repo_root, capture_output=True)
    return (r.stdout if r.returncode == 0 else None)


def repo_root_of(start):
    return git_out(["rev-parse", "--show-toplevel"], start).strip()


def have_commit(sha, repo_root):
    return subprocess.run(["git", "cat-file", "-e", f"{sha}^{{commit}}"],
                          cwd=repo_root, capture_output=True).returncode == 0


def resolve_pr(pr, repo, repo_root):
    """Return (baseline_sha, head_sha, head_ref, title) for a PR, fetching the
    commits if the local object DB is missing them."""
    data = json.loads(subprocess.check_output(
        ["gh", "api", f"repos/{repo}/pulls/{pr}"], text=True))
    base_sha, head_sha = data["base"]["sha"], data["head"]["sha"]
    base_ref, head_ref = data["base"]["ref"], data["head"]["ref"]
    title = data.get("title", "")
    for sha, ref in ((base_sha, base_ref), (head_sha, head_ref)):
        if not have_commit(sha, repo_root):
            subprocess.run(["git", "fetch", "origin", ref], cwd=repo_root, capture_output=True)
        if not have_commit(sha, repo_root):
            subprocess.run(["git", "fetch", "origin", sha], cwd=repo_root, capture_output=True)
        if not have_commit(sha, repo_root):
            sys.exit(f"error: commit {sha[:9]} ({ref}) not available locally and could not be fetched")
    baseline = git_out(["merge-base", base_sha, head_sha], repo_root).strip()
    return baseline, head_sha, head_ref, title


def parse_state_path(path):
    """('Resources/Textures/Objects/Consumable/drinks.rsi/cola.png') ->
       (display_rsi, state). display_rsi is relative to Resources/Textures/."""
    parts = path.split("/")
    rsi_i = next((i for i, s in enumerate(parts) if s.endswith(".rsi")), None)
    rsi = "/".join(parts[:rsi_i + 1]) if rsi_i is not None else os.path.dirname(path)
    prefix = "Resources/Textures/"
    rsi_disp = rsi[len(prefix):] if rsi.startswith(prefix) else rsi
    state = os.path.splitext(parts[-1])[0]
    return rsi_disp, state


def visible_diff(b_bytes, a_bytes):
    """(identical, size_changed, (bw,bh), (aw,ah)). identical = no pixel differs
    visibly (alpha-aware: RGB under alpha==0 on both sides is ignored)."""
    bi = Image.open(io.BytesIO(b_bytes)).convert("RGBA")
    ai = Image.open(io.BytesIO(a_bytes)).convert("RGBA")
    if bi.size != ai.size:
        return False, True, bi.size, ai.size
    bp, ap = bi.load(), ai.load()
    w, h = bi.size
    for y in range(h):
        for x in range(w):
            br, bg, bb, ba = bp[x, y]
            ar, ag, ab, aa = ap[x, y]
            if ba != aa or (ba > 0 and (br, bg, bb) != (ar, ag, ab)):
                return False, False, bi.size, ai.size
    return True, False, bi.size, ai.size


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--pr", type=int, help="PR number to review")
    ap.add_argument("--repo", default=DEFAULT_REPO, help="owner/name for --pr")
    ap.add_argument("--base", help="baseline ref (manual mode; overrides --pr)")
    ap.add_argument("--head", help="after ref (manual mode; overrides --pr)")
    ap.add_argument("--glob", default=DEFAULT_GLOB, help="pathspec for changed files")
    ap.add_argument("--repo-path", default=HERE, help="any path inside the git repo")
    ap.add_argument("--out", default=os.path.join(HERE, ".gallery"),
                    help="gallery output dir (runtime artifact; .gitignored)")
    a = ap.parse_args()

    repo_root = repo_root_of(a.repo_path)

    if a.base and a.head:
        baseline = git_out(["rev-parse", a.base], repo_root).strip()
        head = git_out(["rev-parse", a.head], repo_root).strip()
        pr, repo, title = None, a.repo, f"{a.base}..{a.head}"
    elif a.pr:
        baseline, head, head_ref, title = resolve_pr(a.pr, a.repo, repo_root)
        pr, repo = a.pr, a.repo
    else:
        ap.error("provide --pr N, or both --base and --head")

    paths = [l for l in git_out(["diff", "--name-only", baseline, head, "--", a.glob],
                                repo_root).splitlines() if l.strip()]
    paths = [p for p in paths if p.endswith(".png")]
    paths.sort()
    if not paths:
        sys.exit(f"no changed PNGs matching {a.glob} between {baseline[:9]} and {head[:9]}")

    before_dir, after_dir = os.path.join(a.out, "before"), os.path.join(a.out, "after")
    os.makedirs(before_dir, exist_ok=True)
    os.makedirs(after_dir, exist_ok=True)

    entries, identical_n, size_n, missing_before = [], 0, 0, 0
    for i, path in enumerate(paths):
        idx = f"{i:04d}"
        a_bytes = git_show(head, path, repo_root)
        b_bytes = git_show(baseline, path, repo_root)
        if a_bytes is None:
            continue  # deleted at head; nothing to show
        with open(os.path.join(after_dir, idx + ".png"), "wb") as f:
            f.write(a_bytes)
        before_ok = b_bytes is not None
        if before_ok:
            with open(os.path.join(before_dir, idx + ".png"), "wb") as f:
                f.write(b_bytes)
        else:
            missing_before += 1

        rsi_disp, state = parse_state_path(path)
        e = {"id": idx, "path": path, "rsi": rsi_disp, "state": state,
             "before": before_ok, "identical": False, "size_changed": False,
             "bw": None, "bh": None, "aw": None, "ah": None}
        if before_ok:
            ident, sz, (bw, bh), (aw, ah) = visible_diff(b_bytes, a_bytes)
            e.update(identical=ident, size_changed=sz, bw=bw, bh=bh, aw=aw, ah=ah)
            identical_n += ident
            size_n += sz
        else:
            ai = Image.open(io.BytesIO(a_bytes))
            e["aw"], e["ah"] = ai.size
        entries.append(e)

    manifest = {"pr": pr, "repo": repo, "title": title, "baseline": baseline, "head": head,
                "count": len(entries), "identical": identical_n, "size_changed": size_n,
                "missing_before": missing_before, "entries": entries}
    with open(os.path.join(a.out, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1)

    # in-script verification
    for e in entries:
        assert os.path.exists(os.path.join(after_dir, e["id"] + ".png"))
        if e["before"]:
            assert os.path.exists(os.path.join(before_dir, e["id"] + ".png"))

    print(f"pr={pr} repo={repo}")
    print(f"baseline (before) = {baseline}")
    print(f"head     (after)  = {head}")
    print(f"entries: {len(entries)} | identical(visible): {identical_n} | "
          f"size-changed: {size_n} | missing-before: {missing_before}")
    if identical_n:
        print("WARNING: visibly-identical before/after (unexpected for a real reskin):")
        for e in entries:
            if e["identical"]:
                print("  ", e["path"])
    print(f"-> {a.out}/manifest.json (+ before/ after/)")


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""Launch the two-process in-game harness for one scenario and collect artifacts.

Starts a headless Content.Server armed with the scenario, waits for its
'server-ready' marker, launches the windowed Content.Client connected to it,
then waits for 'results.json'. Enforces a timeout and always kills both
processes. Prints the artifacts directory and exits non-zero on timeout/error.
"""
import argparse
import os
import shutil
import subprocess
import sys
import time


def main() -> int:
    p = argparse.ArgumentParser()
    p.add_argument("--repo", required=True, help="repo root (worktree)")
    p.add_argument("--scenario", required=True, help="absolute path to scenario JSON")
    p.add_argument("--artifacts", required=True, help="absolute artifacts dir")
    p.add_argument("--port", type=int, default=15151)
    p.add_argument("--timeout", type=int, default=180)
    p.add_argument("--auth-arg", default="--cvar auth.mode=0",
                   help="exact auth flag(s) confirmed by a connectivity smoke run")
    args = p.parse_args()

    if os.path.isdir(args.artifacts):
        shutil.rmtree(args.artifacts)
    os.makedirs(args.artifacts, exist_ok=True)
    ready = os.path.join(args.artifacts, "server-ready")
    results = os.path.join(args.artifacts, "results.json")

    server_cmd = [
        "dotnet", "run", "--project", "Content.Server", "--", "--cvar",
        "game.dummyticker=true", "--cvar", "game.lobbyenabled=false",
        "--cvar", f"net.port={args.port}",
        *args.auth_arg.split(),
        "--cvar", f"vg.harness.scenario={args.scenario}",
        "--cvar", f"vg.harness.artifacts_dir={args.artifacts}",
    ]
    client_cmd = [
        "dotnet", "run", "--project", "Content.Client", "--",
        "--connect", "--connect-address", f"127.0.0.1:{args.port}",
        "--cvar", "player.name=HarnessBot", "--cvar", "vg.harness.client=true",
    ]

    server = subprocess.Popen(server_cmd, cwd=args.repo)
    client = None
    try:
        deadline = time.time() + args.timeout
        while not os.path.exists(ready):
            if time.time() > deadline or server.poll() is not None:
                print("ERROR: server never became ready", file=sys.stderr)
                return 2
            time.sleep(0.5)

        client = subprocess.Popen(client_cmd, cwd=args.repo)
        while not os.path.exists(results):
            if time.time() > deadline:
                print("ERROR: timed out waiting for results.json", file=sys.stderr)
                return 3
            time.sleep(0.5)

        # Give both a moment to exit cleanly on the quit event.
        time.sleep(5)
        print(f"ARTIFACTS: {args.artifacts}")
        return 0
    finally:
        for proc in (client, server):
            if proc and proc.poll() is None:
                proc.terminate()
                try:
                    proc.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    proc.kill()


if __name__ == "__main__":
    raise SystemExit(main())

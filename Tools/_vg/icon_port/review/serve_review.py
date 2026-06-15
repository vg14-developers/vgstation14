#!/usr/bin/env python
"""Serve an icon before/after review gallery and capture cancellations.

GET  /          -> index.html + the before/ after/ PNGs + manifest.json
POST /submit    -> body {"cancel":[<repo-relative png paths>], ...}; writes
                   cancellations.json into the served dir and 200s.

Run:  python serve_review.py [--dir DIR] [--port 8753]
then open http://localhost:<port>/ . The cancellations.json it writes is what
apply_cancellations.py consumes. Deterministic path, no Downloads guessing.
"""
import argparse
import json
import os
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))


def make_handler(serve_dir):
    outfile = os.path.join(serve_dir, "cancellations.json")

    class Handler(SimpleHTTPRequestHandler):
        def do_POST(self):
            if self.path.rstrip("/") != "/submit":
                self.send_error(404)
                return
            try:
                n = int(self.headers.get("Content-Length", 0))
                payload = json.loads(self.rfile.read(n).decode("utf-8")) if n else {}
                cancel = [str(p) for p in payload.get("cancel", [])]
                payload["cancel"] = cancel
                payload["count"] = len(cancel)
                with open(outfile, "w", encoding="utf-8") as f:
                    json.dump(payload, f, indent=1)
                print(f"[submit] wrote {len(cancel)} cancellation(s) -> {outfile}", flush=True)
                body = json.dumps({"ok": True, "count": len(cancel), "path": outfile}).encode("utf-8")
                self.send_response(200)
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)
            except Exception as exc:  # noqa: BLE001
                print(f"[submit] ERROR: {exc}", flush=True)
                self.send_error(500, str(exc))

        def end_headers(self):
            self.send_header("Cache-Control", "no-store")
            super().end_headers()

        def log_message(self, *args):
            pass  # quiet GET logging; submits print explicitly

    return partial(Handler, directory=serve_dir)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--dir", default=os.path.join(HERE, ".gallery"),
                    help="gallery dir produced by build_review.py")
    ap.add_argument("--port", type=int, default=8753)
    a = ap.parse_args()
    serve_dir = os.path.abspath(a.dir)
    if not os.path.exists(os.path.join(serve_dir, "manifest.json")):
        ap.error(f"no manifest.json in {serve_dir} — run build_review.py first")

    httpd = ThreadingHTTPServer(("127.0.0.1", a.port), make_handler(serve_dir))
    print(f"icon review serving {serve_dir}", flush=True)
    print(f"open  ->  http://localhost:{a.port}/", flush=True)
    print(f"submit writes -> {os.path.join(serve_dir, 'cancellations.json')}", flush=True)
    httpd.serve_forever()


if __name__ == "__main__":
    main()

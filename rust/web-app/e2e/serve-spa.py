#!/usr/bin/env python3
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

DIST = Path(__file__).resolve().parents[1] / "dist"


class SpaHandler(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=DIST, **kwargs)

    def do_GET(self):
        requested = urlsplit(self.path).path.lstrip("/")
        candidate = DIST / requested
        if not candidate.exists() and not Path(requested).suffix:
            self.path = "/index.html"
        super().do_GET()


ThreadingHTTPServer(("127.0.0.1", 8088), SpaHandler).serve_forever()  # NOSONAR: loopback-only local Playwright fixture, not a deployed service.

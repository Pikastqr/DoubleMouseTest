#!/usr/bin/env python3
import http.server
import json
import os
import re
import socketserver
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parent
PROJECT_DIR = ROOT_DIR.parent
CHARTS_DIR = PROJECT_DIR / "Assets" / "Resources" / "Charts"
AUDIO_FILE = PROJECT_DIR / "Assets" / "Resources" / "Audio" / "RhythmSong.ogg"
PORT = 8765


class EditorHandler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(ROOT_DIR), **kwargs)

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def do_GET(self):
        if self.path == "/audio/RhythmSong.ogg":
            self._serve_audio()
            return

        m = re.fullmatch(r"/api/chart/([ABC])", self.path)
        if m:
            slot = m.group(1)
            chart_path = CHARTS_DIR / f"CustomChart_{slot}.json"
            if not chart_path.exists():
                payload = json.dumps({
                    "difficulty": f"CUSTOM_{slot}",
                    "approachTime": 0.96,
                    "bpm": 152.0,
                    "beatOffset": 0.3197,
                    "notes": []
                }, ensure_ascii=False, indent=2).encode("utf-8")
            else:
                payload = chart_path.read_bytes()
            self.send_response(200)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(payload)))
            self.end_headers()
            self.wfile.write(payload)
            return

        super().do_GET()

    def do_POST(self):
        m = re.fullmatch(r"/api/chart/([ABC])", self.path)
        if not m:
            self.send_error(404, "Not Found")
            return

        slot = m.group(1)
        length = int(self.headers.get("Content-Length", "0"))
        raw = self.rfile.read(length)
        try:
            parsed = json.loads(raw.decode("utf-8"))
        except Exception as exc:
            self.send_error(400, f"Invalid JSON: {exc}")
            return

        CHARTS_DIR.mkdir(parents=True, exist_ok=True)
        chart_path = CHARTS_DIR / f"CustomChart_{slot}.json"
        formatted = json.dumps(parsed, ensure_ascii=False, indent=2) + "\n"
        chart_path.write_text(formatted, encoding="utf-8")

        resp = json.dumps({"ok": True, "path": str(chart_path)}).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(resp)))
        self.end_headers()
        self.wfile.write(resp)

    def _serve_audio(self):
        if not AUDIO_FILE.exists():
            self.send_error(404, "RhythmSong.ogg not found")
            return

        file_size = AUDIO_FILE.stat().st_size
        range_header = self.headers.get("Range")
        start = 0
        end = file_size - 1
        status = 200

        if range_header:
            m = re.match(r"bytes=(\d*)-(\d*)", range_header)
            if m:
                if m.group(1):
                    start = int(m.group(1))
                if m.group(2):
                    end = min(int(m.group(2)), file_size - 1)
                if start <= end < file_size:
                    status = 206

        chunk_len = end - start + 1
        self.send_response(status)
        self.send_header("Content-Type", "audio/ogg")
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Content-Length", str(chunk_len))
        if status == 206:
            self.send_header("Content-Range", f"bytes {start}-{end}/{file_size}")
        self.end_headers()

        with AUDIO_FILE.open("rb") as f:
            f.seek(start)
            remaining = chunk_len
            while remaining > 0:
                buf = f.read(min(65536, remaining))
                if not buf:
                    break
                self.wfile.write(buf)
                remaining -= len(buf)

    def log_message(self, format, *args):
        pass


class ReusableTCPServer(socketserver.ThreadingMixIn, socketserver.TCPServer):
    allow_reuse_address = True
    daemon_threads = True


def main():
    os.chdir(str(ROOT_DIR))
    with ReusableTCPServer(("127.0.0.1", PORT), EditorHandler) as httpd:
        print(f"DoubleMouse Chart Editor running at http://127.0.0.1:{PORT}")
        print(f"Saving charts directly to {CHARTS_DIR}")
        httpd.serve_forever()


if __name__ == "__main__":
    main()

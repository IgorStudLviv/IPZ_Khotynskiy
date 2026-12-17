"""Local training preview. Render labels from XAML and forward requests to the TCP server."""
import argparse
import json
import socket
import subprocess
import xml.etree.ElementTree as ET
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path


def xaml_values(client):
    ns = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
    result = {}
    for name in ("MainWindow", "BookingWindow", "OrderWindow", "Styles"):
        root = ET.parse(client / (name + ".xaml")).getroot()
        if name == "Styles":
            keys = "{http://schemas.microsoft.com/winfx/2006/xaml}Key"
            result["colors"] = {x.get(keys): x.get("Color") for x in root.iter(ns + "SolidColorBrush")}
            continue
        result[name] = {
            "title": root.get("Title"), "buttons": [x.get("Content") for x in root.iter(ns + "Button")],
            "labels": [x.get("Content") for x in root.iter(ns + "Label")],
            "text": [x.get("Text") for x in root.iter(ns + "TextBlock")
                     if x.get("Text") and not x.get("Text").startswith("{")],
            "tables": [[column.get("Header") for column in grid.iter(ns + "DataGridTextColumn")]
                       for grid in root.iter(ns + "DataGrid")],
        }
    return result


def run(args):
    here = Path(__file__).resolve().parent
    demo = subprocess.Popen(args.demo, stdin=subprocess.PIPE, stdout=subprocess.PIPE) if args.demo else None
    config = xaml_values(args.client)
    config["offline"] = demo is not None

    class Bridge(BaseHTTPRequestHandler):
        def output(self, status, content_type, payload):
            self.send_response(status)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(payload)))
            self.end_headers()
            self.wfile.write(payload)

        def do_GET(self):
            if self.path == "/":
                self.output(200, "text/html; charset=utf-8", (here / "preview.html").read_bytes())
            elif self.path == "/config":
                self.output(200, "application/json", json.dumps(config).encode())
            else:
                self.output(404, "text/plain", b"")

        def do_POST(self):
            if self.path != "/api":
                self.output(404, "text/plain", b"")
                return
            request = self.rfile.read(min(int(self.headers.get("Content-Length", 0)), 65536))
            try:
                request = json.dumps(json.loads(request)).encode() + b"\n"
                if demo:
                    demo.stdin.write(request)
                    demo.stdin.flush()
                    reply = demo.stdout.readline()
                else:
                    with socket.create_connection(("127.0.0.1", args.tcp), timeout=4) as connection:
                        connection.sendall(request)
                        with connection.makefile("rb") as stream:
                            reply = stream.readline(65537)
                json.loads(reply)
            except (OSError, ValueError):
                reply = json.dumps({"ok": False, "message": "Не вдалося отримати відповідь сервера."}).encode()
            self.output(200, "application/json", reply)

        def log_message(self, *_):
            pass

    try:
        with HTTPServer(("127.0.0.1", args.http), Bridge) as server:
            server.serve_forever()
    finally:
        if demo:
            demo.terminate()
            demo.wait()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--client", type=Path, required=True)
    parser.add_argument("--http", type=int, default=8080)
    parser.add_argument("--tcp", type=int, default=5050)
    parser.add_argument("--demo", nargs="+")
    run(parser.parse_args())

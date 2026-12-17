"""Run the repeatable acceptance suite. Each run uses a temporary SQLite file."""
import json
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path


def execute(server_command):
    with tempfile.TemporaryDirectory() as folder:
        folder = Path(folder)
        database = folder / "cinema.db"
        with socket.socket() as finder:
            finder.bind(("127.0.0.1", 0))
            port = finder.getsockname()[1]

        def exchange(request):
            payload = request if isinstance(request, bytes) else json.dumps(request).encode() + b"\n"
            with socket.create_connection(("127.0.0.1", port), timeout=3) as conn:
                conn.sendall(payload)
                with conn.makefile("rb") as stream:
                    return json.loads(stream.readline())

        def call(cmd, **kwargs):
            return exchange(dict(cmd=cmd, **kwargs))

        def good(reply):
            assert reply.get("ok") is True, reply
            return reply

        def error(reply, code):
            assert reply.get("ok") is False and reply.get("error") == code, reply

        class RunningServer:
            def __enter__(self):
                self.output = (folder / "server.log").open("ab")
                self.process = subprocess.Popen(server_command + [str(port), str(database)],
                                                stdout=self.output, stderr=subprocess.STDOUT)
                try:
                    for _ in range(80):
                        if self.process.poll() is not None:
                            raise RuntimeError((folder / "server.log").read_text(encoding="utf-8"))
                        try:
                            with socket.create_connection(("127.0.0.1", port), timeout=0.1):
                                return self
                        except OSError:
                            time.sleep(0.05)
                    raise RuntimeError("Server startup timed out.")
                except BaseException:
                    self.__exit__()
                    raise

            def __exit__(self, *_):
                if self.process.poll() is None:
                    self.process.terminate()
                    self.process.wait(timeout=5)
                self.output.close()

        def show(i, detail):
            print(f"T{i:02d} PASS   {detail}", flush=True)

        with RunningServer():
            sessions = good(call("LIST_SESSIONS"))["sessions"]
            assert [x["Id"] for x in sessions] == [1, 2, 3]
            assert [x["Price"] for x in sessions] == [150, 180, 200]
            show(1, "3 sessions, prices 150 / 180 / 200 UAH")

            seats = good(call("GET_SEATS", session=1))["seats"]
            assert [(s["Row"], s["Number"]) for s in seats] == [
                (row, seat) for row in range(1, 5) for seat in range(1, 7)]
            assert all(s["State"] == "FREE" for s in seats)
            show(2, "24 initially free seats (4 rows by 6)")

            reserved = good(call("RESERVE", session=1, row=1, seat=1, name="Олена"))["order"]
            assert reserved["State"] == "RESERVED" and reserved["Price"] == 150
            assert len(reserved["Code"]) == 32
            show(3, "seat 1/1 reserved, order code issued, price 150 UAH")

            error(call("RESERVE", session=1, row=1, seat=1, name="Ірина"), "SEAT_UNAVAILABLE")
            show(4, "duplicate booking rejected")

            assert good(call("GET_ORDER", code=reserved["Code"].lower()))["order"] == reserved
            show(5, "case-insensitive lookup returned the reserved order")

            bought = good(call("BUY", code=reserved["Code"]))["order"]
            assert bought == dict(reserved, State="SOLD")
            show(6, "booking bought with same code and price")

            error(call("BUY", code=reserved["Code"]), "ALREADY_SOLD")
            show(7, "repeated purchase by code rejected")

            direct = good(call("BUY", session=1, row=1, seat=2, name="Максим"))["order"]
            assert direct["State"] == "SOLD" and direct["Price"] == 150
            show(8, "seat 1/2 sold directly")

            error(call("BUY", session=1, row=1, seat=3, name="   "), "BAD_NAME")
            assert good(call("GET_SEATS", session=1))["seats"][2]["State"] == "FREE"
            show(9, "blank name rejected and seat 1/3 remained free")

            error(call("RESERVE", session=1, row=9, seat=1, name="Ірина"), "SEAT_NOT_FOUND")
            show(10, "nonexistent seat rejected")

            error(call("GET_ORDER", code="MISSING"), "ORDER_NOT_FOUND")
            show(11, "unknown order code rejected")

            with ThreadPoolExecutor(max_workers=2) as pool:
                def compete(name):
                    return call("RESERVE", session=1, row=1, seat=4, name=name)
                results = list(pool.map(compete, ["Ірина", "Андрій"]))
            assert sum(bool(x["ok"]) for x in results) == 1
            assert [x["error"] for x in results if not x["ok"]] == ["SEAT_UNAVAILABLE"]
            show(12, "exactly one winner in two concurrent requests for seat 1/4")

            error(exchange(b"{broken\n"), "BAD_REQUEST")
            error(call("NOT_A_COMMAND"), "UNKNOWN_COMMAND")
            error(call("GET_SEATS", session=999), "SESSION_NOT_FOUND")
            assert len(good(call("LIST_SESSIONS"))["sessions"]) == 3
            show(13, "malformed JSON, unknown command and missing session rejected, server still responsive")

            with sqlite3.connect(database) as connection:
                rows = connection.execute(
                    "SELECT seat_no, state, price FROM Orders ORDER BY seat_no").fetchall()
                assert rows == [(1, "SOLD", 150), (2, "SOLD", 150), (4, "RESERVED", 150)]
                assert connection.execute("PRAGMA integrity_check").fetchone() == ("ok",)
            show(14, "SQLite contains exactly 3 correct order rows, integrity_check ok")

        with RunningServer():
            assert good(call("GET_ORDER", code=direct["Code"]))["order"] == direct
            show(15, "sold ticket retained after TCP server restart")

        print("TOTAL 15/15 PASS")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Usage: python test_tcp.py <server executable or dotnet> [server DLL]")
    execute(sys.argv[1:])

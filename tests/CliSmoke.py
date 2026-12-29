"""Optional integration check for an installed Codex CLI, using a loopback fixture and a blank profile."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import re
import shlex
import subprocess
import tempfile
from threading import Thread


class Fixture(BaseHTTPRequestHandler):
    requests = 0

    def log_message(self, *args):
        pass

    def do_POST(self):
        Fixture.requests += 1
        self.rfile.read(int(self.headers.get("Content-Length", 0)))
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.end_headers()
        msg = {"id":"msg_fixture", "type":"message", "role":"assistant", "status":"completed",
               "content":[{"type":"output_text", "text":'{"steps":[{"text":"Draft","minutes":25}]}',
                           "annotations":[]}]}
        events = [
            {"type":"response.created", "response":{"id":"resp_fake", "status":"in_progress"}},
            {"type":"response.output_item.done", "item":msg, "output_index":0},
            {"type":"response.completed", "response":{"id":"resp_fake", "status":"completed", "output":[msg]}}
        ]
        for event in events:
            self.wfile.write(("event: "+event["type"]+"\ndata: "+json.dumps(event)+"\n\n").encode())


def run():
    code = (Path(__file__).resolve().parents[1] / "AiPlanner.cs").read_text("utf-8")
    parts = code.split("private const string Arguments = ")[1].split(";")[0]
    flags = shlex.split("".join(re.findall('"([^"]*)"',parts)))
    schema = code.split('private const string Schema = @"')[1].split('";')[0].replace('""','"')
    exe = next((Path(os.environ["APPDATA"]) / "npm/node_modules/@openai/codex/node_modules").rglob("codex.exe"))
    with ThreadingHTTPServer(("127.0.0.1",0), Fixture) as server, tempfile.TemporaryDirectory(prefix="DaymarkTest-") as tmp:
        Thread(target=server.serve_forever,daemon=True).start()
        (Path(tmp) / "steps.json").write_text(schema)
        env = {k:v for k,v in os.environ.items() if k.upper() in
               ("PATH","WINDIR","SYSTEMROOT","TEMP","TMP","PATHEXT","COMSPEC")}
        for key in ["CODEX_HOME", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA"]:
            env[key] = tmp
        url = "http://127.0.0.1:%d/v1" % server.server_port
        env["OPENAI_BASE_URL"] = url
        cmd = [str(exe)] + flags[:-1] + [
            "-c",'model_provider="fixture"', "-c",'model="gpt-5.4"',
            "-c",'model_providers.fixture={name="Fixture",base_url="'+url+'",wire_api="responses",requires_openai_auth=false,stream_max_retries=0,request_max_retries=0}',
            "-"]
        try:
            result = subprocess.run(cmd, input=b"Give one step", env=env, cwd=tmp,
                                    timeout=38, capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW)
        except subprocess.TimeoutExpired as ex:
            print("Timed out, fixture calls", Fixture.requests)
            print((ex.stderr or b"").decode("utf8","replace")[-1200:])
            return 1
        finally:
            server.shutdown()
        print("Local fixture requests:", Fixture.requests, "CLI exit:",result.returncode)
        if result.returncode or not Fixture.requests or b'"minutes":25' not in result.stdout:
            print(result.stderr.decode("utf8","replace")[-1200:])
            return 1
        print("PASS installed CLI with synthetic output from loopback")
        return 0


if __name__ == "__main__":
    raise SystemExit(run())

"""Prueba HTTP contra una API real, PostgreSQL aislado y un doble de Supabase Auth."""

import argparse
import base64
import hashlib
import hmac
import json
import os
import socket
import subprocess
import tempfile
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen


STUDENT = "87f0eb96-5db5-4bba-853d-335ac4e0ee10"
TEACHER = "87f0eb96-5db5-4bba-853d-335ac4e0ee11"
UNKNOWN = "87f0eb96-5db5-4bba-853d-335ac4e0ee12"
SESSION = "57c79997-7eb2-43ba-8584-805e78a038fd"
TEMPORARY = "Temporal-demo-2026!"
REPLACEMENT = "Definitiva-demo-2026!"
KEY = "sb_publishable_verificacion"
SIGNING_KEY = b"exclusiva-de-esta-prueba"


def encode(value):
    return base64.urlsafe_b64encode(value).rstrip(b"=").decode()


def token(issuer, subject, method, authenticated_at):
    header = encode(b'{"alg":"HS256","typ":"JWT"}')
    claims = encode(json.dumps({
        "iss": issuer, "aud": "authenticated", "role": "authenticated",
        "sub": subject, "session_id": SESSION, "is_anonymous": False,
        "exp": int(time.time()) + 120,
        "amr": [{"method": method, "timestamp": authenticated_at}],
    }).encode())
    signed = f"{header}.{claims}"
    return f"{signed}.{encode(hmac.digest(SIGNING_KEY, signed.encode(), hashlib.sha256))}"


class Provider(BaseHTTPRequestHandler):
    password = TEMPORARY
    changes = 0

    def log_message(self, *_):
        pass

    def reply(self, status, value):
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.end_headers()
        self.wfile.write(json.dumps(value).encode())

    def claims(self):
        assert self.path == "/auth/v1/user"
        assert self.headers.get("apikey") == KEY
        raw = self.headers["Authorization"].removeprefix("Bearer ")
        header, payload, signature = raw.split(".")
        expected = encode(hmac.digest(SIGNING_KEY, f"{header}.{payload}".encode(), hashlib.sha256))
        if not hmac.compare_digest(signature, expected):
            return None
        return json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))

    def do_GET(self):
        claims = self.claims()
        self.reply(200, {"id": claims["sub"]}) if claims else self.reply(401, {})

    def do_PUT(self):
        claims = self.claims()
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if not claims or claims["sub"] != STUDENT or body["current_password"] != Provider.password:
            self.reply(400, {})
            return
        Provider.password = body["password"]
        Provider.changes += 1
        self.reply(200, {"id": STUDENT})


def call(url, route, bearer=None, data=None):
    headers = {} if bearer is None else {"Authorization": f"Bearer {bearer}"}
    if data is not None:
        headers["Content-Type"] = "application/json"
    request = Request(url + route, headers=headers, data=None if data is None else json.dumps(data).encode())
    try:
        response = urlopen(request, timeout=5)
    except HTTPError as error:
        response = error
    with response:
        body = response.read()
        return response.status, json.loads(body) if body and body.startswith(b"{") else None


def verify(url, issuer):
    now = int(time.time()) - 5
    old_password = token(issuer, STUDENT, "password", now)
    old_google = token(issuer, STUDENT, "oauth", now)
    teacher_google = token(issuer, TEACHER, "oauth", now)
    unknown_google = token(issuer, UNKNOWN, "oauth", now)
    forged = teacher_google.rsplit(".", maxsplit=1)[0] + ".invalid"
    assert call(url, "/api/v1/me")[0] == 401
    assert call(url, "/api/v1/me", forged)[0] == 401
    assert call(url, "/api/v1/me", unknown_google)[0] == 403
    assert call(url, "/api/v1/ofertas", teacher_google)[0] == 200
    for credential in (old_google, old_password):
        status, body = call(url, "/api/v1/me", credential)
        assert status == 200 and body["requiereCambioContrasena"] is True
        status, body = call(url, "/api/v1/mis-cursos", credential)
        assert status == 403 and body["codigo"] == "contrasena_temporal_pendiente"
    change = "/api/v1/acceso/primer-acceso/contrasena"
    payload = {"contrasenaActual": TEMPORARY, "contrasenaNueva": REPLACEMENT}
    assert call(url, change, old_google, payload)[0] == 403
    assert call(url, change, old_password, dict(payload, contrasenaActual="incorrecta"))[0] == 400
    assert call(url, "/api/v1/me", old_password)[1]["requiereCambioContrasena"] is True
    assert call(url, change, old_password, payload)[0] == 204
    assert Provider.changes == 1 and Provider.password == REPLACEMENT
    for credential in (old_google, old_password):
        assert call(url, "/api/v1/me", credential)[0] == 401
    while int(time.time()) <= now + 5:
        time.sleep(0.1)
    time.sleep(1.1)
    for method in ("password", "oauth"):
        fresh = token(issuer, STUDENT, method, int(time.time()))
        status, body = call(url, "/api/v1/me", fresh)
        assert status == 200 and body["requiereCambioContrasena"] is False
        assert call(url, "/api/v1/mis-cursos", fresh)[0] == 200
    print("Autorización HTTP, Google, correo, cambio inicial y renovación de sesión: correctos.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--dotnet", default="dotnet")
    parser.add_argument("--psql", default="psql")
    parser.add_argument("--dll", default="backend/EntornosLab.Api/bin/Release/net11.0/EntornosLab.Api.dll")
    args = parser.parse_args()
    if not os.environ.get("PGDATABASE", "").startswith("entornoslab_verificacion_"):
        raise ValueError("PGDATABASE debe señalar una base de verificación exclusiva con datos demo.")
    subprocess.run([args.psql, "-X", "-v", "ON_ERROR_STOP=1", "-c", f"""
        UPDATE seguridad.usuarios SET subject_sso = 'supabase:{STUDENT}', requiere_cambio_contrasena = true
        WHERE subject_sso = 'demo:alumno';
        UPDATE seguridad.usuarios SET subject_sso = 'supabase:{TEACHER}'
        WHERE subject_sso = 'demo:docente';
        """], check=True)
    with ThreadingHTTPServer(("127.0.0.1", 0), Provider) as provider, tempfile.TemporaryFile() as logs:
        threading.Thread(target=provider.serve_forever, daemon=True).start()
        auth = f"http://127.0.0.1:{provider.server_port}"
        with socket.socket() as port:
            port.bind(("127.0.0.1", 0))
            url = f"http://127.0.0.1:{port.getsockname()[1]}"
        env = dict(os.environ, SupabaseAuth__Url=auth, SupabaseAuth__PublishableKey=KEY,
                   ASPNETCORE_ENVIRONMENT="Development")
        app = subprocess.Popen([args.dotnet, args.dll, "--urls", url], env=env, stdout=logs, stderr=logs)
        try:
            for _ in range(30):
                try:
                    if call(url, "/salud/lista")[0] == 200:
                        break
                except URLError:
                    pass
                if app.poll() is not None:
                    raise RuntimeError("La API terminó antes de poder verificarla.")
                time.sleep(0.3)
            else:
                raise RuntimeError("La API no se conectó a PostgreSQL.")
            verify(url, auth + "/auth/v1")
        except Exception:
            logs.seek(0)
            print(logs.read().decode("utf-8", errors="replace"))
            raise
        finally:
            app.terminate()
            app.wait(timeout=10)
            provider.shutdown()


if __name__ == "__main__":
    main()

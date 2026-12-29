"""Run after dotnet build. Uses a temporary SQLite database and a loopback port."""

import csv
import io
import json
import re
import shutil
import ssl
import sqlite3
import zipfile
from contextlib import contextmanager, closing
from concurrent.futures import ThreadPoolExecutor
import os
import subprocess
import tempfile
import threading
import uuid
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import HTTPSHandler, ProxyHandler, Request, build_opener

ROOT = Path(__file__).resolve().parents[1]
DLL = ROOT / "bin" / os.environ.get("TEST_CONFIGURATION", "Debug") / "net10.0/KidsOrganizationAppApi.dll"
PASSWORD = uuid.uuid4().hex
KEY = None
requests_sent = 0
operations = set()
GUID = re.compile(r"[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}")


def record(method, path):
    global requests_sent
    requests_sent += 1
    operations.add((method, GUID.sub("{}", path.split("?")[0])))

http = build_opener(ProxyHandler({}))


def request(method, path, status=200, data=None, key=None):
    record(method, path)
    headers = {"Content-Type": "application/json"}
    if key is None:
        key = KEY
    if key:
        headers["Authorization"] = "Bearer " + key
    else:
        headers["X-Api-Key"] = PASSWORD
    body = json.dumps(data).encode() if data is not None else None
    req = Request(base + path, body, headers, method=method)
    try:
        response = http.open(req, timeout=10)
    except HTTPError as error:
        response = error
    with response:
        raw = response.read()
        assert response.status == status, (method, path, response.status, raw)
        assert response.headers["Cache-Control"] == "no-store"
        if status >= 400:
            assert response.headers.get_content_type() == "application/problem+json", raw
            assert json.loads(raw)["status"] == status
            assert b"stackTrace" not in raw and b"Exception" not in raw
        if status == 401 and path != "/api/auth/login":
            assert response.headers["WWW-Authenticate"] == "Bearer"
        result = json.loads(raw) if raw else None
        if status == 201:
            target = "/api/children" if path == "/api/families" else path
            assert response.headers["Location"] == base + target + "/" + result["id"]
        return result


def login(name="admin", password=PASSWORD, status=200):
    result = request("POST", "/api/auth/login", status, dict(login=name, password=password), key="")
    if status == 200:
        assert set(result) == {"accessToken", "expiresUtc", "user"}
        assert set(result["user"]) == {"id", "login", "role", "isEnabled"}
        return result["accessToken"]


def check():
    global KEY
    parents, children = "/api/parents", "/api/children"
    spec = request("GET", "/openapi/v1.json")
    paths = spec["paths"]
    schemas = spec["components"]["schemas"]
    assert "dateBirth" in schemas["ChildRequest"]["required"]
    assert "isEnabled" in schemas["UpdateAccountRequest"]["required"]
    assert schemas["CreateAccountRequest"]["properties"]["password"]["minLength"] == 15
    for route, mime in [("/api/export", "application/zip"), ("/api/documents/{id}/content", "application/pdf")]:
        content = paths[route]["get"]["responses"]["200"]["content"]
        assert content[mime]["schema"]["format"] == "binary"
    for path, methods in paths.items():
        for method, operation in methods.items():
            if path != "/api/auth/login":
                assert operation["security"] == [{"Bearer": []}], (path, method)
            else:
                assert not operation.get("security")
    expected = {(method.upper(), re.sub(r"{[^}]+}", "{}", path))
                for path, methods in paths.items() for method in methods}
    assert len(expected) == 43
    examples = (ROOT / "KidsOrganizationAppApi.http").read_text(encoding="utf-8")
    lines = re.findall(r"^(GET|POST|DELETE|PUT) {{host}}([^?\s]+)", examples, re.MULTILINE)
    assert {(verb, re.sub(r"{{[^}]+}}", "{}", path)) for verb, path in lines} == expected
    request("GET", parents, 401, key="")
    login(password="wrong", status=401)
    KEY = login()
    assert request("GET", "/api/auth/me")["role"] == "Admin"
    request("GET", parents, 401, key="invalid")
    for path, methods in paths.items():
        if path in ["/api/auth/login", "/api/auth/password"]:
            continue
        for method in methods:
            target = re.sub(r"{[^}]+}", str(uuid.uuid4()), path)
            request(method.upper(), target, 401, key="")
    operations.clear()
    check_accounts(paths)
    person = dict(name=" Anna ", surname="Test", dateBirth="1980-05-01",
                  mobileNumber="70000000000", livingPlace="Test", membershipStatus=1)
    for invalid in [dict(dateBirth="2024-01-01"), dict(mobileNumber="bad"),
                    dict(membershipStatus=3), dict(name=" "), dict(email="a b@test"),
                    dict(email="x@@y"), dict(dateBirth="0001-01-01"), dict(surname="x" * 101),
                    dict(livingPlace=None), dict(isAdmin=True)]:
        request("POST", parents, 400, person | invalid)
    first = request("POST", parents, 201, person)["id"]
    second = request("POST", parents, 201, person | dict(name="Bob"))["id"]
    parent = parents + "/" + first
    assert request("GET", parent)["name"] == "Anna"
    assert request("GET", parents + "?name=Anna&surname=Test&membershipStatus=1") == [request("GET", parent)]
    assert request("GET", parents + "?membershipStatus=0") == []
    request("GET", parents + "?membershipStatus=14", 400)
    request("GET", parents + "?name=" + "a" * 101, 400)
    assert len(request("GET", parents + "?offset=1&limit=1")) == 1
    request("GET", parents + "?limit=101", 400)
    request("PUT", parent, 204, person | dict(name="Alice"))
    assert request("GET", parent)["name"] == "Alice"
    kid = person | dict(dateBirth="2017-05-01", parentIds=[first])
    missing = str(uuid.uuid4())
    request("POST", children, 400, kid | dict(parentIds=None))
    request("POST", children, 400, kid | dict(documentIds=[missing]))
    request("POST", children, 404, kid | dict(parentIds=[missing]))
    request("POST", children, 400, kid | dict(dateBirth="2999-01-01"))
    request("POST", children, 400, kid | dict(parentIds=[first, first]))
    request("POST", children, 400, kid | dict(parentIds=[first, second, missing]))
    request("POST", children, 400, kid | dict(parentIds=[str(uuid.UUID(int=0))]))
    request("POST", children, 400, kid | dict(dateBirth="1980-05-01"))
    assert request("GET", children) == []
    child = children + "/" + request("POST", children, 201, kid)["id"]
    assert request("GET", children)[0]["membershipStatus"] == 1
    assert request("GET", children + "?name=Anna&surname=Test")[0]["parentIds"] == [first]
    request("PUT", child, 204, kid | dict(dateBirth="2000-01-01"))
    request("PUT", parent, 400, person | dict(dateBirth="2001-01-01"))
    assert request("GET", parent)["name"] == "Alice"
    request("PUT", child, 400, kid | dict(dateBirth="1979-01-01"))
    assert request("GET", child)["dateBirth"].startswith("2000-01-01")
    request("PUT", child, 404, kid | dict(parentIds=[missing]))
    assert request("GET", child)["parentIds"] == [first]
    request("PUT", child, 204, kid | dict(parentIds=[first, second]))
    assert set(request("GET", child)["parentIds"]) == {first, second}
    request("PUT", child, 204, kid | dict(parentIds=[second], membershipStatus=0))
    updated = request("GET", child)
    assert updated["parentIds"] == [second] and updated["membershipStatus"] == 0
    request("DELETE", parents + "/" + second, 204)
    assert request("GET", child)["parentIds"] == []
    check_family(person, kid, first, child)
    check_parallel_links(person, kid, first)
    check_events_and_documents(child, parent)
    for path, data in [(child, kid), (parent, person)]:
        request("DELETE", path, 204)
        request("GET", path, 404)
        request("PUT", path, 404, data)
        request("DELETE", path, 404)

    assert expected <= operations, expected - operations


def check_accounts(paths):
    users = "/api/users"
    me = request("GET", "/api/auth/me")
    own = users + "/" + me["id"]
    request("PUT", own, 409, dict(role="Viewer", isEnabled=False))
    request("PUT", own + "/password", 409, dict(newPassword=PASSWORD))
    create = dict(login="Reader", password=PASSWORD, role="Viewer")
    for invalid in [dict(login="!"), dict(role="Owner"), dict(password="short"), dict(isEnabled=False)]:
        request("POST", users, 400, create | invalid)
    reader = request("POST", users, 201, create)
    path = users + "/" + reader["id"]
    request("POST", users, 409, create | dict(login="READER"))
    assert request("GET", path) == reader
    assert request("GET", users + "?limit=1") == [me]
    assert set(reader) == {"id", "login", "role", "isEnabled"}
    viewer = login("reader")
    editor_data = request("POST", users, 201, create | dict(login="writer", role="Editor"))
    editor = login("writer")
    for template, methods in paths.items():
        if template.startswith("/api/auth"):
            continue
        target = re.sub(r"{[^}]+}", str(uuid.uuid4()), template)
        for method in methods:
            admin_only = template.startswith(("/api/users", "/api/export"))
            if method == "delete":
                admin_only = not template.startswith("/api/children/{id}/parents/")
            if template == "/api/documents/{id}/content" and method == "put":
                admin_only = True
            if admin_only:
                request(method.upper(), target, 403, key=editor)
            if admin_only or method != "get" or "/documents" in template:
                request(method.upper(), target, 403, key=viewer)
    assert request("GET", "/api/children", key=viewer) == []
    event = dict(name="Test", date="2027-01-15T10:00:00+04:00")
    created = request("POST", "/api/events", 201, event, editor)
    target = "/api/events/" + created["id"]
    assert request("GET", target, key=viewer)["date"] == "2027-01-15T06:00:00Z"
    assert request("GET", "/api/events?from=2027-01-15T06:00:00Z&to=2027-01-15T07:00:00Z") == [created]
    assert request("GET", "/api/events?to=2027-01-15T06:00:00Z") == []
    request("GET", "/api/events?from=2027-01-16&to=2027-01-15", 400)
    request("DELETE", target, 204)
    request("PUT", path, 204, dict(role="Editor", isEnabled=False))
    request("GET", "/api/auth/me", 401, key=viewer)
    login("reader", status=401)
    request("PUT", path, 204, dict(role="Editor", isEnabled=True))
    viewer = login("reader")
    assert request("GET", "/api/auth/me", key=viewer)["role"] == "Editor"
    new = uuid.uuid4().hex
    request("PUT", path + "/password", 204, dict(newPassword=new))
    request("GET", "/api/auth/me", 401, key=viewer)
    login("reader", status=401)
    user = login("reader", new)
    change = dict(currentPassword=new, newPassword=PASSWORD)
    request("PUT", "/api/auth/password", 400, change | dict(currentPassword="wrong"), user)
    request("PUT", "/api/auth/password", 204, change, user)
    request("GET", "/api/auth/me", 401, key=user)
    user = login("reader")
    request("POST", "/api/auth/logout", 204, key=user)
    request("GET", "/api/auth/me", 401, key=user)
    assert request("GET", users + "/" + editor_data["id"])["isEnabled"]


def check_parallel_links(person, kid, first):
    extras = [request("POST", "/api/parents", 201, person | dict(name=n))["id"] for n in ["Jane", "Jack"]]
    child = "/api/children/" + request("POST", "/api/children", 201, kid)["id"]
    def link(uid):
        req = Request(base + child + "/parents/" + uid, method="PUT",
                      headers={"Authorization": "Bearer " + KEY})
        try:
            with http.open(req, timeout=15) as result:
                return result.status
        except HTTPError as error:
            error.close()
            return error.code
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(link, extras))
    assert sorted(results) in ([204, 400], [204, 409]), results
    ids = request("GET", child)["parentIds"]
    assert len(ids) == 2 and first in ids
    request("PUT", child, 204, kid | dict(parentIds=extras))
    assert set(request("GET", child)["parentIds"]) == set(extras)
    request("DELETE", child, 204)
    for uid in extras:
        request("DELETE", "/api/parents/" + uid, 204)


def check_family(person, kid, first, sibling):
    family = dict(child=kid | dict(parentIds=[]), parents=[person])
    request("POST", "/api/families", 400, family | dict(parents=[person, dict(person, dateBirth="2999-01-01")]))
    request("POST", "/api/families", 400, family | dict(parents=[None]))
    request("POST", "/api/families", 400, family | dict(parents=[]))
    request("POST", "/api/families", 400, family | dict(child=kid))
    assert len(request("GET", "/api/children")) == 1
    assert len(request("GET", "/api/parents")) == 1
    result = request("POST", "/api/families", 201, family)
    child = "/api/children/" + result["id"]
    parent = "/api/parents/" + result["parentIds"][0]
    assert request("GET", parent + "/children")[0]["id"] == result["id"]
    link = child + "/parents/" + first
    request("PUT", link, 204)
    request("PUT", link, 204)
    assert len(request("GET", child + "/parents")) == 2
    request("DELETE", link, 204)
    request("DELETE", link, 404)
    assert len(request("GET", child + "/parents")) == 1
    request("PUT", link, 204)
    request("PUT", sibling + "/parents/" + first, 204)
    path = "/api/families/" + result["id"]
    doc = upload(parent + "/documents", b"%PDF-1.4")
    request("DELETE", path, 204)
    request("DELETE", path, 404)
    request("GET", child, 404)
    request("GET", parent, 404)
    request("GET", doc + "/content", 404)
    assert request("GET", sibling)["parentIds"] == [first]


def upload(path, content, status=201, kind=1):
    method = "PUT" if path.endswith("/content") else "POST"
    record(method, path)
    boundary = uuid.uuid4().hex
    fields = f'--{boundary}\r\nContent-Disposition: form-data; name="type"\r\n\r\n{kind}\r\n'
    data = (fields if method == "POST" else "").encode() + (
        f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="sample.pdf"\r\n'
        'Content-Type: application/pdf\r\n\r\n'
    ).encode() + content + f'\r\n--{boundary}--\r\n'.encode()
    headers = {"Content-Type": "multipart/form-data; boundary=" + boundary, "Authorization": "Bearer " + KEY}
    try:
        response = http.open(Request(base + path, data, headers, method=method), timeout=20)
    except HTTPError as error:
        response = error
    with response:
        raw = response.read()
        assert response.status == status, (path, response.status, raw)
        if status == 201:
            metadata = json.loads(raw)
            assert set(metadata) == {"id", "type"}
            target = "/api/documents/" + metadata["id"]
            assert response.headers["Location"] == base + target
            return target


def check_events_and_documents(child, parent):
    event = dict(name="Meeting", date="2027-01-15T10:00:00")
    events = "/api/events"
    request("POST", events, 400, dict(event, name=" "))
    target = events + "/" + request("POST", events, 201, event)["id"]
    request("PUT", target, 204, dict(event, name="Updated"))
    assert request("GET", target)["name"] == "Updated"
    assert request("GET", events + "?limit=1")[0]["name"] == "Updated"
    data = b"%PDF-1.4\n%%EOF"
    upload(child + "/documents", b"invalid", 400)
    upload(child + "/documents", b"", 400)
    upload(child + "/documents", b"%PDF-" + b"0" * (10 * 1024 * 1024), 400)
    upload("/api/documents/" + str(uuid.uuid4()) + "/content", data, 404)
    upload(child + "/documents", data, 400, kind=0)
    upload(events + "/" + str(uuid.uuid4()) + "/documents", data, 404)
    for owner in [child, parent, target]:
        path = owner + "/documents"
        assert request("GET", path) == []
        document = upload(path, data)
        assert request("GET", path) == [request("GET", document)]
        request("PUT", document, 204, dict(type=4))
        assert request("GET", document)["type"] == 4
        upload(document + "/content", b"invalid", 400)
        record("GET", document + "/content")
        download = Request(base + document + "/content", headers={"Authorization": "Bearer " + KEY})
        with http.open(download, timeout=10) as response:
            assert response.read() == data
            assert response.headers["Content-Type"] == "application/pdf"
        image = b"\x89PNG\r\n\x1a\n" + uuid.uuid4().bytes
        upload(document + "/content", image, 204)
        record("GET", document + "/content")
        with http.open(download, timeout=10) as response:
            assert response.headers["Content-Type"] == "image/png"
            assert response.headers["X-Content-Type-Options"] == "nosniff"
            assert response.read() == image
        request("DELETE", document, 204)
        request("GET", document + "/content", 404)
        assert request("GET", path) == []
    document = upload(target + "/documents", data)
    metadata = request("GET", document)
    assert request("GET", "/api/documents?ids=" + metadata["id"] + "&type=1") == [metadata]
    assert request("GET", "/api/documents?type=2") == []
    request("GET", "/api/documents?type=10", 400)
    request("PUT", target, 204, dict(event, name='=42;"sample"'))
    check_export(document, data)
    request("DELETE", target, 204)
    request("GET", target, 404)
    request("GET", document, 404)
    request("GET", document + "/content", 404)


def check_export(document, content):
    record("GET", "/api/export")
    download = Request(base + "/api/export", headers={"Authorization": "Bearer " + KEY})
    with http.open(download, timeout=15) as result:
        assert result.headers.get_content_type() == "application/zip"
        assert result.headers["Cache-Control"] == "no-store"
        body = result.read()
    with zipfile.ZipFile(io.BytesIO(body)) as archive:
        target = "documents/" + document.rsplit("/", 1)[-1] + ".pdf"
        assert set(archive.namelist()) == {"participants.csv", "events.csv", "documents.csv", target}
        assert archive.read(target) == content
        for name in archive.namelist():
            assert PASSWORD.encode() not in archive.read(name)
            assert KEY.encode() not in archive.read(name)
        rows = list(csv.reader(io.StringIO(archive.read("events.csv").decode("utf-8-sig")), delimiter=";"))
        assert rows[1][1] == "'=42;\"sample\""
        assert target in archive.read("documents.csv").decode("utf-8-sig")


@contextmanager
def serve(folder, environment="Development", password=PASSWORD, tls=False):
    global base
    env = dict(os.environ, ASPNETCORE_ENVIRONMENT=environment,
               Logging__LogLevel__Default="Warning", DOTNET_ENVIRONMENT=environment,
               ApiKey=PASSWORD, Bootstrap__Password=password,
               DataProtection__Directory=f"{folder}/keys",
               ConnectionStrings__Default=f"Data Source={folder}/test.db")
    env["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information"
    protocol = "https" if tls else "http"
    if tls:
        env["Kestrel__Certificates__Default__Path"] = str(Path(folder) / "test.pem")
        env["Kestrel__Certificates__Default__KeyPath"] = str(Path(folder) / "test.key")
    with subprocess.Popen(
        ["dotnet", str(DLL), "--urls", protocol + "://127.0.0.1:0"],
        cwd=ROOT, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
        text=True, errors="replace"
    ) as server:
        timeout = threading.Timer(120, server.kill)
        timeout.start()
        output = []
        try:
            for line in server.stdout:
                output.append(line)
                if "Now listening on:" in line:
                    base = line.split("Now listening on:")[-1].strip()
                    break
            else:
                raise RuntimeError("API did not start")
            reader = threading.Thread(target=lambda: output.extend(server.stdout), daemon=True)
            reader.start()
            yield
            assert not any("KeyRingProvider[" in line or "Unhandled exception" in line for line in output)
            assert PASSWORD not in "".join(output) and KEY not in "".join(output)
        except Exception:
            print("".join(output[-60:]))
            raise
        finally:
            timeout.cancel()
            server.terminate()


def check_persistence(folder):
    global KEY
    path = Path(folder) / "test.db"
    with closing(sqlite3.connect(path)) as db:
        assert db.execute("PRAGMA foreign_key_check").fetchall() == []
        assert db.execute("SELECT COUNT(*) FROM DocumentContents").fetchone()[0] == 0
        password, session = db.execute("SELECT PasswordHash, SessionHash FROM Users WHERE Login='admin'").fetchone()
        assert password and PASSWORD not in password and session and KEY != session
        db.execute("UPDATE Users SET ExpiresUtc='2000-01-01 00:00:00'")
        db.commit()
    with serve(folder, password=""):
        request("GET", "/api/auth/me", 401)
        old = login()
        KEY = login()
        request("GET", "/api/auth/me", 401, key=old)
        assert len(request("GET", "/api/users")) == 3
        for _ in range(10):
            request("POST", "/api/auth/login", 400, {})
        request("POST", "/api/auth/login", 429, {})
        event = request("POST", "/api/events", 201, dict(name="Legacy", date="2027-01-15T10:00:00Z"))
        owner = "/api/events/" + event["id"] + "/documents"
        with closing(sqlite3.connect(path)) as db:
            db.execute("CREATE TRIGGER RejectFile BEFORE INSERT ON DocumentContents "
                       "BEGIN SELECT RAISE(ABORT, 'test failure'); END")
            db.commit()
            upload(owner, b"%PDF-1.4", 409)
            assert request("GET", owner) == []
            assert db.execute("SELECT COUNT(*) FROM Documents").fetchone()[0] == 0
            db.execute("DROP TRIGGER RejectFile")
            db.commit()
        document = upload(owner, b"%PDF-1.4")

    # Simulate the original schema on the disposable database only.
    with closing(sqlite3.connect(path)) as db:
        db.execute("DROP TABLE DocumentContents")
        db.execute("DROP TABLE Users")
        db.execute("DROP TRIGGER LimitParents")
        db.commit()
    with serve(folder):
        KEY = login()
        assert request("GET", "/api/events/" + event["id"])["name"] == "Legacy"
        request("GET", document)
        request("GET", document + "/content", 404)
        upload(document + "/content", b"\xff\xd8\xffimage", 204)
        record("GET", document + "/content")
        with http.open(Request(base + document + "/content", headers={"Authorization": "Bearer " + KEY})) as response:
            assert response.headers.get_content_type() == "image/jpeg"
        request("DELETE", document, 204)
        assert len(request("GET", "/api/users")) == 1
    with serve(folder, environment="Production", password=""):
        request("GET", "/api/children", 400)
        request("GET", "/openapi/v1.json", 400)


def check_https(folder):
    global KEY, http
    openssl = shutil.which("openssl")
    if not openssl and Path("C:/Program Files/Git/mingw64/bin/openssl.exe").exists():
        openssl = "C:/Program Files/Git/mingw64/bin/openssl.exe"
    if not openssl:
        print("Skipped HTTPS checks: OpenSSL is unavailable")
        return
    (Path(folder) / "openssl.cnf").write_text("[req]\ndistinguished_name=dn\n[dn]\n", encoding="ascii")
    subprocess.run([openssl, "req", "-config", "openssl.cnf", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "1",
                    "-subj", "/CN=127.0.0.1", "-addext", "subjectAltName=IP:127.0.0.1",
                    "-addext", "basicConstraints=critical,CA:FALSE",
                    "-keyout", "test.key", "-out", "test.pem"], cwd=folder, check=True,
                   stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    context = ssl.create_default_context(cafile=str(Path(folder) / "test.pem"))
    http = build_opener(ProxyHandler({}), HTTPSHandler(context=context))
    with serve(folder, environment="Production", password="", tls=True):
        request("GET", "/api/children", 401, key="")
        KEY = login()
        request("GET", "/api/children")
        request("GET", "/openapi/v1.json", 404)
        request("POST", "/api/auth/logout", 204)
        print("Production HTTPS passed")


if __name__ == "__main__":
    if not __debug__:
        raise RuntimeError("Python assertions must be enabled")
    with tempfile.TemporaryDirectory() as folder:
        with serve(folder):
            check()
        check_persistence(folder)
        check_https(folder)
        print(f"Passed {requests_sent} HTTP checks across 43 API operations, including file transfers")

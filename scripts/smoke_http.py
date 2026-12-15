"""HTTP smoke checks for the ephemeral CI database; no production credentials."""
import http.cookiejar
import sys
import urllib.error
import urllib.parse
import urllib.request
from html.parser import HTMLParser


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class TokenParser(HTMLParser):
    token = None

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "input" and attrs.get("name") == "__RequestVerificationToken":
            self.token = attrs.get("value")


base = sys.argv[1]


def browser():
    return urllib.request.build_opener(
        urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()), NoRedirect()
    )


def request(client, path, data=None):
    body = None if data is None else urllib.parse.urlencode(data).encode()
    try:
        with client.open(base + path, data=body, timeout=15) as response:
            return response.status, response.read().decode()
    except urllib.error.HTTPError as error:
        return error.code, error.read().decode()


def expect(client, path, status, data=None):
    actual, body = request(client, path, data)
    assert actual == status, f"{path}: expected {status}, got {actual}"
    return body


def token(client, path):
    parser = TokenParser()
    parser.feed(expect(client, path, 200))
    assert parser.token, f"No antiforgery token on {path}"
    return parser.token


def post(client, path, expected_status, form_path, **data):
    data["__RequestVerificationToken"] = token(client, form_path)
    return expect(client, path, expected_status, data)


def register_and_login(client, email):
    password = "CI-only-Test-Password-123!"
    post(client, "/User/Register", 302, "/User/Register",
         username="CI User", email=email, password_hash=password)
    post(client, "/User/Login", 302, "/User/Login",
         email=email, password_hash=password)


anonymous = browser()
expect(anonymous, "/Admin/GetStatusStats", 403)
expect(anonymous, "/User/AddCase", 400, {"title": "CSRF check"})
post(anonymous, "/User/AddCase", 403, "/User/Login",
     title="Anonymous case", description="Must be rejected")

owner = browser()
register_and_login(owner, "smoke@example.invalid")
post(owner, "/User/AddCase", 302, "/User/AddCase",
     title="CI smoke case", description="Automated PostgreSQL test")
assert "CI smoke case" in expect(owner, "/User/Index", 200)
assert "CI smoke case" in expect(owner, "/User/CaseDetails/1", 200)
expect(owner, "/Admin/GetStatusStats", 403)
post(owner, "/Admin/ChangeStatus", 403, "/User/Index", caseId=1, status="Closed")
post(owner, "/Investigator/AddComment", 403, "/User/Index", caseId=1, comment="Denied")
expect(owner, "/User/AddCase", 400, {"title": "Missing CSRF token"})

other = browser()
register_and_login(other, "other@example.invalid")
expect(other, "/User/CaseDetails/1", 404)
post(other, "/User/UploadDocument", 404, "/User/Index", caseId=1)

print("HTTP smoke and access-control checks passed.")

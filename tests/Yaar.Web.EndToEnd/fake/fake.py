"""Fake Azure DevOps Server and fake model endpoint for the end-to-end tests of YAAR Web (change add-web-review).

Synthetic data only, the same as the tests of the application layer (ReviewFixture): one pull request 42 "Add order
worker" whose code swallows an exception, and a model that finds it. The code repository is a bare git repository the
CI job creates and mounts into the YAAR container at /e2e; SOURCE_COMMIT and TARGET_COMMIT name its two commits.
Posted comments are kept and listed at GET /fake/comments; they come back as threads, can be answered and closed
(change add-shared-triage: a changed decision withdraws its comment). GET /repos/trosinde/yaar/releases answers as the
GitHub REST API for the update notice. Pull request 40 is completed, five days ago, with review threads of two invented
reviewers for rule discovery (change add-comment-analysis); the model answers the prompts of the analysis with fixed JSON.
"""

import json
import os
import re
from datetime import datetime, timedelta, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

SOURCE = os.environ.get("SOURCE_COMMIT", "")
TARGET = os.environ.get("TARGET_COMMIT", "")
CLONE = os.environ.get("CLONE_URL", "file:///e2e/code.git")
COMMENTS = []
# Fake releases of GitHub for the update notice (change add-web-update-notice): a draft and a release without YAAR Web are
# skipped, 0.1.0-rc14 is offered to the test image (version 0.0.0-dev, a prerelease).
RELEASES = [
    {"tag_name": "v9.0.0", "draft": True, "published_at": None, "html_url": "https://github.com/trosinde/yaar/releases",
     "assets": [{"name": "yaar-web-9.0.0-compose.yml"}]},
    {"tag_name": "v8.0.0", "draft": False, "published_at": "2026-12-21T08:00:00Z",
     "html_url": "https://github.com/trosinde/yaar/releases", "assets": [{"name": "SHA256SUMS.txt"}]},
    {"tag_name": "v0.1.0-rc14", "draft": False, "published_at": "2026-12-21T08:00:00Z",
     "html_url": "https://github.com/trosinde/yaar/releases/tag/v0.1.0-rc14",
     "assets": [{"name": "yaar-web-0.1.0-rc14-compose.yml"}, {"name": "SHA256SUMS.txt"}]},
]


def pull_request(number):
    return {
        "pullRequestId": number,
        "title": "Add order worker",
        "createdBy": {"displayName": "Demo Author"},
        "sourceRefName": "refs/heads/feature",
        "targetRefName": "refs/heads/main",
        "lastMergeSourceCommit": {"commitId": SOURCE},
        "lastMergeTargetCommit": {"commitId": TARGET},
        "creationDate": "2026-12-17T08:00:00Z",
        "status": "active",
        "repository": {"remoteUrl": CLONE},
    }


def completed_pull_request(number):
    pr = pull_request(number)
    pr["status"] = "completed"
    pr["title"] = "Queue cleanup"
    pr["closedDate"] = (datetime.now(timezone.utc) - timedelta(days=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
    return pr


# Review threads of pull request 40 for rule discovery: two invented reviewers, German and English.
DISCOVERY_THREADS = [
    {"id": 11, "status": "fixed", "threadContext": {"filePath": "/src/Demo/OrderWorker.cs", "rightFileStart": {"line": 11}},
     "comments": [{"id": 1, "content": "The catch block swallows the exception; log it at least.", "commentType": "text",
                   "publishedDate": "2026-12-09T08:00:00Z", "author": {"displayName": "Zoe Reviewer", "uniqueName": "zoe@example.local"}}]},
    {"id": 12, "status": "fixed",
     "comments": [{"id": 1, "content": "Bitte keine leeren catch-Blöcke, mindestens loggen.", "commentType": "text",
                   "publishedDate": "2026-12-09T09:00:00Z", "author": {"displayName": "Ben Reviewer", "uniqueName": "ben@example.local"}}]},
]


def analysis_answer(system, user):
    """The answers of the rule discovery without OpenCode: read, group, write a draft, write a case."""
    indexes = [int(n) for n in re.findall(r"^\[(\d+)\]", user, re.MULTILINE)]
    if system.startswith("You read review comments"):
        return {"comments": [{"index": i, "kind": "problem", "problem": "A caught exception is not logged.",
                              "category": "code", "level": "L2", "rule": None} for i in indexes]}
    if system.startswith("You get problems"):
        return {"candidates": [{"title": "Log caught exceptions", "problem": "A caught exception must be logged.", "comments": indexes}]}
    if system.startswith("You write a code review rule"):
        return {
            "title": "Log caught exceptions",
            "objective": "A caught exception must be logged. Otherwise failures stay invisible.",
            "instructions": ["Check every added catch block."],
            "pass": ["Every catch block logs or rethrows the exception."],
            "fail": ["A catch block neither logs nor rethrows."],
            "doNotFlag": ["Cancellation during shutdown."],
            "appliesTo": ["**/*.cs"],
            "level": "L2",
            "severity": "major",
            "bad": {"file": "src/Example/Job.cs", "line": 7,
                    "code": "namespace Example;\n\npublic sealed class Job\n{\n    public void Run(System.Action work)\n    {\n        try { work(); } catch (System.InvalidOperationException) { }\n    }\n}\n"},
            "good": {"file": "src/Example/Job.cs",
                     "code": "namespace Example;\n\npublic sealed class Job(Log log)\n{\n    public void Run(System.Action work)\n    {\n        try { work(); } catch (System.InvalidOperationException ex) { log.Error(ex); }\n    }\n}\n"},
        }
    if system.startswith("You improve a code review rule"):
        return {"diagnosis": "too-broad", "overlap": None, "evidence": "good case: a finding on a generated name",
                "summary": "The rule also flags names that a tool generated.", "instructions": None, "fail": None,
                "doNotFlag": ["Names generated by tools."],
                "case": {"name": "generated name", "expect": "clean", "file": "src/Example/Generated.cs", "line": None,
                         "code": "// <auto-generated />\nclass g_Model { }\n"}}
    if system.startswith("You group findings of a code review"):
        return {"groups": []}
    if system.startswith("You write a test case"):
        return {"bad": {"file": "src/Example/Task.cs", "line": 3, "code": "class Task\n{\n    void Run() { try { } catch { } }\n}\n"}}
    return None


def thread(number, posted):
    """A posted comment as Azure DevOps lists it: the first comment by the token's user, its place and status."""
    first = (posted.get("comments") or [{}])[0]
    return {
        "id": number,
        "status": posted.get("status", "active"),
        "threadContext": posted.get("threadContext"),
        "comments": [{"id": 1, "content": first.get("content", ""), "commentType": "text",
                      "publishedDate": "2026-12-20T08:00:00Z", "author": {"displayName": "YAAR Bot"}}],
    }


def model_answer(body):
    messages = body.get("messages", [])
    system = messages[0]["content"] if len(messages) > 1 else ""
    user = messages[1]["content"] if len(messages) > 1 else ""
    if isinstance(user, list):
        user = " ".join(part.get("text", "") for part in user if isinstance(part, dict))
    analysis = analysis_answer(system if isinstance(system, str) else "", user)
    if analysis is not None:
        content = json.dumps(analysis)
    elif "// ignored" in user:
        content = json.dumps({"findings": [{
            "file": "src/Demo/OrderWorker.cs",
            "line": 11,
            "code": "catch (InvalidOperationException)",
            "message": "Exception is swallowed.",
            "fix": "Log the InvalidOperationException.",
        }]})
    else:
        content = json.dumps({"findings": []})
    return {
        "choices": [{"message": {"role": "assistant", "content": content}}],
        "usage": {"prompt_tokens": 1000, "completion_tokens": 100},
    }


class Handler(BaseHTTPRequestHandler):
    # Connections stay open like those of a real server. With the default HTTP/1.0 the server closes after every answer, and a
    # request sent into that moment is lost: one change of a decision in five failed.
    protocol_version = "HTTP/1.1"
    disable_nagle_algorithm = True

    def _json(self, status, payload):
        data = json.dumps(payload).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _body(self):
        length = int(self.headers.get("Content-Length") or 0)
        raw = self.rfile.read(length) if length else b"{}"
        try:
            return json.loads(raw or b"{}")
        except json.JSONDecodeError:
            return {}

    def do_GET(self):
        path = self.path.split("?")[0]
        query = self.path.partition("?")[2]
        if path == "/health":
            return self._json(200, {"ok": True})
        if path == "/repos/trosinde/yaar/releases":
            return self._json(200, RELEASES)
        if path == "/fake/comments":
            return self._json(200, {"value": COMMENTS})
        if path.startswith("/v1/models") or path.endswith("/models"):
            return self._json(200, {"data": [{"id": m} for m in ("model-a", "model-b", "gpt-4.1-mini", "gpt-4.1")]})
        if path.endswith("/threads"):
            if "/pullRequests/40/" in path or "/pullrequests/40/" in path:
                return self._json(200, {"value": DISCOVERY_THREADS})
            return self._json(200, {"value": [thread(i + 1, c) for i, c in enumerate(COMMENTS)]})
        if path.lower().endswith("/pullrequests"):
            if "status=completed" in query:
                return self._json(200, {"value": [completed_pull_request(40)]})
            return self._json(200, {"value": [pull_request(42)]})
        if "/pullrequests/" in path.lower():
            number = int([p for p in path.split("/") if p.isdigit()][-1])
            return self._json(200, completed_pull_request(number) if number == 40 else pull_request(number))
        if "/refs" in path:
            return self._json(200, {"value": [{"name": "refs/heads/main"}, {"name": "refs/heads/feature"}]})
        return self._json(200, {"defaultBranch": "refs/heads/main", "remoteUrl": CLONE})

    def do_POST(self):
        path = self.path.split("?")[0]
        body = self._body()
        if path.endswith("/chat/completions") or path.startswith("/v1"):
            return self._json(200, model_answer(body))
        if path.endswith("/threads"):
            COMMENTS.append(body)
            return self._json(200, {"id": len(COMMENTS)})
        if "/threads/" in path and path.endswith("/comments"):
            number = int(path.split("/threads/")[1].split("/")[0])
            COMMENTS[number - 1].setdefault("replies", []).append(body.get("content", ""))
            return self._json(200, {"id": 2})
        return self._json(200, {})

    def do_PATCH(self):
        path = self.path.split("?")[0]
        body = self._body()
        if "/threads/" in path:
            number = int(path.split("/threads/")[1].split("/")[0])
            COMMENTS[number - 1]["status"] = body.get("status", "active")
            return self._json(200, {"id": number})
        return self._json(200, {})

    def log_message(self, fmt, *args):
        print("fake:", self.command, self.path, flush=True)


if __name__ == "__main__":
    ThreadingHTTPServer(("0.0.0.0", 8080), Handler).serve_forever()

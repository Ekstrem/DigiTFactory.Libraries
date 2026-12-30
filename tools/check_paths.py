#!/usr/bin/env python3
# КОПИЯ из LoopMaker/check_paths.py (источник правды там; правка — в обоих местах).
"""Guard: роль пишет только в свои папки (по loop.config.json).

Роль определяется по префиксу коммита:
    be:   fe:   do:   te:   ar:   tl:   po:
    chat(te):   docs(do):   fix(9-tests):   feat(be):   ...

Коммиты без узнаваемого префикса (руками, из IDE, «README: ...») не проверяются —
считаются человеческими. Забор ловит агентские коммиты, ваши не блокирует.

    python tools/check_paths.py                      # последний коммит
    python tools/check_paths.py --range HEAD~20..HEAD
    python tools/check_paths.py --range A..B --report-only
    python tools/check_paths.py --zones              # карта зон
    python tools/check_paths.py --zones --strict     # только ядро
    python tools/check_paths.py --tooling --range A..B  # только tooling-lint
    python tools/check_paths.py --tooling-selftest

Выход 1 — найдены вылеты за зону (в CI это красный job).
"""
import argparse
import json
import os
import re
import subprocess
import sys

CONFIG = "loop.config.json"

# feat(be): ...   chat(te): ...   fix(9-tests): ...   be:
CONV = re.compile(r"^([a-zA-Z][\w-]*)(?:\(([^)]+)\))?!?:\s")
SCRIPT_EXTENSIONS = {
    ".py", ".ps1", ".sh", ".mjs", ".js", ".bat", ".cmd", ".rb", ".pl",
}
TOOLING_DECL_FIELDS = (
    "Новый инструмент",
    "Проверено в реестре",
    "Почему не существующий",
    "Тип",
)


def repo_root():
    try:
        out = subprocess.run(["git", "rev-parse", "--show-toplevel"], capture_output=True)
        if out.returncode == 0:
            return out.stdout.decode("utf-8", "ignore").strip()
    except Exception:
        pass
    return os.getcwd()


def load_config(path=None):
    path = path or os.path.join(repo_root(), CONFIG)
    if not os.path.exists(path):
        sys.exit("guard: нет %s — это карта зон ролей (см. AGENTS.md §8)" % CONFIG)
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def title(cfg, role):
    return cfg.get("role_titles", {}).get(role, role.upper())


def zones_for(cfg, role, strict=False):
    shared = cfg.get("shared", [])
    if role == cfg.get("coordinator", "tl"):
        return list(cfg.get("coordinator_zone", [])) + shared
    zone = (cfg.get("zones") or {}).get(role)
    if zone is None:
        return None
    allowed = list(zone.get("core", []))
    if not strict:
        allowed += zone.get("service", [])
    return allowed + shared


def detect_role(cfg, subject):
    aliases = cfg.get("aliases", {})
    m = CONV.match(subject)
    if m:
        typ, scope = m.group(1).lower(), (m.group(2) or "").lower()
        if scope and scope in aliases:
            return aliases[scope]
        return aliases.get(typ)
    return None


def matches(path, patterns):
    """`dir/*` — поддерево, иначе точное имя файла. AGENTS.md разрешён везде."""
    if path.rsplit("/", 1)[-1] == "AGENTS.md":
        return True
    for p in patterns:
        if p.endswith("/*"):
            base = p[:-2]
            if path == base or path.startswith(base + "/"):
                return True
        elif path == p:
            return True
    return False


def git(*args):
    out = subprocess.run(["git", *args], capture_output=True)
    if out.returncode != 0:
        sys.exit("git %s: %s" % (" ".join(args), out.stderr.decode("utf-8", "ignore").strip()))
    return out.stdout.decode("utf-8", "ignore")


def added_files(rng):
    raw = git("diff", "--name-only", "--diff-filter=A", "--no-renames", rng)
    return [line.strip().replace("\\", "/") for line in raw.splitlines() if line.strip()]


def load_registry(path):
    """Вернуть список записей реестра или None, если файл недоступен."""
    if not path:
        return None
    if not os.path.isabs(path):
        path = os.path.join(repo_root(), path)
    if not os.path.isfile(path):
        return None
    try:
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return None
    if isinstance(data, dict):
        entries = data.get("entries") or data.get("tools") or []
    elif isinstance(data, list):
        entries = data
    else:
        return None
    if not isinstance(entries, list):
        return None
    return [e for e in entries if isinstance(e, dict)]


def registry_has_tool(entries, rel, project):
    """Есть ли в реестре candidate/accepted для этого имени (scope проекта/universal)."""
    if entries is None:
        return None
    base = os.path.basename(rel)
    for e in entries:
        if str(e.get("status", "")).strip().lower() not in ("candidate", "accepted"):
            continue
        scope = str(e.get("scope", "")).strip()
        if scope and project and scope not in ("universal", "project:%s" % project):
            continue
        name = str(e.get("name", "")).strip()
        source = str(e.get("source", "")).replace("\\", "/")
        if os.path.basename(name) == base or (base and base in source):
            return True
    return False


def declaration_issue(body, rel):
    """Проверить блок «Инструменты» в PR-описании; вернуть причину или None."""
    if not body or not body.strip():
        return "PR-описание не передано — блок «Инструменты» не проверен"
    low = body.casefold()
    missing = [field for field in TOOLING_DECL_FIELDS if field.casefold() not in low]
    if missing:
        return "в PR нет полей блока «Инструменты»: " + ", ".join(missing)
    m = re.search(r"(?im)^\s*(?:[-*]\s*)?\**\s*Тип[^:\n]*:\s*([^\n]+?)\s*$", body)
    if not m:
        return "в PR не заполнен тип инструмента"
    typ = m.group(1).casefold()
    if "постоян" not in typ or "времен" in typ:
        return "тип должен быть только «постоянный»; временный скрипт допустим только вне репозитория с TTL"
    if rel not in body and rel.replace("/", "\\") not in body and os.path.basename(rel) not in body:
        return "в PR не назван путь нового скрипта %s" % rel
    return None


def tooling_suspects(files, cfg):
    allow = cfg.get("tooling_allowed_paths") or ["tools/*"]
    out = []
    for rel in files:
        rel = rel.replace("\\", "/")
        if not rel or os.path.splitext(rel)[1].lower() not in SCRIPT_EXTENSIONS:
            continue
        if matches(rel, allow):
            continue
        out.append(rel)
    return out


def tooling_issues(files, cfg, entries, body):
    """Замечания tooling-lint без обращения к git; используется и в selftest."""
    project = str(cfg.get("project", "")).strip()
    out = []
    for rel in tooling_suspects(files, cfg):
        reasons = []
        decl = declaration_issue(body, rel)
        if decl:
            reasons.append(decl)
        found = registry_has_tool(entries, rel, project)
        if found is None:
            reasons.append("реестр недоступен — запись не проверена")
        elif not found:
            reasons.append(
                "нет записи в реестре (candidate/accepted, scope universal или project:%s)"
                % (project or "?")
            )
        if reasons:
            out.append((rel, reasons))
    return out


def read_pr_body(a):
    if a.pr_body_file:
        path = a.pr_body_file
        if not os.path.isabs(path):
            path = os.path.join(repo_root(), path)
        try:
            with open(path, encoding="utf-8") as f:
                return f.read()
        except OSError:
            return ""
    return os.environ.get("TOOLING_PR_BODY", "")


def cmd_tooling(cfg, a):
    """Проверить новые скрипты вне разрешённых путей (PDR-054, режим C)."""
    mode = str(cfg.get("tooling_lint", "")).strip().lower()
    if mode not in ("advisory", "blocking"):
        print("tooling-lint: ключ tooling_lint не задан или не advisory/blocking — проверка выключена")
        return 0

    files = added_files(a.range)
    suspects = tooling_suspects(files, cfg)
    registry_path = a.registry or cfg.get("tooling_registry_file")
    entries = load_registry(registry_path)
    issues = tooling_issues(files, cfg, entries, read_pr_body(a))

    print("tooling-lint: режим %s; новых скриптов вне разрешённых путей: %d; замечаний: %d"
          % (mode, len(suspects), len(issues)))
    if registry_path:
        print("реестр: %s (%s)" % (registry_path, "найден" if entries is not None else "недоступен"))
    else:
        print("реестр: путь не задан")

    if issues:
        level = "warning" if mode == "advisory" else "error"
        for rel, reasons in issues:
            print("::%s::tooling-lint: %s — %s" % (level, rel, "; ".join(reasons)))
            print("  - %s: %s" % (rel, "; ".join(reasons)))
        print("")
        print("Как закрыть замечание: блок «Инструменты» в PR (Новый инструмент; Проверено в реестре;")
        print("Почему не существующий; Тип: постоянный) + запись candidate/accepted в ToolsRegistry.")
        if mode == "blocking" and not a.report_only:
            return 1
    else:
        print("tooling-lint: замечаний нет")
    return 0


def tooling_selftest():
    cfg = {
        "project": "Chat",
        "tooling_lint": "advisory",
        "tooling_allowed_paths": [
            "tools/*", "src/*", "dsh-plugin-chat/*", "dsh-plugin-chat-delivery/*",
        ],
    }
    entries = [{"name": "foo.sh", "status": "candidate", "scope": "project:Chat"}]
    wrong_scope = [{"name": "foo.sh", "status": "candidate", "scope": "project:XDiary"}]
    body = (
        "Новый инструмент: 7-deploy/foo.sh — тестовый деплой\n"
        "Проверено в реестре: registry.json@2026-12-30; запросы: foo\n"
        "Почему не существующий: подходящего инструмента нет\n"
        "Тип: постоянный\n"
    )
    cases = [
        ("tools/foo.py", entries, body, 0),
        ("src/new.js", entries, body, 0),
        ("dsh-plugin-chat/lib/new.js", entries, body, 0),
        ("7-deploy/foo.sh", entries, body, 0),
        ("7-deploy/foo.sh", None, body, 1),
        ("7-deploy/foo.sh", [], body, 1),
        ("7-deploy/foo.sh", wrong_scope, body, 1),
        ("7-deploy/foo.sh", entries, "", 1),
        ("7-deploy/foo.sh", entries, body.replace("постоянный", "временный"), 1),
        ("5-tech-backlog/plan.md", entries, "", 0),
        ("7-deploy/bar.sh", entries, body, 1),
    ]
    ok = 0
    for rel, reg, pr_body, expect in cases:
        got = len(tooling_issues([rel], cfg, reg, pr_body))
        if got == expect:
            ok += 1
        else:
            print("  [FAIL] %s -> ожидали %d замечаний, получили %d" % (rel, expect, got))
    print("check_paths --tooling-selftest: %d/%d" % (ok, len(cases)))
    return 0 if ok == len(cases) else 1


def read_commits(rng):
    raw = git("log", "--no-renames", "--name-only", "--format=%x00%H%x1f%s", rng)
    commits, cur = [], None
    for line in raw.split("\n"):
        if line.startswith("\x00"):
            sha, _, subject = line[1:].partition("\x1f")
            cur = (sha[:7], subject, [])
            commits.append(cur)
        elif line.strip() and cur is not None:
            cur[2].append(line.strip().replace("\\", "/"))
    return commits



DIGEST_PATH = "5-tech-backlog/chat/_dialogue.md"
DIGEST_PREFIX = "chore(chat)"


def digest_violations(repo, rng):
    """Коммиты, которые меняют `_dialogue.md` без признака генерации.

    Правило (@TL 2026-11-11, три случая за сутки): автогенерируемую сводку меняет
    только генератор, и его коммит начинается с `chore(chat)`. Ручной коммит,
    задевший файл, — это либо удалённые строки, либо чужая атрибуция.

    Возвращает [(sha, subject)].
    """
    out = subprocess.run(["git", "log", "--format=%H%x09%s", "--name-only", rng],
                         cwd=repo, capture_output=True, text=True,
                         encoding="utf-8", errors="replace")
    if out.returncode != 0:
        return []
    bad, cur, files = [], None, []
    for line in out.stdout.splitlines():
        if "\t" in line and len(line.split("\t")[0]) >= 7 and all(
                c in "0123456789abcdef" for c in line.split("\t")[0]):
            if cur and DIGEST_PATH in files and not cur[1].startswith(DIGEST_PREFIX):
                bad.append(cur)
            sha, subject = line.split("\t", 1)
            cur, files = (sha, subject), []
        elif line.strip():
            files.append(line.strip())
    if cur and DIGEST_PATH in files and not cur[1].startswith(DIGEST_PREFIX):
        bad.append(cur)
    return bad


def digest_selftest():
    """Проверка правила без git: синтетические пары (subject, files)."""
    cases = [
        (("abc1234", "chore(chat): regenerate _dialogue.md [skip ci]"), [DIGEST_PATH], False),
        (("abc1234", "do: my chat message"), [DIGEST_PATH], True),
        (("abc1234", "te: tests only"), ["9-tests/x.cs"], False),
    ]
    ok = 0
    for (sha, subject), files, expect in cases:
        got = DIGEST_PATH in files and not subject.startswith(DIGEST_PREFIX)
        if got == expect:
            ok += 1
        else:
            print("  [FAIL] %s -> ожидалось %s, получено %s" % (subject[:40], expect, got))
    print("check_paths --selftest: %d/%d" % (ok, len(cases)))
    return 0 if ok == len(cases) else 1

def cmd_index(cfg):
    """pre-commit (PDR-044): staged-файлы должны принадлежать НЕ БОЛЕЕ чем одной роли
    (координатор не считается — его зона перекрывает всех), и не выходить за зоны."""
    staged = [f.replace("\\", "/") for f in git("diff", "--cached", "--name-only").splitlines() if f.strip()]
    if not staged:
        print("commit-guard: staged-файлов нет")
        return 0
    coord = cfg.get("coordinator", "tl")
    shared = cfg.get("shared", [])
    zones = cfg.get("zones") or {}
    owners = set()
    out = []
    for path in staged:
        if path.rsplit("/", 1)[-1] == "AGENTS.md" or matches(path, shared):
            continue  # общий файл
        owned = {r for r in zones
                 if matches(path, list(zones[r].get("core", [])) + list(zones[r].get("service", [])))}
        owned.discard(coord)
        if owned:
            owners.update(owned)
        elif not matches(path, cfg.get("coordinator_zone", [])):
            out.append(path)
    errs = []
    if out:
        errs.append("вне зоны: " + ", ".join(out[:8]))
    if len(owners) > 1:
        errs.append("файлы разных ролей в одном коммите: " + ", ".join(sorted(owners)))
    if errs:
        print("commit-guard: ЗАПРЕТ")
        for e in errs:
            print("  " + e)
        print("  сними чужое: git restore --staged <путь>; коммить: git commit -- <свои пути>")
        return 1
    print("commit-guard: staged %d файл(ов), пересечений зон нет" % len(staged))
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--range", default="HEAD~1..HEAD")
    ap.add_argument("--report-only", action="store_true", help="не падать, только отчёт")
    ap.add_argument("--zones", action="store_true", help="показать карту зон и выйти")
    ap.add_argument("--strict", action="store_true",
                    help="только ядро — без папок задач и чата")
    ap.add_argument("--index", action="store_true", help="pre-commit: проверить staged-индекс")
    ap.add_argument("--config", default=None)
    ap.add_argument("--selftest", action="store_true", help="самопроверка правила сводки")
    ap.add_argument("--tooling", action="store_true",
                    help="только tooling-lint: новые скрипты вне разрешённых путей")
    ap.add_argument("--registry", default=None,
                    help="путь к registry.json для tooling-lint")
    ap.add_argument("--pr-body-file", default=None,
                    help="файл с PR-описанием для проверки блока «Инструменты»")
    ap.add_argument("--tooling-selftest", action="store_true",
                    help="самопроверка tooling-lint")
    ap.add_argument("--quiet", action="store_true")
    a = ap.parse_args()

    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass

    if a.tooling_selftest:
        return tooling_selftest()

    cfg = load_config(a.config)

    if a.zones:
        print("режим: %s\n" % ("СТРОГО: только ядро" if a.strict else "ядро + служебное"))
        for role in (cfg.get("zones") or {}):
            print("%-12s %s" % (title(cfg, role), ", ".join(zones_for(cfg, role, a.strict))))
        print("%-12s %s" % (title(cfg, cfg.get("coordinator", "tl")),
                            ", ".join(zones_for(cfg, cfg.get("coordinator", "tl")))))
        print("%-12s %s" % ("все", ", ".join(cfg.get("shared", []))))
        return 0

    if a.selftest:
        return digest_selftest()

    if a.index:
        return cmd_index(cfg)

    if a.tooling:
        return cmd_tooling(cfg, a)

    commits = read_commits(a.range)
    if not commits:
        print("guard: в диапазоне %s нет коммитов" % a.range)
        return 0

    # правило @TL 2026-11-11: `_dialogue.md` меняет только генератор (chore(chat))
    digest_bad = digest_violations(repo_root(), a.range)
    if digest_bad:
        for sha, subject in digest_bad:
            print("::error::%s меняет %s без признака генерации: «%s» — коммить "
                  "одним коммитом с префиксом `chore(chat)`"
                  % (sha[:8], DIGEST_PATH, subject[:60]))
        if not a.report_only:
            return 1

    bad = skipped = checked = 0
    lines = []
    for sha, subject, paths in commits:
        role = detect_role(cfg, subject)
        if not role:
            skipped += 1
            continue
        allowed = zones_for(cfg, role, a.strict)
        if allowed is None:
            skipped += 1
            continue
        checked += 1
        outside = [p for p in paths if not matches(p, allowed)]
        if outside:
            bad += 1
            lines.append("")
            lines.append("✗ %s  [%s]  %s" % (sha, title(cfg, role), subject))
            for p in outside:
                lines.append("    вне зоны: %s" % p)

    if lines and not a.quiet:
        print("\n".join(lines))
        print("")
    print("guard: проверено коммитов %d, пропущено без роли %d, нарушений %d"
          % (checked, skipped, bad))

    if bad and not a.report_only:
        print("\nРоль вышла за свою папку. Что делать:")
        print(" 1) перенести правку в зону владельца (или оформить задачу через chat);")
        print(" 2) если выход согласован — коммитит тот, кому принадлежит зона,")
        print("    с префиксом своей роли;")
        print(" 3) карта зон: python tools/check_paths.py --zones")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

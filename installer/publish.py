"""Выложить собранный установщик: releases/ + запись в latest.json + версия в README.

    python installer/publish.py dist/SoundControl-Setup.exe
    python installer/publish.py dist/SoundControl-Setup.exe --push   # + коммит и push (CI)

Используется в GitHub Actions (.github/workflows/release.yml). Без --push коммит и push
делает вызывающий. По releases/latest.json программа проверяет обновления (Updater.cs).
"""
import datetime
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CSPROJ = "SoundControl/SoundControl.csproj"
NAME = "SoundControl-Setup.exe"   # имя файла в releases/
MARKER = "win"                    # <!--win-->версия · дата<!--/win--> в README


def version_from(text):
    m = re.search(r"<Version>\s*([^<\s]+)\s*</Version>", text)
    if not m:
        sys.exit(f"Не нашёл <Version> в {CSPROJ}")
    return m.group(1)


def current_version():
    return version_from((ROOT / CSPROJ).read_text("utf-8-sig"))


def repo_url():
    if os.environ.get("GITHUB_REPOSITORY"):
        return f"https://github.com/{os.environ['GITHUB_REPOSITORY']}"
    url = subprocess.check_output(["git", "remote", "get-url", "origin"], cwd=ROOT, text=True).strip()
    url = re.sub(r"\.git$", "", url)
    return re.sub(r"^git@github\.com:", "https://github.com/", url)


def built_version():
    """Версия, из которой собран установщик: csproj того коммита, что запустил сборку.

    Публикация идёт поверх свежего main, а там может быть уже более новая версия
    (запушили, пока шла сборка). Брать версию из рабочей копии нельзя: старый
    установщик попал бы в latest.json под новым номером, и программы обновлялись бы по кругу.
    """
    sha = os.environ.get("GITHUB_SHA")
    if not sha:
        return None
    have = subprocess.run(["git", "cat-file", "-e", f"{sha}^{{commit}}"], cwd=ROOT,
                          capture_output=True).returncode == 0
    if not have:  # в CI checkout неглубокий — докачиваем один коммит
        subprocess.run(["git", "fetch", "-q", "--depth=1", "origin", sha], cwd=ROOT, check=True)
    text = subprocess.check_output(["git", "show", f"{sha}:{CSPROJ}"], cwd=ROOT, text=True, encoding="utf-8-sig")
    return version_from(text)


def main(src):
    """Положить установщик в releases/. False — пропущено: в main уже более новая версия."""
    version = current_version()
    built = built_version()
    if built and built != version:
        print(f"собрано из {built}, а в main уже {version} — не выкладываю, "
              f"установщик {version} соберёт свой запуск")
        return False
    today = str(datetime.date.today())

    dst = ROOT / "releases" / NAME
    dst.parent.mkdir(exist_ok=True)
    shutil.copyfile(src, dst)

    readme = ROOT / "README.md"
    if readme.exists():
        text = readme.read_text("utf-8")
        text = re.sub(rf"<!--{MARKER}-->.*?<!--/{MARKER}-->",
                      f"<!--{MARKER}-->{version} · {today}<!--/{MARKER}-->", text)
        readme.write_text(text, "utf-8")

    path = ROOT / "releases/latest.json"
    latest = json.loads(path.read_text("utf-8")) if path.exists() else {}
    latest["windows"] = {
        "version": version,
        "url": f"{repo_url()}/raw/main/releases/{NAME}",
        "sha256": hashlib.sha256(dst.read_bytes()).hexdigest(),
        "size": dst.stat().st_size,
        "date": today,
    }
    path.write_text(json.dumps(latest, indent=2) + "\n", "utf-8")
    print(f"releases/{NAME} ({version})")
    return True


def git(*args, check=True):
    return subprocess.run(["git", *args], cwd=ROOT, check=check)


def publish_and_push(src, attempts=8):
    """Выложить и запушить, повторяя поверх свежего main (если push отклонён — кто-то запушил раньше)."""
    for i in range(1, attempts + 1):
        git("fetch", "-q", "origin", "main")
        git("reset", "-q", "--hard", "origin/main")
        if not main(src):
            return
        git("add", "releases", "README.md")
        if git("diff", "--cached", "--quiet", check=False).returncode == 0:
            print("Нечего выкладывать: этот установщик уже в main")
            return
        git("commit", "-q", "-m", f"Installer {current_version()} (Windows)")
        if git("push", "-q", "origin", "HEAD:main", check=False).returncode == 0:
            print(f"Запушено с попытки {i}")
            return
        print(f"push отклонён (попытка {i} из {attempts}), повторяю поверх свежего main", flush=True)
        time.sleep(5 * i)
    sys.exit(f"Не удалось запушить за {attempts} попыток")


if __name__ == "__main__":
    if "--push" in sys.argv:
        publish_and_push(sys.argv[1])
    else:
        main(sys.argv[1])

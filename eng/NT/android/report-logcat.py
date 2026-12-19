#!/usr/bin/env python3
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
"""Reports an app run's logcat as GitHub annotations: the backend's and the runtime's lines, crashes as errors, and
the process state and screenshot sizes (maui-nt-android workflow)."""
import os
import re
import sys

path = sys.argv[1]
folder = os.path.dirname(path)
ci_log = os.path.join(folder, "ci.log")
if os.path.exists(ci_log):
    tail = open(ci_log, encoding="utf-8", errors="replace").read().splitlines()[-40:]
    print(f"::notice title=CI log (tail)::{chr(10).join(l[:300] for l in tail).replace('%', '%25').replace(chr(13), '').replace(chr(10), '%0A')}")
if not os.path.exists(path):
    print("::error title=Android::no logcat (the emulator step failed before the app ran)")
    sys.exit(1)

lines = open(path, encoding="utf-8", errors="replace").read().splitlines()
keep = re.compile(r"MauiNt|MauiNt|maui-nt|DOTNET|monodroid|AndroidRuntime|FATAL|Unhandled|Exception|com\.icetea\.mauint", re.I)
picked = [l for l in lines if keep.search(l)]
fatal = [l for l in lines if re.search(r"FATAL EXCEPTION|Unhandled Exception|SIGSEGV|SIGABRT", l)]

process = open(os.path.join(folder, "process.txt")).read().strip() if os.path.exists(os.path.join(folder, "process.txt")) else "process: unknown"
shots = sorted(f for f in os.listdir(folder) if f.endswith(".png"))
sizes = ", ".join(f"{f} {os.path.getsize(os.path.join(folder, f))} B" for f in shots)


def escape(text):
    return text.replace("%", "%25").replace("\r", "").replace("\n", "%0A")


print(f"::notice title=Android run::{escape(process + '; screenshots: ' + (sizes or 'none'))}")
# Annotations are capped (10 per kind per step): the lines are grouped into chunks.
chunk = 60
for i in range(0, min(len(picked), chunk * 8), chunk):
    print(f"::notice title=logcat {i // chunk + 1}::{escape(chr(10).join(l[:300] for l in picked[i:i + chunk]))}")
if fatal:
    print(f"::error title=Crash::{escape(chr(10).join(fatal[:20]))}")
if "not running" in process:
    print("::error title=Android::the app is not running at the end of the tour")
    sys.exit(1)

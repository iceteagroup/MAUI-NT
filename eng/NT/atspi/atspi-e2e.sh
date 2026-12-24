#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# End-to-end check of MAUI NT's AT-SPI2 bridge (docs/ACCESSIBILITY.md) with the real accessibility stack: a private
# session bus, at-spi-bus-launcher (the accessibility bus and the registry), Xvfb, samples/HelloMauiNt on the X11
# backend, and atspi-check.py (pyatspi, the library Orca uses) reading and driving it.
#
# Needs: dbus-daemon, at-spi2-core, python3-pyatspi, Xvfb. On Ubuntu: apt-get install dbus at-spi2-core python3-pyatspi xvfb.
# Usage: eng/NT/atspi/atspi-e2e.sh [the HelloMauiNt executable, e.g. a Native AOT one]
set -euo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
app="${1:-$root/artifacts/bin/HelloMauiNt/Debug/net10.0/HelloMauiNt}"
python="${PYTHON:-}"
if [ -z "$python" ]; then
  for p in /usr/bin/python3 /usr/bin/python3.1? python3; do
    if "$p" -c "import pyatspi" 2>/dev/null; then python="$p"; break; fi
  done
fi
[ -n "$python" ] || { echo "atspi-e2e: no python with pyatspi (apt-get install python3-pyatspi)"; exit 2; }
launcher=/usr/libexec/at-spi-bus-launcher
[ -x "$launcher" ] || launcher=/usr/lib/at-spi2-core/at-spi-bus-launcher
[ -x "$launcher" ] || { echo "atspi-e2e: at-spi-bus-launcher not found (apt-get install at-spi2-core)"; exit 2; }
[ -x "$app" ] || { echo "atspi-e2e: build samples/HelloMauiNt first ($app)"; exit 2; }

work="$(mktemp -d)"
pids=()
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null || true; done; rm -rf "$work"; }
trap cleanup EXIT

# Xvfb picks a free display and writes its number.
Xvfb -displayfd 3 -screen 0 1280x800x24 -nolisten tcp 3>"$work/display" 2>/dev/null &
pids+=($!)
for _ in $(seq 100); do [ -s "$work/display" ] && break; sleep 0.1; done
export DISPLAY=":$(cat "$work/display")"

{ read -r DBUS_SESSION_BUS_ADDRESS; read -r bus_pid; } < <(dbus-daemon --session --fork --print-address=1 --print-pid=1)
export DBUS_SESSION_BUS_ADDRESS
pids+=("$bus_pid")
unset AT_SPI_BUS_ADDRESS
"$launcher" --launch-immediately >/dev/null 2>&1 &
pids+=($!)
for _ in $(seq 50); do
  dbus-send --session --print-reply --dest=org.a11y.Bus /org/a11y/bus org.a11y.Bus.GetAddress >/dev/null 2>&1 && break
  sleep 0.1
done

MAUINT_PLATFORM=X11 MAUINT_ACCESSIBILITY_TRACE=1 "$app" >"$work/app.log" 2>&1 &
pids+=($!)

status=0
"$python" "$root/eng/NT/atspi/atspi-check.py" HelloMauiNt || status=$?
echo "--- application log"
head -40 "$work/app.log"
exit $status

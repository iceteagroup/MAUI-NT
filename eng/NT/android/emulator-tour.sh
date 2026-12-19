#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Installs an APK in the running emulator, starts it, screenshots it, taps it and records the logcat (CI: the
# maui-nt-android workflow; locally with any emulator or device that adb sees).
#
#   eng/NT/android/emulator-tour.sh <apk> <out-dir> [package] [activity]
set -uo pipefail
apk="$1"
out="$2"
package="${3:-com.icetea.mauint.gallery}"
mkdir -p "$out"
adb wait-for-device
adb logcat -c || true
adb install -r "$apk"
adb shell monkey -p "$package" -c android.intent.category.LAUNCHER 1 > /dev/null
shot() { adb exec-out screencap -p > "$out/$1.png"; echo "screenshot $1: $(stat -c %s "$out/$1.png") bytes"; }
sleep 45
shot 01-started
size="$(adb shell wm size | sed 's/.*: //' | tr -d '\r')"
density="$(adb shell wm density | sed 's/.*: //' | head -1 | tr -d '\r')"
echo "screen $size density $density"
scale=$(python3 -c "print(int('$density')/160)")
tap() { adb shell input tap "$(python3 -c "print(int($1*$scale))")" "$(python3 -c "print(int($2*$scale))")"; sleep 4; }
# A tap in the content (a nav entry on a wide layout, a card on a phone), a swipe up (a pan), a long drag down.
tap 110 260
shot 02-tapped
adb shell input swipe "$(python3 -c "print(int(200*$scale))")" "$(python3 -c "print(int(600*$scale))")" "$(python3 -c "print(int(200*$scale))")" "$(python3 -c "print(int(250*$scale))")" 120
sleep 4
shot 03-panned
pid="$(adb shell pidof "$package" | tr -d '\r')"
echo "process: ${pid:-not running}" | tee "$out/process.txt"
adb logcat -d -v time > "$out/logcat.txt"
echo "logcat: $(wc -l < "$out/logcat.txt") lines"
exit 0

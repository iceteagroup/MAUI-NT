#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# CI: creates and boots an x86_64 Android emulator (KVM), then runs emulator-tour.sh with an APK. Every step is logged
# to <out>/ci.log (report-logcat.py shows its tail when something fails).
#
#   eng/NT/android/ci-emulator.sh <apk> <out-dir> [api-level]
set -uo pipefail
apk="$1"
out="$2"
api="${3:-35}"
mkdir -p "$out"
log="$out/ci.log"
exec > >(tee -a "$log") 2>&1
set -x
sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}"
manager="$sdk/cmdline-tools/latest/bin/sdkmanager"
image="system-images;android-$api;google_apis;x86_64"
yes | "$manager" --licenses > /dev/null
"$manager" --install emulator platform-tools "$image" > "$out/sdkmanager.log" 2>&1 || { tail -20 "$out/sdkmanager.log"; exit 1; }
export PATH="$sdk/emulator:$sdk/platform-tools:$PATH"
# avdmanager and the emulator must agree on where AVDs live (newer command-line tools default to XDG paths).
export ANDROID_AVD_HOME="$HOME/.android/avd"
mkdir -p "$ANDROID_AVD_HOME"
echo no | "$sdk/cmdline-tools/latest/bin/avdmanager" create avd -n ci -k "$image" -d pixel_6 --force
ls -la /dev/kvm || true
emulator -list-avds
nohup emulator -avd ci -no-window -no-audio -no-boot-anim -no-snapshot -no-metrics -gpu swiftshader_indirect -accel on > "$out/emulator.log" 2>&1 &
emulator_pid=$!
# The emulator can exit at once (no KVM, a missing image): never wait for a device that will not come.
if ! timeout 300 adb wait-for-device; then
  echo "no device after 5 minutes (the emulator $(kill -0 $emulator_pid 2>/dev/null && echo 'is still running' || echo 'exited'))"
  tail -40 "$out/emulator.log"
  exit 1
fi
for i in $(seq 1 120); do
  booted="$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')"
  [ "$booted" = "1" ] && break
  sleep 5
done
if [ "$booted" != "1" ]; then
  echo "the emulator did not boot in 10 minutes"
  tail -30 "$out/emulator.log"
  exit 1
fi
adb shell settings put global window_animation_scale 0
adb shell settings put global transition_animation_scale 0
adb shell settings put global animator_duration_scale 0
adb shell input keyevent 82
set +x
bash "$(dirname "$0")/emulator-tour.sh" "$apk" "$out"

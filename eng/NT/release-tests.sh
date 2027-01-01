# The release tests of MAUI-NT, run by test-release.sh: the whole build, then every unit test project
# (docs/PACKAGING.md). The XAML tests build many small projects and take the longest. The Android code only has to compile.

# The Android code of the packages has to compile: no test runs it, and no other build here has it. Needs the android
# workload and a JDK; without ANDROID_HOME the Android SDK (about 500 MB) is downloaded once into artifacts/android-sdk.
android_sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$PWD/artifacts/android-sdk}}"
android_build() { dotnet build "$1" -c Release -nologo -v:q "-p:AndroidSdkDirectory=$android_sdk" "${@:2}"; }
android_sdk_install() {
	mkdir -p "$android_sdk"
	# The installer needs USER, which containers may not have.
	USER="${USER:-$(id -un)}" android_build src/NT/Platform/MauiNt.Platform.Android -t:InstallAndroidDependencies -p:AcceptAndroidSDKLicenses=True
}
if ! grep -q '^android ' <<< "$(dotnet workload list)"; then
	echo 'The Android code is compiled too: run "dotnet workload install android" first.' >&2; exit 1
fi

step build ./build.sh
[ -d "$android_sdk/platforms" ] || step android-sdk android_sdk_install
step android-platform android_build src/NT/Platform/MauiNt.Platform.Android
step android-ai android_build src/NT/MauiNt.AI -p:NtAIAndroid=true \
	"-p:MauiNtControlsDir=$PWD/artifacts/bin/Controls.Core/Debug/net10.0"

failed=
for p in $(git ls-files 'src/*UnitTests.csproj' 'src/*Graphics.Tests.csproj'); do
	dotnet_test "$(basename "$p" .csproj)" "$p" --no-build --blame-hang-timeout 10m --blame-hang-dump-type none || failed=1
done
[ -z "$failed" ]

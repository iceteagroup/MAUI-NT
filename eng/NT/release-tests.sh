# The release tests of MAUI-NT, run by test-release.sh: the whole build, then every unit test project
# (docs/PACKAGING.md). The XAML tests build many small projects and take the longest.
step build ./build.sh

failed=
for p in $(git ls-files 'src/*UnitTests.csproj' 'src/*Graphics.Tests.csproj'); do
	dotnet_test "$(basename "$p" .csproj)" "$p" --no-build --blame-hang-timeout 10m --blame-hang-dump-type none || failed=1
done
[ -z "$failed" ]

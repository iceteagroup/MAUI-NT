#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC. Licensed under the MIT license.
#
# Packs IceTeaGroup.MAUI-NT.Templates, installs it into a private template hive and checks every template the way a user
# would get it: dotnet new, build, and run (templates/README.md).
#
#   app        default, --theme each built-in, --ui markup, --reference sdk, --mcp always|off, --browser (publish),
#              --android/--ios (generated only: those builds need the workloads; --mobile builds Android)
#   lib, test (dotnet test against a generated app: the UI test starts its MauiProgram and clicks MainPage)
#   items      every item template added to one app, which must build and run with the theme item as its ThemeMode
#   VB         the same in Visual Basic (-lang VB): desktop apps, lib, test and every item template (XAML loaded at run time)
#
#   templates/test.sh [--nt-version 1.0.0-preview.1] [--source <feed>] [--quick] [--mobile] [--keep]
#
# --source adds a local feed (a MAUI-NT package just packed: eng/NT/sdk/pack-sdk.sh writes artifacts/packages/NT).
# --quick skips the theme matrix and the browser publish. Output: artifacts/template-tests (logs, generated projects).
set -euo pipefail
HERE=$(cd "$(dirname "$0")" && pwd)
ROOT=$(cd "$HERE/.." && pwd)
NT_VERSION=""
SOURCE=""
QUICK=0
MOBILE=0
PDF=0
KEEP=0
while [ $# -gt 0 ]; do
  case "$1" in
    --nt-version) NT_VERSION=$2; shift ;;
    --source) SOURCE=$(cd "$2" && { pwd -W 2>/dev/null || pwd; }); shift ;; # C:/..., not /c/..., on Windows
    --quick) QUICK=1 ;;
    --mobile) MOBILE=1 ;;
    --pdf) PDF=1 ;;
    --keep) KEEP=1 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
  shift
done
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
OUT="$ROOT/artifacts/template-tests"
rm -rf "$OUT"; mkdir -p "$OUT/packs" "$OUT/work"
HIVE="$OUT/hive"
WORK="$OUT/work"

pack_args=(-c Release -o "$OUT/packs")
# The generated projects reference the version under test (published packs default to float: *-*).
[ -n "$NT_VERSION" ] && pack_args+=("-p:NtVersion=$NT_VERSION" "-p:NtDefault=$NT_VERSION")
dotnet pack "$HERE/MAUI-NT.Templates.csproj" "${pack_args[@]}" > "$OUT/pack.log" 2>&1 || { tail -20 "$OUT/pack.log"; exit 1; }
dotnet new install "$OUT"/packs/IceTeaGroup.MAUI-NT.Templates.*.nupkg --debug:custom-hive "$HIVE" > "$OUT/install.log" 2>&1 || { cat "$OUT/install.log"; exit 1; }

# Restore from nuget.org (and the local feed, when given) only; never from the machine's other feeds.
{
  echo '<?xml version="1.0" encoding="utf-8"?>'
  echo '<configuration><packageSources><clear />'
  [ -n "$SOURCE" ] && echo "<add key=\"template-tests-local\" value=\"$SOURCE\" />"
  echo '<add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>'
  echo '<packageSourceMapping><clear /></packageSourceMapping><disabledPackageSources><clear /></disabledPackageSources></configuration>'
} > "$WORK/NuGet.config"
echo '<Project />' > "$WORK/Directory.Build.props"
echo '<Project />' > "$WORK/Directory.Build.targets"

failed=0
check() { # name command...
  local name=$1; shift
  if "$@" > "$OUT/$name.log" 2>&1; then echo "ok     $name"; else echo "FAILED $name (see $OUT/$name.log)"; failed=1; fi
}
new() { # dir template args...
  local dir=$1 template=$2; shift 2
  (cd "$WORK" && dotnet new "$template" -o "$dir" -n "$dir" --no-restore --debug:custom-hive "$HIVE" "$@")
}
build() { dotnet build "$WORK/$1" -nologo -v q -warnaserror; }
# The app starts on the headless platform and is still running after 8 s: no exception at startup.
runs() {
  local dll
  dll=$(find "$WORK/$1" -name "$1.dll" -path "*/bin/Debug/*" -not -path "*/ref/*" | head -1)
  set +e
  MAUINT_PLATFORM=Headless timeout 8 dotnet "$dll"
  local code=$?
  set -e
  [ $code = 124 ]
}
app() { # name args...: generate, build, run
  local name=$1; shift
  check "$name" bash -c "$(declare -f new build runs); WORK='$WORK' HIVE='$HIVE'; new $name maui-nt $* && build $name && runs $name"
}

app HelloApp
app HelloSdk --reference sdk
app AppMarkup --ui markup --theme Bootstrap
app AppMcpAlways --mcp always --theme Material
app AppMcpOff --mcp off --nt-version float
if [ $QUICK = 0 ]; then
  for theme in Fluent iOS Breeze Aero2 None; do app "AppTheme_$theme" --theme "$theme"; done
  check AppBrowser bash -c "cd '$WORK' && dotnet new maui-nt -o AppBrowser -n AppBrowser --browser --no-restore --debug:custom-hive '$HIVE' && dotnet build AppBrowser/AppBrowser/AppBrowser.csproj -nologo -v q -warnaserror && dotnet publish AppBrowser/AppBrowser.Browser -c Release -nologo -v q && find AppBrowser/AppBrowser.Browser/bin -path '*publish/wwwroot/maui-nt.js' | grep -q ."
fi
check AppMobileGenerated bash -c "cd '$WORK' && dotnet new maui-nt -o AppMobile -n AppMobile --android --ios --no-restore --debug:custom-hive '$HIVE' && grep -q 'net10.0;net10.0-android;net10.0-ios' AppMobile/AppMobile.csproj && grep -q '<ApplicationId>com.companyname.appmobile</ApplicationId>' AppMobile/AppMobile.csproj"
if [ $MOBILE = 1 ]; then
  check AppAndroid bash -c "cd '$WORK' && dotnet new maui-nt -o AppAndroid -n AppAndroid --android --no-restore --debug:custom-hive '$HIVE' && dotnet build AppAndroid -nologo -v q"
fi

# The restore post-action restores the project files only, not the XAML or C# file the IDE opens (MSB4068 on a .xaml).
check RestoreAction bash -c "cd '$WORK' && for t in maui-nt maui-nt-lib; do out=\$(dotnet new \$t -o Restore\${t//-/} -n Restore\${t//-/} --debug:custom-hive '$HIVE' 2>&1); echo \"\$out\"; echo \"\$out\" | grep -q 'Restore succeeded' || exit 1; echo \"\$out\" | grep -q 'Post action failed' && exit 1; echo \"\$out\" | grep '^Restoring ' | grep -v 'proj:\$' && exit 1; done; true"
check Lib bash -c "$(declare -f new build); WORK='$WORK' HIVE='$HIVE'; new Lib maui-nt-lib && build Lib"
check LibSdk bash -c "$(declare -f new build); WORK='$WORK' HIVE='$HIVE'; new LibSdk maui-nt-lib --reference sdk && build LibSdk"

# The UI test template against an app: the generated app's MauiProgram and MainPage, clicked headless.
check UITests bash -c "cd '$WORK' && dotnet new maui-nt -o TestedApp -n TestedApp --no-restore --debug:custom-hive '$HIVE' \
  && dotnet new maui-nt-test -o TestedApp.Tests -n TestedApp.Tests --app ../TestedApp/TestedApp.csproj --no-restore --debug:custom-hive '$HIVE' \
  && cat >> TestedApp.Tests/UITests.cs <<'CS'

public class MainPageTests
{
    [Fact]
    public void MainPageCountsClicks()
    {
        // One app per process: the first Start wins (here the template's own test app), so the page is shown in it.
        using var app = HeadlessApp.Start(TestedApp.MauiProgram.CreateMauiApp);
        app.Show(new TestedApp.MainPage());
        app.Click(\"CounterButton\");
        app.Click(\"CounterButton\");
        Assert.Equal(\"Clicked 2 times\", app.Find<Label>(\"StatusLabel\").Text);
    }
}
CS
  dotnet test TestedApp.Tests -nologo -v q"

# Every item template in one app.
# (IceTeaGroup.MAUI-NT.PdfViewer: its files and package reference are checked, then removed unless the feeds have the package: --pdf.)
check Items bash -c "cd '$WORK' && dotnet new maui-nt -o ItemsApp -n ItemsApp --no-restore --debug:custom-hive '$HIVE' && cd ItemsApp && dotnet restore -v q \
  && for t in page view resourcedictionary theme; do dotnet new maui-nt-\$t --debug:custom-hive '$HIVE' || exit 1; done \
  && dotnet new maui-nt-markuppage -n MarkupPage1 --debug:custom-hive '$HIVE' && dotnet new maui-nt-markupview -n MarkupView1 --debug:custom-hive '$HIVE' \
  && dotnet new maui-nt-page -n CustomerPage --debug:custom-hive '$HIVE' && { dotnet new maui-nt-pdfpage --debug:custom-hive '$HIVE' || [ $PDF = 0 ]; } \
  && grep -q 'namespace ItemsApp;' CustomerPage.xaml.cs && grep -q 'x:Class=\"ItemsApp.CustomerPage\"' CustomerPage.xaml && test -f PdfViewerPage1.xaml \
  && { [ $PDF = 0 ] || grep -q IceTeaGroup.MAUI-NT.PdfViewer ItemsApp.csproj; } && { [ $PDF = 1 ] || rm PdfViewerPage1.xaml PdfViewerPage1.xaml.cs; } \
  && sed -i 's#x:Class=\"ItemsApp.App\"#ThemeMode=\"Themes/Theme1.theme.json\" x:Class=\"ItemsApp.App\"#' App.xaml \
  && dotnet build -nologo -v q -warnaserror && MAUINT_PLATFORM=Headless timeout 8 dotnet bin/Debug/net10.0/ItemsApp.dll; test \$? = 124"

# Visual Basic (-lang VB): desktop apps (no browser, Android or iOS target), the library, UI tests and every item template.
# MAUI compiles XAML to C# only, so VB pages load their XAML at run time: the UI test clicks the XAML MainPage, and the
# items app creates every item page, view and dictionary at startup.
vbapp() { # name args...: generate, build, run
  local name=$1; shift
  check "$name" bash -c "$(declare -f new build runs); WORK='$WORK' HIVE='$HIVE'; new $name maui-nt -lang VB $* && build $name && runs $name"
}
vbapp VbApp
vbapp VbSdk --reference sdk
vbapp VbMarkup --ui markup --theme Bootstrap
vbapp VbMcpAlways --mcp always --theme Material
vbapp VbMcpOff --mcp off
check VbLib bash -c "$(declare -f new build); WORK='$WORK' HIVE='$HIVE'; new VbLib maui-nt-lib -lang VB && build VbLib"
check VbUITests bash -c "cd '$WORK' && dotnet new maui-nt -lang VB -o VbTestedApp -n VbTestedApp --no-restore --debug:custom-hive '$HIVE' \
  && dotnet new maui-nt-test -lang VB -o VbTestedApp.Tests -n VbTestedApp.Tests --app ../VbTestedApp/VbTestedApp.vbproj --no-restore --debug:custom-hive '$HIVE' \
  && cat >> VbTestedApp.Tests/UITests.vb <<'VB'

Public Class MainPageTests
    <Fact>
    Public Sub MainPageCountsClicks()
        ' One app per process: the first Start wins (here the template's own test app), so the page is shown in it.
        Using app = HeadlessApp.Start(AddressOf VbTestedApp.MauiProgram.CreateMauiApp)
            app.Show(New VbTestedApp.MainPage())
            app.Click(\"CounterButton\")
            app.Click(\"CounterButton\")
            Assert.Equal(\"Clicked 2 times\", app.Find(Of Label)(\"StatusLabel\").Text)
        End Using
    End Sub
End Class
VB
  dotnet test VbTestedApp.Tests -nologo -v q"
check VbItems bash -c "cd '$WORK' && dotnet new maui-nt -lang VB -o VbItemsApp -n VbItemsApp --no-restore --debug:custom-hive '$HIVE' && cd VbItemsApp && dotnet restore -v q \
  && for t in page view resourcedictionary theme; do dotnet new maui-nt-\$t -lang VB --debug:custom-hive '$HIVE' || exit 1; done \
  && dotnet new maui-nt-markuppage -lang VB -n MarkupPage1 --debug:custom-hive '$HIVE' && dotnet new maui-nt-markupview -lang VB -n MarkupView1 --debug:custom-hive '$HIVE' \
  && { dotnet new maui-nt-pdfpage -lang VB --debug:custom-hive '$HIVE' || [ $PDF = 0 ]; } && test -f PdfViewerPage1.xaml.vb \
  && { [ $PDF = 0 ] || grep -q IceTeaGroup.MAUI-NT.PdfViewer VbItemsApp.vbproj; } && { [ $PDF = 1 ] || rm PdfViewerPage1.xaml PdfViewerPage1.xaml.vb; } \
  && sed -i 's#x:Class=\"VbItemsApp.App\"#ThemeMode=\"Themes/Theme1.theme.json\" x:Class=\"VbItemsApp.App\"#' App.xaml \
  && sed -i 's#Return New Window(New AppShell())#GC.KeepAlive({CObj(New NewPage1()), New NewView1(), New Dictionary1(), New MarkupPage1(), New MarkupView1()})\n\t\tReturn New Window(New AppShell())#' App.xaml.vb \
  && dotnet build -nologo -v q -warnaserror && MAUINT_PLATFORM=Headless timeout 8 dotnet bin/Debug/net10.0/VbItemsApp.dll; test \$? = 124"

[ $KEEP = 1 ] || rm -rf "$WORK"/*/bin "$WORK"/*/obj "$WORK"/*/*/bin "$WORK"/*/*/obj
[ $failed = 0 ] && echo "template tests: OK" || { echo "template tests: FAILED"; exit 1; }

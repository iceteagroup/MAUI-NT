# AppBenchmark: how long whole pages take

`samples/AppBenchmark` measures what a user waits for: the start of an app, opening and scrolling a long list, navigation,
layout, bindings and typing. It runs on the headless platform, so the numbers contain MAUI, layout and drawing, but no display.

```sh
dotnet build src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj -c Release
dotnet build samples/AppBenchmark -c Release
dotnet artifacts/bin/AppBenchmark/Release/net10.0/AppBenchmark.dll                                       # every scenario, 5 runs each
dotnet artifacts/bin/AppBenchmark/Release/net10.0/AppBenchmark.dll --only list-scroll,layout --runs 7
dotnet artifacts/bin/AppBenchmark/Release/net10.0/AppBenchmark.dll --against /tmp/before/AppBenchmark.dll --out results
```

`--against` compares with another build (copy its `net10.0` folder first): the two take turns, so that a machine that gets
slower or faster in between affects both. `--out` writes the numbers of each scenario to `NAME-this.txt` and `NAME-other.txt`.

| Scenario | One step |
|---|---|
| `start` | From `Main` to the first drawn window (once per process, without the start of .NET itself) |
| `list-open` | A window with a `CollectionView` of 100,000 items opens and closes |
| `list-scroll` | Two notches of the wheel in that list |
| `list-jump` | `ScrollTo` an item far away in that list |
| `list-first-jump` | `ScrollTo` item 5,000 in such a list that was just opened, so that nothing on the way is measured yet |
| `list-add` | One more item at the end of that list, out of view |
| `navigate` | A page of 20 fields is pushed onto a `NavigationPage` and popped, without animation |
| `layout` | 1,000 labels that wrap, in nested grids and stacks, get a new width |
| `binding` | 400 bound labels get a new binding context |
| `typing` | One key in an `Entry` of a form with 20 fields |

Every run is a process of its own. All but `start` run without the compiler's profiles (`DOTNET_TieredPGO=0`), so that a method has its final
code after the warm-up, whatever the build did before. It repeats the step until the code is compiled, then takes the median of its steps (up to 40).
The table shows the median and the lowest of the runs, the spread between the lowest and the highest, and the memory that
one step allocates. A step that should change the window and draws nothing fails instead of giving a good number. Close other programs, and trust
a difference only when it is clearly larger than the spread.

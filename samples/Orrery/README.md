# Orrery

The solar system as a MAUI NT page. Each planet is a view made of a material (`Nt.Material`,
[docs/MATERIALS.md](../../docs/MATERIALS.md)), and the panel, the time bar and the lens are glass that bends whatever moves
behind them.

![Saturn in brushed brass, with the lens over it](../../docs/images/orrery/saturn.png)

```bash
dotnet build samples/Orrery -c Release
dotnet artifacts/bin/Orrery/Release/net10.0/Orrery.dll   # Windows, Linux, macOS
```

- Click a planet, or drag the lens onto it. The large planet and the play button take its material.
- Drag the slider, or use the buttons to fly to a date. The button at the right of the bar changes the speed.
- A narrow window gets the phone layout.

| File | What it is |
| --- | --- |
| `OrreryPage.xaml` | the page: the planets and their materials, the glass |
| `OrreryPage.xaml.cs` | the clock, the lens, the two layouts |
| `Body.cs` | a planet: its disc, its material and its input |
| `Sky.cs` | where the planets are on a date |

The positions come from NASA JPL's approximate elements of the planets; the sample covers 1900 to 2050. Directions around
the sun and the distances shown are real; the sizes and the spacing of the orbits are not. The moon's direction is
approximate.

The font is Inter ([SIL Open Font License](Fonts/Inter-LICENSE.txt)).

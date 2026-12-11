# Oxygen Not Included mods

| Mod | What it does |
| --- | --- |
| [Geyser Calculation](GeyserCalculation/) ([Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854451368)) | Adds calculated values to the geyser information panel: average flow while active, the buffer needed to smooth out eruptions and dormancy, heat or cooling output, and how many steam turbines that heat could run. Replaces Automatic Geyser Calculation, which stopped working after the late-2026 Quality of Life update. |
| [Flexible Soda Fountain](FlexibleSodaFountain/) ([Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854105199)) | Adds a gas input for carbon dioxide to the Soda Fountain. Water and carbon dioxide are each delivered by hand whenever their pipe is not connected. With Flexible Water Cooler installed, sodas can also be made from other gases and liquids, each with its own effects. |
| [Flexible Water Cooler](FlexibleWaterCooler/) ([Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854106690)) | Adds a liquid input to the Water Cooler. A piped cooler serves any liquid, with consequences: polluted water causes vomiting and food poisoning, salt water and brine make duplicants thirsty, ethanol makes them tipsy, and so on. Without a pipe, duplicants deliver the chosen beverage by hand. |
| [Relentless Geysers](RelentlessGeysers/) ([Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854510982)) | Geysers never over-pressurize, entombing them doesn't stop them, and every wall gives way to liquid or gas pressure. Doors and new tiles no longer delete fluids. Adds up to three volcanoes to the magma core of any new start (base game or Spaced Out), and includes the Relentless Swamp custom start. Settings are in the game's Mods screen (PLib Options). |

## Building

Requirements: the [.NET SDK](https://dotnet.microsoft.com/download) and an installed copy of Oxygen Not Included. The projects build against the game's own assemblies, which are not included here.

```powershell
cd GeyserCalculation
dotnet build -c Release
```

A build copies the finished mod to `Documents\Klei\OxygenNotIncluded\mods\Dev\<ModName>`, where the game loads it as a local mod. Add `-p:InstallMod=false` to build without installing.

If the game is not in the default Steam folder, copy `Directory.Build.user.props.example` to `Directory.Build.user.props` and set `GameDir` (and `ModsDir` if needed).

## License

[MIT](LICENSE)

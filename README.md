# crazee-viewmodelsnow

A client-side mod for **SPT 4.1.6** that adds frost to AI clothing and gear, first-person hands and sleeves, and carried weapons.

- Frost builds up outdoors during active snowfall and fades under shelter or when snowfall stops.
- Frost follows the model through reloads and other animations. Each carried weapon keeps its own coverage when you switch.
- Weapons stored in a backpack track coverage and show it when drawn.

[Download v1.0.6 for SPT 4.1.6](https://github.com/freshpepsijapan/crazee-viewmodelsnow/releases/download/v1.0.6/crazee-viewmodelsnow-1.0.6-SPT-4.1.6-install.zip)

## Showcase

**Without the addon**

![First-person weapon and gloves during snowfall without the addon](without-addon.png)

**With the addon enabled**

![Frost buildup on the first-person weapon and sleeves with the addon enabled](addon-enabled.png)

## Installation

1. Close the game and extract the release ZIP into your SPT folder.
2. Keep `crazee-viewmodelsnow.dll` and `Snow010A.bc3` together in `BepInEx/plugins/crazee-viewmodelsnow`.
3. Launch SPT, press **F12**, and search for **crazee-viewmodelsnow**.

## F12 settings

| Setting | Default | What it controls |
| --- | --- | --- |
| AI | On | Frost on living AI clothing and worn gear |
| First-person hands | On | Frost on hands and sleeves |
| Held weapons | On | Frost on held and stowed weapons |
| Maximum intensity | 0.75 | Maximum opacity of the frost layer, from 0 to 1 |
| Snow brightness (%) | 50% | Frost brightness from 0–200%, independent of opacity |
| Buildup seconds | 60 s | Time to reach full coverage in snowfall. Range 0–300 s. Zero applies coverage immediately. |
| Fade seconds | 45 s | Time for full coverage to clear under shelter or after snowfall. Range 0–300 s. Zero clears immediately. |
| Snow texture resolution | 4K | Switch between 4K and 2K during a raid without restarting |
| AI distance | 65 m | Maximum draw distance for frost on AI |
| Log diagnostics | Off | Logs snowfall, exposure, and coverage to `BepInEx/LogOutput.log` |

Snow texture based on ambientCG Snow 010 A (CC0). [Texture credit](https://ambientcg.com/view?id=Snow010A)

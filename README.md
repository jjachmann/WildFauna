# WildFauna

A wildlife mod for [Valheim](https://www.valheimgame.com/): **thirteen new animal species**, each with a male, a
female and young. Families roam the land together, animals breed when they are fed, shy ones can be lured and slowly
tamed at a feeding trough, and every hunt yields meat, hides and trophies for a tannery, rugs and soups.

![All thirteen species side by side](images/wildfauna-all.jpg)

Brown bear · polar bear · red fox · arctic fox · roe deer · red deer · reindeer · wild boar · timber wolf · beaver ·
badger · rabbit · red squirrel

> **Beta.** 0.1.0 is the first public version. It works in my own tests (single player and a dedicated server), but
> it has not been played by many people yet.

## Install

Get the package from [WildFauna on Hexium](https://valheim.hexium.gg/mods/ElrondAImladris/WildFauna) with a mod
manager, or drop `WildFauna.dll` into `BepInEx/plugins`. It needs
[BepInExPack Valheim](https://valheim.hexium.gg/mods/denikson/BepInExPack_Valheim) and
[Jötunn](https://valheim.hexium.gg/mods/ValheimModding/Jotunn) 2.30.3 or newer. On a server, the server and every
player need the mod.

What the mod does in the game, its settings and the known limits of the beta are described in the player README:
[package/README.md](package/README.md). Changes per version: [package/CHANGELOG.md](package/CHANGELOG.md).

## Contributing

Contributions are welcome – whatever size:

- **Bug reports and ideas:** open an [issue](https://github.com/jjachmann/WildFauna/issues). For bugs, the mod
  version, what you did and the part of `BepInEx/LogOutput.log` around the error help most.
- **Balance feedback:** spawn rates, taming times and temperaments are a first guess. Tell me how it plays.
- **Multiplayer testing:** several players at the same animals is the least tested part of the beta.
- **Translations:** the texts live in [`src/Loc.cs`](src/Loc.cs) (English and German so far).
- **Code, species, models:** send a pull request. For anything bigger, an issue first saves both of us work.

Two rules for everything that goes into the repository:

1. **Own work only.** No models, textures, code or data from other mods or from asset packs. Every model here is
   built from scratch by the scripts in `art/`, and it has to stay that way.
2. **MIT.** Contributions are published under the [license](LICENSE) of the project.

## Building

You need the .NET SDK, an installed Valheim and a BepInEx profile that contains Jötunn (the build references the
game's and the profile's assemblies; nothing of them is in this repository).

```
dotnet build -c Release -p:ValheimDir="<Steam>\steamapps\common\Valheim" -p:ProfileDir="<profile folder with BepInEx\>" -p:DeployToProfile=false
```

This writes `bin\WildFauna.dll` and the package `bin\WildFauna-<version>.zip`. How the code is organised, the test
tools (`tools/`) and the Blender model pipeline (`art/`) are described in [DEVELOPMENT.md](DEVELOPMENT.md).

## Created and tested with the help of AI

This mod – code, models and textures – was created and tested with the help of AI. The models were built from
scratch after photos of the real animals; no photo and no third-party asset is part of the mod.

## License

[MIT](LICENSE)

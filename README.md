# Neighbourhood Creator

A neighbourhood map editor for **The Sims 1**. It draws the map exactly as the game's 800x600 isometric neighbourhood
view shows it, so what you build is what the finished background looks like.

- Terrain sculpting, ground painting with the game's lot swatches, roads, rivers and lakes
- Lots placed by the game's rules, with a preview of how each lot will look in the game
- The game's plants, textured props for every region and your own OBJ models, with a Blender-style gizmo
- Game-accurate 800x600 bake (BMP, JPG, PNG) with the water animation frames, or straight to the clipboard
- Flat starting maps for every neighbourhood and the finished Unleashed home map

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Git LFS](https://git-lfs.com): run `git lfs install` before cloning (or `git lfs pull` after)
- macOS or Windows with OpenGL 4.1

## Build and run

```sh
dotnet run --project src/NeighbourhoodCreator.Editor            # add -- --demo for the Old Town map
dotnet test tests/NeighbourhoodCreator.Core.Tests
dotnet publish src/NeighbourhoodCreator.Editor -c Release -r win-x64   # native build (or osx-arm64)
```

Pushing a tag builds the Windows x64 version and publishes it as a GitHub release.

## Controls

On macOS use Cmd where Ctrl is listed.

| Key | Action |
|---|---|
| `1`-`8`, `Esc` | Tools (Select, Lots, Roads, Sculpt, Paint, River, Decorate, Props); `Esc` back to Select |
| `Shift` + drag | Alternate action (erase, lower, remove) |
| `[` / `]` | Brush or lot size (`Shift`: softness or size preset) |
| `G`, `R`, `X` / `Y` / `Z` | Grab, rotate, axis lock for the selected prop (`G` twice drops it to the ground) |
| `Ctrl+C` / `Ctrl+V` | Copy / paste a prop |
| `Ctrl+Shift+C` | Copy the map image |
| `Ctrl+Z` / `Ctrl+Shift+Z`, `Ctrl+S`, `Ctrl+O` | Undo / redo, save, open |
| Wheel, right drag | Zoom, pan |
| `C`, `F` | Free camera (`WASD` to fly), frame the map |

## Map files

`.nhood` files are zip archives: `neighbourhood.json` (settings, roads, lots, plants and props), `heights.f32`
(terrain), `materials.u8` (paint weights) and `models/` (imported OBJ models).

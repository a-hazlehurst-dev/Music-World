# Music World

A top-down 2D game built with Unity (Universal Render Pipeline, 2D).

This repo starts with only the Git setup and folder layout. The Unity project files
(`Packages/`, `ProjectSettings/`, the template's own assets) are created by the Unity
editor on your PC, following the steps below.

## What you need

- [Unity Hub](https://unity.com/download) with the latest **Unity 6 LTS** editor installed
  (Hub > Installs > Install Editor, pick the version marked LTS).
- [Git](https://git-scm.com/downloads) and [Git LFS](https://git-lfs.com/).
  Run `git lfs install` once on your machine.
- An IDE: Visual Studio, VS Code (with the Unity extension) or JetBrains Rider.

## One-time setup: create the Unity project in this repo

Unity Hub won't create a project inside a folder that already has files in it, so we create
it next to the repo and then move it in.

1. **Clone the repo**
   ```bash
   git lfs install
   git clone https://github.com/a-hazlehurst-dev/music-world.git
   ```
2. **Create the project in Unity Hub**
   - Hub > Projects > **New project**.
   - Editor version: the Unity 6 LTS you installed.
   - Template: **Universal 2D** (the 2D URP template, sometimes labelled "2D (URP)").
   - Project name: `MusicWorld-temp`. Location: the same parent folder as the clone.
   - Click **Create project**, wait for the editor to open, then **close Unity**.
3. **Move the project into the repo.** Copy everything from `MusicWorld-temp/` into
   `music-world/` (this repo): `Assets/`, `Packages/`, `ProjectSettings/` and anything else.
   When asked, merge the `Assets` folder. Then delete `MusicWorld-temp/`.
   The `Library/` folder can be skipped; Unity rebuilds it.
4. **Open it**: Hub > Projects > **Add** (Add project from disk) > pick the `music-world` folder.
5. **Check editor settings** (these are Unity's defaults, but worth confirming):
   - Edit > Project Settings > Editor > Asset Serialization Mode: **Force Text**.
   - Version Control Mode: **Visible Meta Files**.
6. **Commit** the generated project:
   ```bash
   git add .
   git commit -m "Create Unity 2D URP project"
   git push
   ```
   `git status` should never show `Library/`, `Temp/`, `Logs/` or `UserSettings/`.
   If it does, the `.gitignore` isn't at the project root.

## Play the prototype

The first playable prototype is the core busking loop, built from placeholder shapes.
The design is in [docs/GDD.md](docs/GDD.md).

1. Open the project in Unity and wait for scripts to compile.
2. In the menu bar, choose **Music World > Create Busking Scene**. This creates and opens
   `Assets/_Project/Scenes/Busking.unity` (an empty scene with one `Game` object that has the
   `GameBootstrap` component) and adds it to the build settings.
3. Press **Play**, pick the style your busker knows (click a card to hear it), then click a
   **Town Hall** on the town map (open Mon-Fri 09-17, Sat 10-13) and buy a permit for a venue and
   hour. Back on the map, click that venue, read the permit and click **Set up**. Click the ground where
   you want to play (or keep the usual pitch), then click **Start the set**. When the set
   ends you're straight back on the map with a summary.
4. Go home to buy lessons and upgrades to learn the other styles, then switch style with the
   buttons at the bottom or keys **1-4**.
   You'll hear the busker's guitar change. Turn the backing music on or off with the **Music** button (top right) or **M**, and the attack sounds (melody notes, crits, Power Chord) with the **Effects** button or **N**.

Everything (camera, street, busker, UI) is created at runtime by `GameBootstrap`, so the
scene itself stays tiny. Scripts live in `Assets/_Project/Scripts/`.

## Folder layout

All of our own content lives under `Assets/_Project/` so it stays separate from the
template's files and from any Asset Store or third-party packages.

```
Assets/
  _Project/
    Animations/          Animation clips and Animator controllers
    Audio/
      Music/             Songs, loops, stems
      SFX/               Sound effects
    Fonts/
    Materials/
    Prefabs/             Player, enemies, pickups, instruments, etc.
    Scenes/              Game scenes (Boot, MainMenu, World...)
    ScriptableObjects/   Data assets (songs, items, level config)
    Scripts/
      Music/             Rhythm, beat tracking, audio logic
      Player/            Movement and input
      UI/
      World/             Map, NPCs, interactions
    Sprites/             Characters, props, UI art
    Tilemaps/
      Palettes/          Tile Palette assets
      Tiles/             Tile assets
    UI/                  UI Toolkit / Canvas assets
```

The `.gitkeep` files only exist so Git keeps the empty folders. Delete them once a folder
has real content if you like.

## Git LFS

`.gitattributes` sends binary files through Git LFS: images (`.png`, `.psd`, `.aseprite`...),
audio (`.wav`, `.mp3`, `.ogg`...), video, models, fonts and archives. Unity's text assets
(`.unity`, `.prefab`, `.asset`, `.meta`...) stay as normal text so they can be diffed.

GitHub's free plan includes limited LFS storage and bandwidth, so keep an eye on
large audio files (Settings > Billing on GitHub shows usage).

### Optional: Smart Merge for scenes and prefabs

Unity ships a merge tool for its YAML files. To use it, add this to your global git config
(adjust the path to your Unity install):

```ini
[merge "unityyamlmerge"]
    name = Unity SmartMerge
    driver = '<Unity install>/Editor/Data/Tools/UnityYAMLMerge' merge -p %O %B %A %A
    recursive = binary
```

On Windows the tool is at `C:\Program Files\Unity\Hub\Editor\<version>\Editor\Data\Tools\UnityYAMLMerge.exe`.

## Working with Claude / MCP (optional)

You don't need an MCP server to build this game: Claude can write C# scripts and edit
files in this repo directly. An MCP server only adds the ability for an AI assistant to
drive the open Unity editor (create GameObjects, read the console, run play mode).
Unity offers an official MCP server as part of its Unity AI beta; see
[Unity AI: how to get started with MCP](https://unity.com/blog/unity-ai-mcp-how-to-get-started).

# Dispatch Yard

A small original Unity 2022.3.62f2 prototype. The player walks through a dispatch room, picks up a filter and a cell, and delivers them to a locker. The pickup, fir, and bench meshes are the original assets from the repo’s native Nightshift Market project. No Schedule I payload is included.

## Play in the Editor

Open this directory using an activated Unity **2022.3.62f2** Editor. The first interactive import generates the Dispatch Yard scene. Use **Nightshift → Generate and Validate Dispatch Yard** if the scene has not opened. Press Play.

- **Editor**. WASD moves, right mouse drag looks, Shift runs, Space jumps, F interacts, Tab opens the bag, and Escape opens settings.
- **Touch**. Drag the left half to move and the right half to look. Aim at an item within reach and tap **Use**. Tap **Bag** to check what you picked up. Deliver both items to the dispatch locker. Look sensitivity is adjustable.

The generator imports the original mesh data into saved Unity Mesh and Material assets. It checks the scene’s dependency list and three interactable references before export. Generated files live under `Assets/Generated`.

## Validation and iOS export

Before starting the Editor, run the inventory and model checks from the repository root.

```sh
dotnet run --project UnityIOSPrototype/Checks/YardChecks.csproj -c Release
python3 UnityIOSPrototype/Checks/check_models.py
```

The optional API reference check compiles the exact prototype source against an installed Editor’s assemblies without requiring activation.

```sh
dotnet build UnityIOSPrototype/Checks/YardApiCheck.csproj -c Release \
  -p:UnityEditorRoot=/path/to/2022.3.62f2/Editor -p:DefineConstants=UNITY_IOS
```

With iOS Build Support installed and Unity activated, the export command is:

```sh
/path/to/Unity -batchmode -nographics -quit \
  -projectPath /absolute/path/to/UnityIOSPrototype -buildTarget iOS \
  -executeMethod Nightshift.UnityYard.Editor.PrototypeBuild.ExportIOS \
  -yardExportPath /absolute/path/to/DispatchYardXcode -logFile -
```

The build code selects landscape, iOS 16 or later, Metal, IL2CPP, and ARM64. GitHub Actions checks for a configured GameCI Unity license before trying the export. A successful export supplies an actual Xcode project to the macOS job. That job builds for a generic ARM64 iPhone and creates an unsigned IPA. For installation, archive the generated project with an Apple team, certificate, and device-compatible provisioning profile.

## Verification status

The exact Unity Editor and iOS module were installed in the Linux environment. C# compiled for both Editor and iOS preprocessor configurations against that Editor’s assemblies with zero warnings and errors. The standalone inventory checker passed 83 states, and all three model files matched their original repo copies and passed geometry validation.

The Editor started but exited with `No valid Unity Editor license found. Please activate your license.` Asset import inside the Editor, scene execution, Xcode export, native target compilation, signing, and device interaction are pending activation.

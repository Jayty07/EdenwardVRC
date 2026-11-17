# EdenwardVRC

Edenward is a co-op action RPG built as one PC-only VRChat world, with UdonSharp. This repository holds its Unity project and code.

## Layout

| Path | What it holds |
| --- | --- |
| `Assets/Edenward/` | The game's own code and, later, its art. `Assets/Edenward/README.md` describes the code and its tests. |
| `Tools/` | Reference scripts that the in-world tests are checked against, and `Tools/cine`, which holds the opening cinematic's shot list, its preview renderer and the bake to Unity. None of it is part of the Unity project. |
| `Packages/`, `ProjectSettings/` | The Unity project's own files, once the project is added. |

## Putting the Unity project here

The Unity project belongs at the root of this repository, so that `Assets`, `Packages` and `ProjectSettings` sit beside this file.

1. In the VRChat Creator Companion, create a World project. It uses Unity 2022.3.22f1.
2. Close Unity. Copy the project's `Assets`, `Packages` and `ProjectSettings` folders into your clone of this repository. Leave `Library` behind, because Unity rebuilds it.
3. In the Creator Companion, choose Add Existing Project and pick the clone's folder.
4. Open the project, let it import, then commit and push. Commit the `.meta` files that Unity creates: they keep every reference to a script or an asset intact.

The `.gitignore` here keeps Unity's rebuilt folders out of the repository.

## How code arrives

Code comes in numbered drops, pushed straight to `main`, each with its tests listed in `Assets/Edenward/README.md`. The code is written without a Unity compiler, so the first import of a drop is its first compile. Console errors, copied as text, are the fastest way to get a fix.

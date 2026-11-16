# Edenward code, drop 1

15 November 2026. The foundation the design document puts first: the save layer, the core maths, an in-world self-test and the cutscene station test.

**Status: not yet compiled.** I have no Unity or C# compiler where I work. The algorithms are checked against a Python reference (`Tools/ew_reference.py`), and the C# is reviewed by hand and by a lint for UdonSharp's limits. The first import may still show compile errors. Send me the Console text and I will fix them.

## What is in it

| File | What it does |
| --- | --- |
| `Scripts/Core/EwBytes.cs` | Packs numbers and bits into byte arrays |
| `Scripts/Core/EwSipHash.cs` | The seal's hash: SipHash-2-4 with a 128-bit tag, usable over several frames |
| `Scripts/Core/EwXp.cs` | The experience curve and rested experience from section 11 |
| `Scripts/Core/EwGeo.cs` | Hit tests for the four telegraph shapes from section 10 |
| `Scripts/Save/EwSave.cs` | The save record layout from section 22, with its field accessors |
| `Scripts/Save/EwSaveStore.cs` | Loads, checks and writes the local player's save |
| `Scripts/Dev/EwSelfTest.cs` | Runs 73 checks inside Udon and times one seal |
| `Scripts/Dev/EwSaveDevPoke.cs` | A throwaway object that adds experience, to test saving |
| `Scripts/Cutscene/EwCutsceneStationTest.cs` | The milestone 1 test of the dance-world station method |

The first five are static helper classes and need no setup. The last four are behaviours that go on objects.

## Requirements

- Unity 2022.3.22f1, the version VRChat's documentation lists as current.
- A world project made with the VRChat Creator Companion, with the Worlds SDK (3.10.x at the time of writing).

## Install

1. Put the Unity project at the root of this repository, as the repository's own README describes, and pull the latest `main`. The code is then already under `Assets/Edenward`.
2. Wait for Unity and UdonSharp to compile. Copy any red Console errors to me as text.
3. If UdonSharp reports that a behaviour script has no program asset, make one: right-click the script's folder, choose Create > VRChat > Udon > Udon C# Program Asset, and set its Source Script to the script.

Each test below can show its result in the world. Add a world-space Canvas with a legacy UI Text (GameObject > UI > Legacy > Text) and drag the Text into the script's Output field. Without it, results go to the Console and the VRChat log.

## Test 1: the self-test

It checks that Udon computes the same values as the reference, and it measures what one seal costs.

1. In an empty test scene, add an empty object and put `EwSelfTest` on it.
2. Press Play. One second later the Console should show:
   `[Edenward self-test] 73 passed, 0 failed. One seal of a character record took N ms in this client.`
3. Run it again with Build & Test, because the time in the real client is the one that counts. To run it again in the world, give the object a collider and interact with it.

Please send me the line from the editor and from the VRChat client, on the laptop and on the Index PC. A failure lists the names of the checks that failed.

## Test 2: saving

1. Add an empty object with `EwSaveStore`.
2. Add a cube with `EwSaveDevPoke`. Drag the store into its Store field, and add the cube to the store's Listeners list.
3. Press Play. The Console should show `[EwSave] Ready. account new, character 0 new, character 1 new, character 2 new`.
4. Click the cube a few times. Two clicks reach level 2, and a level up is written about two seconds later.
5. Leave Play and press it again. The Console should now show `character 0 ok`, and the cube should report the level you reached. If it shows `new` again, the editor did not keep the data between sessions: check ClientSim's persistence settings, or run this test with Build & Test.

Nothing is written until something marks a record as changed. Routine changes are written 30 seconds later, urgent ones after 2 seconds, and never more often than every 5 seconds.

## Test 3: the cutscene station

This is the milestone 1 test from section 13. It needs Build & Test, because the editor has no avatar to animate.

1. Make an empty object where the player should stand. Add a Box Collider set as a trigger, a VRC Station and `EwCutsceneStationTest`.
2. Set the station: Player Mobility to Immobilize, Seated off, Disable Station Exit on, Can Use Station From Station off, and both player locations to the object itself.
3. Make an Animator Controller for the station with two states:
   - **Clip:** any humanoid clip a few seconds long. Add the state behaviour VRC Animator Tracking Control, with every body part set to Animation.
   - **Restore:** an empty clip of 0.2 seconds, with VRC Animator Tracking Control set to Tracking for every part. Add a transition from Clip to Restore with Exit Time 1 and no condition.
4. Assign the controller to the station. On the script, set Scene Seconds to the clip's length plus half a second.
5. Build & Test, interact with the object, and watch. Jump skips the scene.
6. Repeat on desktop and in VR with five avatars: an ordinary humanoid, a very small one, a very large one, one with unusual proportions, and one that is not humanoid.
7. For a second pass in VR, add VRC Animator Temporary Pose Space to the Clip state and note whether your view drops to the head's height.

The tracking-control behaviour belongs to the Avatars SDK. If Add Behaviour does not list it in a world project, add the VRChat SDK - Avatars package to the project in the Creator Companion. I could not confirm that step from here, so tell me if the Companion refuses.

After each run the script reports whether the view rode the animated head or stayed with your own, how low the head and the view went, and whether tracking came back one second after the exit. Please send me those reports with a note of which avatar each was.

## The save layout

Four fixed-size records, each in its own PlayerData key as a byte array. Each starts with a 12-byte header (kind, version, write counter, time of the last write) and ends with a 16-byte seal.

| Record | Key | Size |
| --- | --- | --- |
| Account | `ew1_a` | 1,024 bytes |
| Character slots 0 to 2 | `ew1_c0`, `ew1_c1`, `ew1_c2` | 1,660 bytes each |

That is 6,004 bytes in all, against VRChat's limit of 100 KB. The character record follows the block sizes in section 22. Blocks that no system uses yet stay zero.

## Things to know

- **The seal key in `EwSave.cs` is a development key.** This repository is public, so the key is public too. Before the first build that real players use, the key has to change and move out of public view.
- **Backup copies are off.** Any change to PlayerData sends all of a player's PlayerData again, so a second copy of every record would double each write. The switch is on the store.
- **A failed seal never deletes anything.** The record loads marked as unverified, and the flag stays in the record.
- **A record from a newer build is never overwritten.** The session then runs on a fresh record that is not saved.
- **The plausibility rules are a first set.** They cover levels, tier points, grid points, faction and origin. Items, quests and currencies join them when those fields exist.

## What comes next

1. The data schemas and the network and authority specification, which milestone 1 lists before any combat code.
2. The balance table loader, with the baked copy as the fallback.
3. The proving ground: the Gunslinger's action set, casting, the telegraph pool, hit tests against a training dummy and the personal combat meter.

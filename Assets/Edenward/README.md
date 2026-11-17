# Edenward code

- **Drop 1, 15 November 2026.** The foundation the design document puts first: the save layer, the core maths, an in-world self-test and the cutscene station test.
- **Drop 2, 16 November 2026.** A first prototype of the opening cinematic, Cutscene 01 of Episode 0: the whole screenplay as a blockout that plays on a cutscene screen. See Test 4.
- **Drop 3, 16 November 2026.** The animated prologue, "A Brief History of Terrible Decisions", at the start of the cinematic, and a choice of cuts in the player. See Test 4.

**Status: not yet compiled.** I have no Unity or C# compiler where I work. The algorithms are checked against Python references (`Tools/ew_reference.py`, `Tools/cine/check_player.py`), and the C# is reviewed by hand and by a lint for UdonSharp's limits. The first import may still show compile errors. Send me the Console text and I will fix them.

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
| `Scripts/Cutscene/EwCinePlayer.cs` | Plays a blockout cinematic on the cutscene screen, with a live camera on a hidden set |
| `Scripts/Cutscene/EwCine01Data.cs` | The baked shot list of Cutscene 01. Generated: do not edit by hand |
| `Editor/EwCine01Builder.cs` | The menu item that builds the cinematic prototype in the open scene |
| `Editor/EwCine01Build.cs` | The blockout sets as lists. Generated: do not edit by hand |
| `Editor/EwProgramAssets.cs` | The menu item that creates missing Udon program assets |

`EwBytes`, `EwSipHash`, `EwXp`, `EwGeo`, `EwSave` and `EwCine01Data` are static helper classes and need no setup. `EwSaveStore`, `EwSelfTest`, `EwSaveDevPoke`, `EwCutsceneStationTest` and `EwCinePlayer` are behaviours that go on objects. The `Editor` scripts only run in the Unity editor.

## Requirements

- Unity 2022.3.22f1, the version VRChat's documentation lists as current.
- A world project made with the VRChat Creator Companion, with the Worlds SDK (3.10.x at the time of writing).

## Install

1. Put the Unity project at the root of this repository, as the repository's own README describes, and pull the latest `main`. The code is then already under `Assets/Edenward`.
2. Wait for Unity and UdonSharp to compile. Copy any red Console errors to me as text.
3. Choose **Edenward > Create missing Udon program assets** in Unity's menu bar. UdonSharp needs one program asset beside every behaviour script, and scripts from this repository arrive without them. If the menu item does not appear or fails, make each one by hand: right-click the script's folder, choose Create > VRChat > Udon > Udon C# Program Asset, and set its Source Script to the script.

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

## Test 4: the opening cinematic prototype

Cutscene 01 of your screenplay, The Last Garden, as a blockout: every scene staged with simple shapes, every spoken line as a subtitle, sound and music as written notes. It opens with your animated prologue, "A Brief History of Terrible Decisions", staged as flat cut-out shapes on a parchment wall. It plays the way section 13 of the design document describes a screen cinematic. A live camera films a hidden set, and the picture shows on a screen in front of the player, who stays free to move.

All the shots sit on one timeline, and the player plays a cut of it:

| Cut | What it plays | Length |
| --- | --- | --- |
| 0 | The prologue, then the battle. The prologue's last page cuts straight to the battlefield, so this cut leaves out the six lights, the descent to Feronia, the fleets, Rook's camp and Voss's bastion | 5 minutes 50 seconds |
| 1 | The prologue, then the whole original | 9 minutes 31 seconds |
| 2 | The original alone, as in drop 2 | 7 minutes 23 seconds |
| 3 | The original's short cut, as in drop 2 | 4 minutes 54 seconds |

Cut 0 is the one the component starts with. Which cut the game should use is your decision: see the questions below.

1. Open a test scene that has the VRCWorld prefab, as any VRChat scene does, so that ClientSim gives you a player to walk and click with. Unity's default Directional Light is enough: the blockout is lit by the scene's own sun and ambient light.
2. Choose **Edenward > Build opening cinematic prototype**. It makes one object, `EwCine01`, at the origin: a pedestal, a screen 4 m wide, and a stage 500 m below that stays switched off until the cinematic plays. The stage holds 3,916 objects in nine sets. The 80 materials and the render texture go to `Assets/Edenward/Generated/Cine01`. If the scene already has `EwCine01` from drop 2, the menu item offers to replace it: accept, because the old objects do not match the new shot list.
3. Press Play and interact with the pedestal. The screen names the cut that is chosen, then moves in front of you and plays it. Interact with the pedestal again to skip. To watch without walking up to it, tick Play On Start on the component first.
4. Leave Play, set Cut to 1 on the component, and watch that one too.
5. Try it with Build & Test, on desktop and in a headset.

The `EwCinePlayer` component on `EwCine01` has these settings:

| Setting | What it does |
| --- | --- |
| Cut | Which cut to play, from 0 to 3, as in the table above |
| Start At | Starts this many seconds into the chosen cut, to check a late shot quickly |
| Play On Start | Starts by itself one second after the world loads |
| Place In Front, Screen Distance | Moves the screen in front of the player when the cinematic starts |
| Show Slate | Shows the shot number, the time within the cut and what the shot is meant to show |
| Show Notes | Shows the notes at the top left: sound and music cues, transitions, and the prologue's page headings |
| Listeners | Behaviours that receive `_OnCinematicEnd` when it ends or is skipped |

Please tell me:

- any Console errors, as text;
- which cut the game should use: 0, 1, or something between them, such as the prologue followed by Rook's camp and Voss's bastion;
- whether the picture and the words show on the screen, and whether the subtitles are readable in the headset;
- whether the prologue's signs and stamps read correctly. They are 3D text in Unity's built-in font, so their size can differ a little from the preview video;
- the frame rate while it plays, on the laptop and on the Index PC. The live camera is a second render;
- whether the screen's size and distance feel right in VR.

If Unity reports that `EwCine01Builder` cannot find `AddUdonSharpComponent`, the builder still makes everything else once that line is removed. Add the `EwCinePlayer` component to `EwCine01` by hand in that case.

### Changing the cinematic

The shot list is not edited in Unity. It lives in `Tools/cine/cine01.py` and, for the prologue, `Tools/cine/prologue.py`: the sets, a camera move for each of the 128 shots, the movement, the subtitles, the notes and the cuts. `Tools/cine/shotlist.md` is the same list to read, and `Tools/cine/README.md` explains how the prologue's flat pictures are made.

```
cd Tools/cine
python3 render.py sheet sheet.png     # two frames per shot, to check framing
python3 render.py frame 123.4 f.png   # one frame at a time in seconds
python3 bake.py                       # write the C# that Unity reads
python3 check_player.py               # check the player's logic against the reference
```

Then build the prototype again from the menu. The tools need Python 3 with numpy and Pillow, and ffmpeg for video. I can make these changes for you: say which shot and what should change.

### What the prototype leaves out

- **Sound.** There is no audio yet. The notes on the screen mark where the screenplay calls for it. The prologue's narrator is subtitles only.
- **Art and acting.** People are blocks and capsules, and nothing is animated beyond sliding, turning and growing.
- **The prologue's drawing.** Your script asks for hand-drawn ink animation. The blockout shows where each gag sits and how long it has, with cut-out shapes. The Ashcloak insignia in it is a stand-in, because the faction crests are not drawn yet.
- **The save.** The design has the save record which cutscenes a player has seen. The player does not write that flag yet.
- **Finding the screen.** The arrow that points to the screen, and the setting that moves the screen beside the speaker, are not built.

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

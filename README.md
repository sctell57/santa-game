# santa-game: Evil Santa Co-op (prototype)

Online co-op party game: 2 to 4 elves carry wobbly presents to the sleigh while Evil Santa steals and smashes them.
Unity 6 LTS, URP, Netcode for GameObjects with Unity Lobby + Relay (Steam invites layered on for PC), gamepad first, sized to run on Switch-class hardware.

This repo is the 8-week graybox prototype. **Week 1 goal: one elf that feels good to move around alone.**

**Camera (Dec 2026):** first person, from the eyes of a 0.55 m elf (44 cm off the floor). Look at things and press Interact to use them; a dot in the middle of the screen turns orange when you can. Your own body only casts a shadow. To go back to the orbiting camera, set `FirstPersonCamera` to false in `GrayboxBuilder.cs` and rebuild the level.

**Tone (Dec 2026):** the game is creepy. A Christmas house at night seen from the floor: elves are 0.55 m tall (knee height to a human), Evil Santa is about 2.2 m, rooms are built at real human scale with slightly oversized furniture. See the Art Style Guide.

## First-time setup (about 15 minutes)

The repo holds only our own files; Unity generates the rest. You need the latest **Unity 6 LTS** in Unity Hub and **Git LFS** (`git lfs install`, once per machine).

1. In Unity Hub, create a new project from the **Universal 3D** template, called `EvilSantaCoop`. Close Unity.
2. Turn that folder into this repo, in a terminal inside the project folder:
   ```sh
   git init
   git lfs install
   git remote add origin https://github.com/sctell57/santa-game.git
   git fetch origin
   git checkout -t origin/main     # or the week-1 branch until it is merged
   ```
   If git refuses because of an untracked file with the same name (usually `.gitignore`), delete that file and run the checkout again.
3. Open the project in Unity. In the menu bar, run in order:
   - **Evil Santa > 1. Install Week 1 Packages** (Input System, Cinemachine 3, Netcode for GameObjects, Multiplayer Play Mode). If Unity asks to enable the new Input System and restart, click **Yes**.
   - **Evil Santa > 2. Build Level 1 - Elf Jail**. This also applies the style guide render settings.
4. Open `Assets/_Game/Scenes/Level_01_ElfJail` and press Play.
5. Commit the Unity-generated folders once: `git add -A && git commit -m "Add Unity project settings"` (adds `ProjectSettings/`, `Packages/`, and every `.meta` file; always commit `.meta` files with their assets).

Menu items 2 and 3 only appear after the packages are installed. That's on purpose: the game scripts only compile once Input System, Cinemachine 3 and URP are present, so a fresh project never opens full of errors.

## Controls

| Action | Gamepad | Keyboard and mouse |
|---|---|---|
| Move | Left stick | WASD / arrows |
| Look | Right stick | Mouse (click to capture, Esc to free) |
| Sprint | LT | Left Shift |
| Jump | A / Cross | Space |
| Grab (hold) | RT | Left mouse |
| Throw while holding | RB or X / Square | Right mouse or F |
| Interact (search, pick a lock, take, read) | Y / Triangle (hold for search and locks) | E |
| Flashlight on/off | D-pad up | Q |
| Respawn | D-pad down | R |
| Hide controls | View / Select | Tab |

Hold grab and walk into a present to scoop it up. Let go to drop it. Throw goes where the camera points.

## Level 1: Elf Jail

Built from Stephen's drawing by **Evil Santa > 2. Build Level 1 - Elf Jail** (`Scripts/Editor/GrayboxBuilder.ElfJail.cs`). One room at night, 10 x 12 m with a 3 m ceiling (1 unit = 1 m). The drawing's top is +Z, its right side is +X.

1. **Cell (top left).** You start locked in with elves in bad shape (plus a neighbour cell you can't reach, one elf just standing at the bars). Hold Interact to search 5 spots: three elves, the cot and the bucket. Two hold lockpick parts. With both, hold Interact on the cell door to pick the lock. A checkpoint sits just outside the door.
2. **Toy floor.** About 30 toys (balls, blocks, fallen soldiers, rubber ducks, jack-in-the-boxes). Touching one, or anything landing hard, squeaks or rattles and sends out a noise. Toys are grabbable, so you can throw one as a distraction.
3. **Record table** (0.78 m, needs the books and the chair to climb). Two flashlights, a candle and your criminal record (redacted, "NAUGHTY", sentenced to exile in the Arctic). Putting the record down makes the little door's bells jingle and the security guard elf walks in.
4. **Tall sideboard (right wall, under the moonlit window).** 1.05 m tall. Climb the crate, then the pulled-out drawer, then the top. The key is on top.
5. **Little door (bottom centre).** An elf-sized door cut into the bottom of the big human door, with sleigh bells. The key opens it; crawl out to finish.

The guard walks a fixed patrol, comes to look at noises within about 6 m, and catches you if he sees you in his cone (about 4.5 m, shown by his cold "vision" light) or bumps into you. Caught means back to the checkpoint. If you grab the key before reading the record, the guard comes in then instead, so he always shows up before you leave.

Level scripts live in `Scripts/Level/`: `Interactable` (base), `ElfInteractor`, `ElfInventory`, `Searchable`, `ItemPickup`, `LockedDoor`, `ReadableRecord`, `NoisyToy` + `NoiseSystem`, `GuardElf` + `GuardEntrance`, `Checkpoint`, `LevelExit`, `LightFlicker`, and `ProceduralSfx` (placeholder squeaks, bells and clicks generated in code). `UI/LevelHud` shows prompts, messages, the record and a NOISE flash. All local, single-player placeholders; they move to the host in Week 2.

## What's in Week 1

```
Assets/_Game/
  Scripts/
    Player/    ElfInput, ElfMotor, ElfGrabber, ElfCameraRig, ElfTuning
    Gameplay/  Grabbable, SurfaceProperties (ice)
    UI/        ControlsHint (playtest overlay, throwaway)
    Editor/    GrayboxBuilder, StyleGuideRenderSettings
    Setup/     PackageInstaller (works before packages exist)
  (generated by the builder) Art/Materials, Prefabs, Scenes, Settings
Assets/ThirdParty/   bought packs go here, never in _Game
```

- **Elf**: Rigidbody capsule, 0.55 m tall like the style guide (it was 1.1 m in Week 1; the builder resets an old ElfTuning to the small-elf numbers once). Camera-relative movement, sprint, jump with coyote time and input buffering, short hops when you let go of jump, heavier falls, slides on ice.
- **Grab and throw**: presents hang on a soft spring so they wobble and swing; heavy ones slow you down and lag behind; throws spin.
- **Camera**: Cinemachine 3 Third Person Follow with wall avoidance, on a pivot that's separate from the elf (so the Week 3 ragdoll can't spin it).
- **Graybox village** (removed Dec 2026): replaced by Level 1 - Elf Jail. If you built it before, `Level_Village_Graybox` and the `VP_Global_Day` profile can be deleted.
- **Look**: palette colors, indoor-night lighting, fog and Global Volume values (`VP_Global_Night`) from the Art Style Guide. The render settings tool sets the PC URP asset to the guide's values (Forward+, 25 m shadows, shadowed lamp lights, tight SSAO) and the Mobile one to a lighter Xbox Series S preset (0.75 render scale, MSAA 2x, 1024 shadows, no SSAO). Switch quality levels in Edit > Project Settings > Quality to compare.

## Tuning the feel

Select `Assets/_Game/Settings/ElfTuning` while playing and change numbers live. Because it's an asset, **Play Mode changes are kept** when you stop. Good first knobs: `walkSpeed`, `groundAcceleration`, `jumpHeight`, `fallGravityMultiplier`, `holdSpring` and `holdDamping` (lower damping = more wobble), `throwSpeed`.

## Ready for Week 2

Gameplay reads an `ElfCommand` struct instead of devices, grabbing goes through one `TryGrab` method (it becomes a host-confirmed request), and the camera binds at runtime, so networked elves can reuse these scripts.

## Week 1 checklist still on you

- Download 8 to 10 Mixamo animations (idle, walk, run, jump, fall, get-up, carry, throw, wave) into `Assets/_Game/Art/Animations/` (FBX for Unity, without skin except one).
- 15-minute playtest with a friend at the end of the week. Exit test: moving around is fun alone.

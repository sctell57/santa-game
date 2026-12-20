# santa-game: Evil Santa Co-op (prototype)

Online co-op party game: 2 to 4 elves carry wobbly presents to the sleigh while Evil Santa steals and smashes them.
Unity 6 LTS, URP, Netcode for GameObjects 2.x (host-client) with Unity Relay sessions (Steam invites layered on for PC later), gamepad first, sized to run on Xbox Series S.

**Co-op (Dec 2026):** 2 to 4 players online. Every level is designed for co-op, with moments that need a friend (Level 1: boosting each other up to the key). See "Playing co-op" below.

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
   - **Evil Santa > 1. Install Packages** (Input System, Cinemachine 3, Netcode for GameObjects 2.x, Multiplayer Play Mode, Multiplayer Services for Relay). If Unity asks to enable the new Input System and restart, click **Yes**.
   - **Evil Santa > 2. Build Level 1 - Elf Jail + Great Hall**. This also applies the style guide render settings.
4. Open `Assets/_Game/Scenes/Level_01_ElfJail`, press Play and click **Host LAN**.
5. Commit the Unity-generated folders once: `git add -A && git commit -m "Add Unity project settings"` (adds `ProjectSettings/`, `Packages/`, and every `.meta` file; always commit `.meta` files with their assets).

Menu items 2 and 3 only appear after the packages are installed. That's on purpose: the game scripts only compile once Input System, Cinemachine 3, Netcode for GameObjects 2.x and URP are present, so a fresh project never opens full of errors.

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
| Brace for a boost (hold) | B / Circle | C or Left Ctrl |
| Respawn | D-pad down | R |
| Hide controls | View / Select | Tab |

Hold grab and walk into a present to scoop it up. Let go to drop it. Throw goes where the camera points.

## Playing co-op

Everyone has the level open behind a host/join menu (Netcode scene management is on, so joining players reuse the level they already have open). One player hosts, the others join; each gets their own elf (Elf 1 to 4, told apart by hat-tip colour: teal, gold, red, violet). A 5th player is turned away.

**Test on one PC (no account needed):**
1. Open **Window > Multiplayer > Multiplayer Play Mode** and tick **Player 2** (and 3, 4 if you like). Wait for the extra windows to finish loading the first time.
2. Press Play. In the main editor click **Host LAN**. In each Player window click **Join LAN** (address 127.0.0.1).
3. Esc frees the mouse; click into a window to control that elf.

**Online with friends (Unity Relay, join codes):**
1. Once per project: **Edit > Project Settings > Services**, sign in and link (or create) a Unity Cloud project. In the Unity Cloud dashboard for that project, open Multiplayer > Relay and turn it on (free tier covers our testing).
2. Host clicks **Host online game**. A 6-letter join code shows top right.
3. Friends type it under **Join online game**. For them to play outside the editor, make a build (File > Build Profiles > Build) and send it.

**Leaving:** Esc, then **Leave** in the top-right box. Leaving, or the host quitting, reloads the level to the menu.

**How it's split up (for later levels):**
- Your own elf runs on your machine (input, movement, grabbing) and sends its position (NetworkTransform in Owner mode), so moving never feels laggy. Other elves are kinematic puppets on your screen.
- The host owns the level: the guard's brain, doors, searched spots, pickups, the team's shared pockets (`TeamInventory`), and noise. Using something sends a request to the host, which checks it and tells everyone (`LevelNet` toasts, banners and sounds).
- Loose physics props (toys, presents) are simulated by whoever touched them last: bumping or grabbing one hands it to you, so pushes and throws feel instant.
- Design rule: any new level needs `PlayerSpawnPoints` (4 spots), a `Level Network` object, networked interactables (`AddNet<T>` in the builder), and at least one moment that needs two elves.

## Co-op boost

Hold **Brace** (C / B) to crouch and cup your hands; you can't move while bracing. A teammate who jumps while standing on you or right next to you jumps about 1.35 m instead of 0.6 m, with a little push forward. A hint line under the crosshair tells you when a boost is available. Tune it in `ElfTuning` (Co-op boost: `boostJumpHeight`, `boostForwardSpeed`, `boostRadius`).

## Level 1: Elf Jail

Built from Stephen's drawing by **Evil Santa > 2. Build Level 1 - Elf Jail + Great Hall** (`Scripts/Editor/GrayboxBuilder.ElfJail.cs`). The Great Hall is built into the same scene (see below). One room at night, 10 x 12 m with a 3 m ceiling (1 unit = 1 m). The drawing's top is +Z, its right side is +X.

1. **Cell (top left).** All of you start locked in with elves in bad shape (plus a neighbour cell you can't reach, one elf just standing at the bars). Hold Interact to search 5 spots: three elves, the cot and the bucket. Two hold lockpick parts, which go in the team's shared pockets. With both, anyone can hold Interact on the cell door to pick the lock. A checkpoint sits just outside the door (each player has their own checkpoint).
2. **Toy floor.** About 30 toys (balls, blocks, fallen soldiers, rubber ducks, jack-in-the-boxes). Touching one, or anything landing hard, squeaks or rattles and sends out a noise. Toys are grabbable, so you can throw one as a distraction.
3. **Record table** (0.78 m, needs the books and the chair to climb). Two flashlights, a candle and your criminal record (redacted, "NAUGHTY", sentenced to exile in the Arctic). Putting the record down makes the little door's bells jingle and the security guard elf walks in.
4. **Tall sideboard (right wall, under the moonlit window).** 1.05 m tall, nothing to climb: this is the co-op moment. One elf braces on the scuff marks, another runs in and jumps off their hands. The key is on top.
5. **Little door (bottom centre).** An elf-sized door cut into the bottom of the big human door, with sleigh bells. The key opens it. Behind it, a crawlspace and a short passage lead to a mouse hole into the Great Hall.

The guard walks a fixed patrol, comes to look at noises within about 6 m, and catches you if he sees you in his cone (about 4.5 m, shown by his cold "vision" light) or bumps into you. He watches every elf. Caught means the holding cell (see Jail rescue below). If you grab the key before reading the record, the guard comes in then instead, so he always shows up before you leave.

## Dev tools (editor and Development builds only)

- **F1: dev menu.** Teleport your own elf (jail spots, the boost sideboard, the mouse hole, Wick's Hideout, every wing door, the corner that starts Santa's footsteps, the window, the great door). Skip the jail: opens the cell and the little door and hands out the key and flashlights. Get yourself caught, free everyone in the cells, and pick where **every Play starts** (remembered; anything other than "The cell" skips the jail automatically).
- **F2: practice dummy.** Drops an always-bracing elf in front of you so you can test the boost alone. Press F2 again to remove it. Only you see it.

The menu frees the mouse while it's open. Scripts: `Level/DevTools`, `Player/DummyBracer`.

## Jail rescue, save points and team wipes

From the design doc's "Death, rescue and save points". Getting caught never ends the run.

- **Caught:** the screen goes black and you wake up in the **holding cell** (the cell next to the one you start in, with the creepy neighbours). Its door slams shut. Everyone gets "Elf 2 is back in the cells", the list of jailed elves shows top left, and your name tag says (jailed). Team pockets are shared, so nothing is lost. Guards ignore elves who are already locked up.
- **Rescue:** a free teammate sneaks back through the mouse hole and the little door and holds Interact on the holding cell door to **lift the latch** (1.5 s). Everyone inside is freed and respawns outside that cell from then on.
- **Alone:** a jailed elf can hold Interact on the door from inside to set pins one at a time, 12 pins x 15 s (about 3 minutes). Pins stay set if you let go.
- **The jail gets stricter:** each rescue adds a security level. The latch takes 1.25 s longer per level (up to 6 s) and lifting it is louder, so guards come to look. Saving resets it. (Extra guards and tripwires per level come later.)
- **Save points:** Wick's candles (hold Interact to light one, again to rest/save). One is just outside your starting cell, the main one is in Wick's Hideout. Autosaves: reaching the Great Hall ("Jailbreak") and first looking at the great door ("The Locked Door"). The level start counts as a save too.
- **Team wipe:** if everyone is in the cells at once, the bulb flickers out and the team wakes up at the last save. Pickups, searches and doors go back to how they were at that save; notes, lit candles and story beats are kept. Guards get 5 seconds' grace.

Tune it on the objects in the scene: `Holding Cell Door` (latch seconds, per-level increase, pins, seconds per pin) and `Level Network` (`JailSystem` noise, `SaveSystem` wipe delay). Scripts: `JailSystem`, `HoldingCellDoor`, `SaveSystem` (+ `ISaveState`, implemented by `ItemPickup`, `Searchable`, `LockedDoor`), `WickCandle`, `AutosaveZone`.

## The Great Hall (Act 1 hub, graybox)

Built by the same menu item (`Scripts/Editor/GrayboxBuilder.GreatHall.cs`). Not one big room: a long, narrow hallway at human scale (3 m wide, 4.5 m ceiling) that winds south from the jail, about 90 m end to end. The layout is the `HallMap` text grid at the top of that file (1 character = 1 m, like graph paper). Edit it and rebuild; walls, floors and ceilings follow it.

1. **A safe place.** No guards in the hall. A notice nailed at elf height says the hall isn't patrolled at night ("It does not need to be."). Candle sconces light the turns; the stretches between are dark.
2. **Mouse hole** in the north wall: where you come in from the jail. Autosave, "Jailbreak" complete. Wick's note is on the floor right there.
3. **Wick's Hideout:** the loose panel right of the mouse hole as you come in (scratched candle flame) sticks. **Two elves pull at once** (hold Interact within 2.5 s of each other) and it swings open into a room inside the wall: Wick's candle (main save point), his bench and cold forge, and a note explaining the three key parts.
4. **Six wing doors, deliberately out of unlock order** so the workshop feels non-linear: Wrapping Room (open) and Reindeer Stables (guard badge) by the mouse hole, Santa's Study (Nice List seal) in the middle, Kitchen and Bakery (ribbon rope) and Toy Assembly Line (open) on either side of a loop where the hallway splits around a block, and the Mail Room (rope and badge) near the end. Each door leaks a sound from its wing (`WingAmbience`) and shudders when Santa walks. None are built yet; Interact says what opens each one.
5. **Santa walks (unseen).** The first time anyone comes round the corner towards the Study, the green light under its door goes out and his footsteps cross behind the wall. Every player feels it at once: the camera jolts, dust falls, lanterns swing and doors rattle. Nothing can catch you. `SantaFootsteps.Play(from, to, steps, interval)` is reusable for a "run and hide" moment in a wing.
6. **On the way:** missing-elf posters (one readable), a WANTED poster for Wick, a window with snow and the moon outside, scrape marks far above the door frames, and a coat hook bolted much too high. Santa himself is never shown.
7. **Great exit door** after the last turn, in a tall entry space (8 m), between two candle sconces. Its brass lock has no keyhole, only three hollows (flame, buckle, key). Looking at it the first time finishes "The Locked Door" and autosaves. It stays locked; the Wick key (`ItemIds.WickKey`) will open it in the Act 1 finale.

Level scripts live in `Scripts/Level/`: `Interactable` (base), `ElfInteractor`, `TeamInventory`, `LevelNet`, `Searchable`, `ItemPickup`, `LockedDoor`, `ReadableRecord`, `NoisyToy` + `NoiseSystem`, `GuardElf` + `GuardEntrance`, `Checkpoint`, `HintZone`, `LevelExit` (unused since the Great Hall), `LightFlicker`, `SantaFootsteps` + `SantaWalkTrigger` + `ShakeSwing`, `WingAmbience`, and `ProceduralSfx` (placeholder squeaks, bells and clicks generated in code). `UI/LevelHud` shows prompts, messages, the record and a NOISE flash. Networking lives in `Scripts/Network/` (`SessionMenu`, the `OnlineSessions` hook) and `Scripts/Online/` (`RelaySessions`, its own assembly so LAN still works if Multiplayer Services is missing); the elf's networked side is `Player/ElfNetwork`.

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

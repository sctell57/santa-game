using System.IO;
using EvilSanta.Gameplay;
using EvilSanta.Level;
using EvilSanta.Player;
using EvilSanta.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace EvilSanta.EditorTools
{
    /// <summary>
    /// Level 1, "Elf Jail", from Stephen's drawing (top of the drawing = +Z, right = +X, 1 unit = 1 m).
    /// One human-sized room at night, 10 m x 12 m with a 3 m ceiling:
    ///   1. Start locked in a cell (top left) with elves in bad shape. Search their pockets, the cot
    ///      and the bucket for 2 lockpick parts, then pick the cell lock.
    ///   2. A floor scattered with toys. Bump one and it squeaks (noise).
    ///   3. A table (needs the chair to climb) with flashlights and your criminal record.
    ///      Putting the record down makes the little door's bells jingle and a guard elf walks in.
    ///   4. A tall sideboard on the right, under the moonlit window, with the key on top.
    ///      Co-op only: one elf braces, another jumps off their hands (the boost).
    ///   5. The key opens the little elf door in the big door, bottom centre: the way out, through a
    ///      crawlspace and a mouse hole into the Great Hall (GrayboxBuilder.GreatHall.cs).
    /// Jail rescue: the cell next to yours is the holding cell. Caught elves wake up in it and the team
    /// has to come back and lift the latch (JailSystem). Wick's first candle, outside your cell, is a save point.
    /// Co-op for 2-4 elves: every player spawns in the cell; level state (doors, pickups, toys,
    /// guard, team pockets) is synced by Netcode. Design rule: every level has moments that need a friend.
    /// </summary>
    public static partial class GrayboxBuilder
    {
        const string JailScenePath = Root + "/Scenes/Level_01_ElfJail.unity";

        // Room interior: x -5..5, z -6..6, ceiling at 3 m. Walls are 0.3 m thick, outside that.
        const float HalfX = 5f, HalfZ = 6f, Ceiling = 3f, Wall = 0.3f;
        const float CellFrontZ = 3.2f, BarHeight = 1.3f;

        [MenuItem("Evil Santa/2. Build Level 1 - Elf Jail + Great Hall", priority = 10)]
        public static void BuildElfJail()
        {
            if (File.Exists(JailScenePath) &&
                !EditorUtility.DisplayDialog("Rebuild Level 1 - Elf Jail + Great Hall?",
                    "This replaces Level_01_ElfJail, the Elf/Present prefabs and the NetworkManager in the scene. Your Volume profiles are kept, and so is ElfTuning unless it still has the old 1.1 m elf numbers.",
                    "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolders();
            StyleGuideRenderSettings.Apply();

            Mats mats = CreateMaterials();
            Phys phys = CreatePhysicsMaterials();
            var tuning = LoadTuning();
            VolumeProfile profile = LoadOrCreateNightVolumeProfile(Root + "/Settings/VP_Global_Night.asset");
            GameObject elfPrefab = CreateElfPrefab(mats, phys, tuning);
            CreatePresentPrefabs(mats, phys);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Moon comes in low through the window on the right wall (+X), over the key sideboard.
            SetupIndoorNightLighting(Quaternion.Euler(40f, -90f, 0f));

            var level = new GameObject("Level").transform;
            BuildRoomShell(level, mats);
            Pose[] spawns = BuildCells(level, mats, out JailParts jail);
            BuildToyField(level, mats, phys);
            ReadableRecord record = BuildRecordTable(level, mats);
            ItemPickup key = BuildKeySideboard(level, mats);
            LockedDoor exitDoor = BuildExitDoor(level, mats);
            BuildSetDressing(level, mats);
            GuardElf guard = BuildGuard(level, mats);
            BuildGreatHall(level, mats);

            var entrance = new GameObject("Guard Entrance (record or key triggers the guard)").AddComponent<GuardEntrance>();
            entrance.Configure(record, key, exitDoor, guard);

            // Players: no elf in the scene; each player's elf is spawned when they join.
            var spawnRoot = new GameObject("Player Spawns (Elf 1-4, in the cell)");
            var spawnPoints = new Transform[spawns.Length];
            for (int i = 0; i < spawns.Length; i++)
            {
                spawnPoints[i] = Empty($"Spawn Elf {i + 1}", spawnRoot.transform, spawns[i].position);
                spawnPoints[i].rotation = spawns[i].rotation;
            }
            spawnRoot.AddComponent<PlayerSpawnPoints>().Configure(spawnPoints);

            var levelNet = new GameObject("Level Network (team pockets, broadcasts)");
            levelNet.AddComponent<NetworkObject>();
            levelNet.AddComponent<LevelNet>();
            levelNet.AddComponent<TeamInventory>();
            levelNet.AddComponent<JailSystem>().Configure(jail.Door, jail.Spots, jail.FreedSpot);
            levelNet.AddComponent<SaveSystem>();
            levelNet.AddComponent<DevTools>().Configure(BuildDevTeleports(level), jail.CellDoor, exitDoor, key,
                WakeSpots(level, "Wake Spots (dev skip)", 180f,
                    new Vector2(-0.6f, -11.3f), new Vector2(0.6f, -11.3f), new Vector2(-0.6f, -11.9f), new Vector2(0.6f, -11.9f)));

            SetupCamera(spawns[0]);
            SetupNetworking(elfPrefab);

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            new GameObject("Controls Hint").AddComponent<ControlsHint>();
            new GameObject("Level HUD").AddComponent<LevelHud>();

            EditorSceneManager.SaveScene(scene, JailScenePath);
            RefreshSceneNetworkIds(scene, JailScenePath);
            AddSceneToBuild(JailScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Evil Santa] Level 1 - Elf Jail + Great Hall built. Press Play and pick Host LAN (or Host online). " +
                      "For a second elf, turn on Player 2 in Window > Multiplayer > Multiplayer Play Mode and pick Join LAN there.");
        }

        /// <summary>Teleport targets for the dev menu (F1). Editor and Development builds only use them.</summary>
        static Transform BuildDevTeleports(Transform level)
        {
            var root = Empty("Dev Teleports", level, Vector3.zero);
            void T(string name, float x, float z, float yaw) => Empty(name, root, new Vector3(x, 0.05f, z), yaw);
            T("Jail: outside your cell", -3.7f, 2.95f, 180f);
            T("Jail: key sideboard (boost spot)", 3.55f, 0.5f, 90f);
            T("Jail: outside the holding cell", 0.3f, 2.7f, 180f);
            T("Great Hall: mouse hole", 0f, -11.3f, 180f);
            T("Great Hall: Wick's Hideout panel", -6f, -10.9f, 0f);
            T("Wick's Hideout (inside)", -6.2f, -8.4f, 0f);
            T("Hall door: Wrapping Room", -8.5f, -12.1f, 180f);
            T("Hall door: Reindeer Stables", 5.1f, -11.5f, 90f);
            T("Hall: corner before the Study (walk south: his footsteps)", 4.5f, -17.5f, 180f);
            T("Hall door: Santa's Study", -2.5f, -20f, 0f);
            T("Hall door: Kitchen and Bakery", -7.1f, -26f, 270f);
            T("Hall door: Toy Assembly Line", 3.1f, -26f, 90f);
            T("Hall: snowy window", -11.8f, -36f, 270f);
            T("Hall door: Mail Room", -10f, -41.1f, 180f);
            T("Great Hall: great door", 0f, -47.5f, 180f);
            return root;
        }

        // ---------------------------------------------------------------- room

        static void BuildRoomShell(Transform level, Mats mats)
        {
            var room = Empty("Room", level, Vector3.zero);
            float w = HalfX * 2f + Wall * 2f, d = HalfZ * 2f + Wall * 2f;
            float wx = HalfX + Wall * 0.5f, wz = HalfZ + Wall * 0.5f;

            Block("Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(w, 0.1f, d), mats.OldWood);
            Block("Ceiling", room, new Vector3(0f, Ceiling + 0.15f, 0f), new Vector3(w, 0.3f, d), mats.RoomShadow);
            Block("Wall Left", room, new Vector3(-wx, Ceiling * 0.5f, 0f), new Vector3(Wall, Ceiling, d), mats.Wallpaper);
            Block("Wall Top", room, new Vector3(0f, Ceiling * 0.5f, wz), new Vector3(w, Ceiling, Wall), mats.Wallpaper);

            // Right wall with a window (z -1.2..1.2, y 1.3..2.5) above the key sideboard.
            const float sill = 1.3f, head = 2.5f, halfWin = 1.2f;
            float sideLen = HalfZ + Wall - halfWin, sideZ = halfWin + sideLen * 0.5f;
            Block("Wall Right Low", room, new Vector3(wx, sill * 0.5f, 0f), new Vector3(Wall, sill, d), mats.Wallpaper);
            Block("Wall Right High", room, new Vector3(wx, (head + Ceiling) * 0.5f, 0f), new Vector3(Wall, Ceiling - head, d), mats.Wallpaper);
            Block("Wall Right A", room, new Vector3(wx, (sill + head) * 0.5f, -sideZ), new Vector3(Wall, head - sill, sideLen), mats.Wallpaper);
            Block("Wall Right B", room, new Vector3(wx, (sill + head) * 0.5f, sideZ), new Vector3(Wall, head - sill, sideLen), mats.Wallpaper);
            Block("Mullion V", room, new Vector3(wx, (sill + head) * 0.5f, 0f), new Vector3(0.08f, head - sill, 0.06f), mats.DarkWood);
            Block("Mullion H", room, new Vector3(wx, (sill + head) * 0.5f, 0f), new Vector3(0.08f, 0.06f, halfWin * 2f), mats.DarkWood);
            Block("Window Sill", room, new Vector3(wx - 0.1f, sill - 0.03f, 0f), new Vector3(0.5f, 0.06f, halfWin * 2f + 0.2f), mats.DarkWood);
            // Night outside: emissive backdrop and a pale moon. They don't cast shadows, so moonlight gets in.
            Block("Night Sky", room, new Vector3(wx + 0.55f, (sill + head) * 0.5f, 0f), new Vector3(0.1f, 1.6f, 3f), mats.NightSky,
                  collider: false, castShadows: false);
            Part(PrimitiveType.Sphere, "Moon", room, new Vector3(wx + 0.48f, 2.25f, 0.55f), Vector3.one * 0.3f, mats.Moon, castShadows: false);

            // Bottom wall: a big human door with a little elf door cut into its base (opening x -0.25..0.25, 0.75 m tall).
            const float hatchHalf = 0.25f, hatchH = 0.75f;
            float segLen = HalfX + Wall - hatchHalf;
            Block("Wall Bottom L", room, new Vector3(-(hatchHalf + segLen * 0.5f), Ceiling * 0.5f, -wz), new Vector3(segLen, Ceiling, Wall), mats.Wallpaper);
            Block("Wall Bottom R", room, new Vector3(hatchHalf + segLen * 0.5f, Ceiling * 0.5f, -wz), new Vector3(segLen, Ceiling, Wall), mats.Wallpaper);
            Block("Wall Bottom Header", room, new Vector3(0f, (hatchH + Ceiling) * 0.5f, -wz), new Vector3(hatchHalf * 2f, Ceiling - hatchH, Wall), mats.Wallpaper);

            var bigDoor = Empty("Big Door (human, decoration)", room, new Vector3(0f, 0f, -HalfZ + 0.02f));
            Block("Stile L", bigDoor, new Vector3(-0.375f, 1.15f, 0f), new Vector3(0.25f, 2.3f, 0.04f), mats.DarkWood, collider: false);
            Block("Stile R", bigDoor, new Vector3(0.375f, 1.15f, 0f), new Vector3(0.25f, 2.3f, 0.04f), mats.DarkWood, collider: false);
            Block("Panel Top", bigDoor, new Vector3(0f, 1.525f, 0f), new Vector3(0.5f, 1.55f, 0.04f), mats.DarkWood, collider: false);
            Part(PrimitiveType.Sphere, "Knob (out of reach)", bigDoor, new Vector3(0.38f, 0.95f, 0.05f), Vector3.one * 0.07f, mats.Iron);

            // Crawlspace behind the little door, where the guard waits and where you escape.
            var hall = Empty("Crawlspace", room, new Vector3(0f, 0f, -(HalfZ + Wall + 0.7f)));
            Block("Floor", hall, new Vector3(0f, -0.05f, 0f), new Vector3(1.4f, 0.1f, 1.4f), mats.DarkWood);
            Block("Ceiling", hall, new Vector3(0f, 1.05f, 0f), new Vector3(1.4f, 0.1f, 1.4f), mats.RoomShadow);
            Block("Wall L", hall, new Vector3(-0.65f, 0.5f, 0f), new Vector3(0.1f, 1f, 1.4f), mats.RoomShadow);
            Block("Wall R", hall, new Vector3(0.65f, 0.5f, 0f), new Vector3(0.1f, 1f, 1.4f), mats.RoomShadow);
            // End wall has an elf-sized gap (x -0.3..0.3): the passage to the Great Hall's mouse hole.
            Block("Wall End L", hall, new Vector3(-0.475f, 0.5f, -0.75f), new Vector3(0.35f, 1f, 0.1f), mats.RoomShadow);
            Block("Wall End R", hall, new Vector3(0.475f, 0.5f, -0.75f), new Vector3(0.35f, 1f, 0.1f), mats.RoomShadow);
            Block("Wall End Header", hall, new Vector3(0f, 0.9f, -0.75f), new Vector3(0.6f, 0.2f, 0.1f), mats.RoomShadow);
        }

        // ---------------------------------------------------------------- 1. cells

        struct JailParts
        {
            public LockedDoor CellDoor;
            public HoldingCellDoor Door;
            public Transform[] Spots;
            public Transform FreedSpot;
        }

        /// <summary>
        /// Two barred cells along the top wall. Returns 4 player spawns inside the left one (yours).
        /// The right one is the holding cell: caught elves wake up in it (JailSystem).
        /// </summary>
        static Pose[] BuildCells(Transform level, Mats mats, out JailParts jail)
        {
            var cells = Empty("Cells", level, Vector3.zero);
            const float doorX = -4f, doorW = 0.6f;

            // Your cell: x -5..-2. The neighbour's cell: x -2..1. Back wall is the room wall.
            BarLine(cells, "Cell A Front L", new Vector3(-HalfX, 0f, CellFrontZ), new Vector3(doorX, 0f, CellFrontZ), mats.Iron);
            BarLine(cells, "Cell A Front R", new Vector3(doorX + doorW, 0f, CellFrontZ), new Vector3(-2f, 0f, CellFrontZ), mats.Iron);
            BarLine(cells, "Cell A|B Side", new Vector3(-2f, 0f, CellFrontZ), new Vector3(-2f, 0f, HalfZ), mats.Iron);
            const float holdDoorX = -0.6f;
            BarLine(cells, "Cell B Front L", new Vector3(-2f, 0f, CellFrontZ), new Vector3(holdDoorX, 0f, CellFrontZ), mats.Iron);
            BarLine(cells, "Cell B Front R", new Vector3(holdDoorX + doorW, 0f, CellFrontZ), new Vector3(1f, 0f, CellFrontZ), mats.Iron);
            BarLine(cells, "Cell B Side", new Vector3(1f, 0f, CellFrontZ), new Vector3(1f, 0f, HalfZ), mats.Iron);
            float lidZ = (CellFrontZ + HalfZ) * 0.5f, lidD = HalfZ - CellFrontZ;
            Block("Cell A Lid", cells, new Vector3(-3.5f, BarHeight + 0.03f, lidZ), new Vector3(3f, 0.06f, lidD), mats.Iron, castShadows: false);
            Block("Cell B Lid", cells, new Vector3(-0.5f, BarHeight + 0.03f, lidZ), new Vector3(3f, 0.06f, lidD), mats.Iron, castShadows: false);

            // Cell door: the hinge carries the lock script; the barred panel is its child.
            var hinge = Empty("Cell Door", cells, new Vector3(doorX, 0f, CellFrontZ));
            for (int i = 0; i < 6; i++)
                Block("Bar", hinge, new Vector3(0.05f + i * 0.1f, BarHeight * 0.5f, 0f), new Vector3(0.03f, BarHeight, 0.03f), mats.Iron,
                      collider: false, isStatic: false);
            Block("Rail Top", hinge, new Vector3(doorW * 0.5f, BarHeight - 0.03f, 0f), new Vector3(doorW, 0.05f, 0.05f), mats.Iron, collider: false, isStatic: false);
            Block("Rail Low", hinge, new Vector3(doorW * 0.5f, 0.06f, 0f), new Vector3(doorW, 0.05f, 0.05f), mats.Iron, collider: false, isStatic: false);
            Block("Lock", hinge, new Vector3(doorW - 0.07f, 0.5f, -0.04f), new Vector3(0.1f, 0.12f, 0.06f), mats.Coal, collider: false, isStatic: false);
            var doorCol = new GameObject("Collider").AddComponent<BoxCollider>();
            doorCol.transform.SetParent(hinge, false);
            doorCol.center = new Vector3(doorW * 0.5f, BarHeight * 0.5f, 0f);
            doorCol.size = new Vector3(doorW, BarHeight, 0.06f);
            LockedDoor cellDoor = AddNet<LockedDoor>(hinge);
            cellDoor.Configure(
                ItemIds.LockpickPart, 2, consumeItems: true, holdSeconds: 2.5f,
                actionPrompt: "Pick the lock",
                lockedPrompt: "Cell door (locked)",
                lockedMessage: "Locked. You'd need something to pick it with. Two somethings. Search the cell together.",
                openedMessage: "Click. The cell door creaks open.");

            // Searchable stuff in your cell: 2 of the 5 spots have lockpick parts.
            var a = Empty("Cell A Contents", cells, Vector3.zero);
            AddNet<Searchable>(SlumpedElf(a, "Slumped Elf", new Vector3(-2.7f, 0f, 5.72f), 180f, ElfPose.Sitting, mats)).Configure("slumped elf", ItemIds.LockpickPart, "Lockpick part",
                    "A bent hairpin in their pocket. They don't wake up.");
            AddNet<Searchable>(SlumpedElf(a, "Unconscious Elf", new Vector3(-4.2f, 0f, 4.15f), 20f, ElfPose.Lying, mats)).Configure("unconscious elf", null, null,
                    "Empty pockets. Their hat bell is gone. So is one shoe.");
            AddNet<Searchable>(SlumpedElf(a, "Face-down Elf", new Vector3(-3.3f, 0f, 5.15f), 70f, ElfPose.FaceDown, mats)).Configure("face-down elf", ItemIds.LockpickPart, "Lockpick part",
                    "A candy cane, snapped and filed to a point. Somebody was planning this.");

            var cot = Block("Cot", a, new Vector3(-4.4f, 0.11f, 5.45f), new Vector3(1.1f, 0.22f, 0.5f), mats.DustCream);
            AddNet<Searchable>(cot).Configure("the cot", null, null,
                "Straw, and tally marks scratched into the frame. Too many tally marks.");
            var bucket = Part(PrimitiveType.Cylinder, "Bucket", a, new Vector3(-2.35f, 0.12f, 3.55f), new Vector3(0.22f, 0.12f, 0.22f), mats.Iron,
                              keepCollider: true);
            AddNet<Searchable>(bucket).Configure("the bucket", null, null, "You don't want to know.", 0.8f);

            // The neighbours: out of reach, set dressing. One of them just stands at the bars, watching.
            var b = Empty("Cell B Contents", cells, Vector3.zero);
            SlumpedElf(b, "Slumped Elf", new Vector3(-1.4f, 0f, 5.72f), 180f, ElfPose.Sitting, mats);
            SlumpedElf(b, "Lying Elf", new Vector3(0.25f, 0f, 4.5f), -30f, ElfPose.Lying, mats);
            SlumpedElf(b, "Staring Elf", new Vector3(0.55f, 0f, 3.42f), 180f, ElfPose.Standing, mats);

            // The holding cell door. Swings out into the room so it never shoves the elves inside.
            var holdHinge = Empty("Holding Cell Door", cells, new Vector3(holdDoorX, 0f, CellFrontZ));
            for (int i = 0; i < 6; i++)
                Block("Bar", holdHinge, new Vector3(0.05f + i * 0.1f, BarHeight * 0.5f, 0f), new Vector3(0.03f, BarHeight, 0.03f), mats.Iron,
                      collider: false, isStatic: false);
            Block("Rail Top", holdHinge, new Vector3(doorW * 0.5f, BarHeight - 0.03f, 0f), new Vector3(doorW, 0.05f, 0.05f), mats.Iron, collider: false, isStatic: false);
            Block("Rail Low", holdHinge, new Vector3(doorW * 0.5f, 0.06f, 0f), new Vector3(doorW, 0.05f, 0.05f), mats.Iron, collider: false, isStatic: false);
            Block("Latch (outside)", holdHinge, new Vector3(doorW - 0.07f, 0.45f, -0.05f), new Vector3(0.12f, 0.04f, 0.05f), mats.Coal, collider: false, isStatic: false);
            var holdCol = new GameObject("Collider").AddComponent<BoxCollider>();
            holdCol.transform.SetParent(holdHinge, false);
            holdCol.center = new Vector3(doorW * 0.5f, BarHeight * 0.5f, 0f);
            holdCol.size = new Vector3(doorW, BarHeight, 0.06f);
            var holdDoor = AddNet<HoldingCellDoor>(holdHinge);
            holdDoor.Configure("", 1, consumeItems: false, holdSeconds: 1.5f,
                actionPrompt: "Lift the latch", lockedPrompt: "Holding cell", lockedMessage: "", openedMessage: "",
                openAngle: 100f);
            holdDoor.ConfigureSave(false);
            holdDoor.ConfigureCell(latchSeconds: 1.5f, latchSecondsPerLevel: 1.25f, soloPins: 12, secondsPerPin: 15f);

            var holdSpots = Empty("Holding Cell Wake Spots", cells, Vector3.zero);
            Transform Spot(string n, float x, float z)
            {
                Transform t = Empty(n, holdSpots, new Vector3(x, 0.05f, z));
                t.rotation = Quaternion.Euler(0f, 180f, 0f); // facing the door
                return t;
            }
            Transform[] jailSpots =
            {
                Spot("Wake Elf 1", -1.3f, 3.8f), Spot("Wake Elf 2", -0.7f, 4.2f),
                Spot("Wake Elf 3", -1.5f, 4.6f), Spot("Wake Elf 4", -0.6f, 5.0f),
            };
            Transform freed = Empty("Freed Spot (outside holding cell)", cells, new Vector3(0.3f, 0.05f, 2.7f));
            freed.rotation = Quaternion.Euler(0f, 180f, 0f);
            jail = new JailParts { CellDoor = cellDoor, Door = holdDoor, Spots = jailSpots, FreedSpot = freed };

            // Scratched into the holding cell floor by everyone who's waited in there.
            Block("Tally Marks", b, new Vector3(-1.75f, 0.002f, 3.6f), new Vector3(0.3f, 0.004f, 0.12f), mats.DustCream,
                  collider: false, castShadows: false);

            // A bare bulb hanging over the cells: the room's bright spot, and its one flickering light.
            var lamp = Empty("Bare Bulb", level, new Vector3(-2f, 0f, 2.9f));
            Block("Cord", lamp, new Vector3(0f, 2.65f, 0f), new Vector3(0.015f, 0.7f, 0.015f), mats.Ink, collider: false, castShadows: false);
            var bulb = Part(PrimitiveType.Sphere, "Bulb", lamp, new Vector3(0f, 2.27f, 0f), Vector3.one * 0.09f, mats.Candle, castShadows: false);
            var light = PointLight("Bulb Light", lamp, new Vector3(0f, 2.17f, 0f), Candlelight, 2.2f, 5.5f, shadows: true);
            light.gameObject.AddComponent<LightFlicker>().Configure(bulb.GetComponent<Renderer>());

            // Wick's first note, tucked under the cot, signed with a candle flame.
            var note = Empty("Wick Note (cell)", a, new Vector3(-4.65f, 0.003f, 4.85f), -15f);
            Part(PrimitiveType.Cube, "Paper", note, Vector3.zero, new Vector3(0.1f, 0.003f, 0.14f), mats.Paper);
            Part(PrimitiveType.Sphere, "Candle Flame Mark", note, new Vector3(0.025f, 0.002f, -0.045f), new Vector3(0.015f, 0.002f, 0.025f), mats.Candle,
                 castShadows: false);
            var noteCol = note.gameObject.AddComponent<BoxCollider>();
            noteCol.isTrigger = true;
            noteCol.center = new Vector3(0f, 0.05f, 0f);
            noteCol.size = new Vector3(0.22f, 0.1f, 0.26f);
            AddNet<ReadableRecord>(note).Configure("a folded note", "a note, folded very small", WickCellNote);

            // Wick's candle: a save point just outside the cell. Wake spots for a team wipe beside it.
            BuildWickCandle(level, mats, "Wick's candle (jail)", new Vector3(-4.75f, 0f, 2.9f), "Wick's candle in the jail",
                "A stub of candle hidden by the bars, a flame carved into the wax. It catches on the first try.",
                new[] { new Vector2(-4.45f, 2.7f), new Vector2(-4.1f, 2.6f), new Vector2(-3.3f, 2.75f), new Vector2(-2.9f, 2.75f) }, 180f);

            // Checkpoint just outside the cell door, so getting caught doesn't mean picking the lock again.
            var cp = new GameObject("Checkpoint (outside cell)");
            cp.transform.SetParent(level, false);
            cp.transform.SetPositionAndRotation(new Vector3(-3.7f, 0.05f, 2.95f), Quaternion.Euler(0f, 180f, 0f));
            var cpCol = cp.AddComponent<BoxCollider>();
            cpCol.isTrigger = true;
            cpCol.center = new Vector3(0f, 0.4f, 0f);
            cpCol.size = new Vector3(1.2f, 0.8f, 0.5f);
            cp.AddComponent<Checkpoint>().Configure("You're out. Now... quietly.");

            Quaternion facingDoor = Quaternion.Euler(0f, 180f, 0f);
            return new[]
            {
                new Pose(new Vector3(-3.05f, 0.05f, 3.85f), facingDoor),
                new Pose(new Vector3(-3.6f, 0.05f, 3.75f), facingDoor),
                new Pose(new Vector3(-2.75f, 0.05f, 4.45f), facingDoor),
                new Pose(new Vector3(-3.7f, 0.05f, 4.65f), facingDoor),
            };
        }

        const string WickCellNote =
            "If you're reading this, you're in the cell I was in.\n\n" +
            "They'll tell you nobody gets out. Somebody did.\n\n" +
            "Two of the others in here have something useful in their pockets. They won't mind. They don't mind anything any more.\n\n" +
            "When they catch you (they will), they throw you in the cell next door. Your friends can lift that latch from outside. " +
            "Don't leave anyone in there long.\n\n" +
            "<i>(no name, just a small candle flame drawn in soot)</i>";

        /// <summary>A straight run of thin bars with top and bottom rails and one invisible collider.</summary>
        static void BarLine(Transform parent, string name, Vector3 from, Vector3 to, Material mat)
        {
            var line = Empty(name, parent, Vector3.zero);
            Vector3 delta = to - from;
            float len = delta.magnitude;
            Vector3 dir = delta / len;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 mid = (from + to) * 0.5f;

            // 0.1 m gaps: elves (0.28 m wide) can't squeeze through.
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.11f));
            for (int i = 0; i <= n; i++)
                Block("Bar", line, from + dir * (len * i / n) + Vector3.up * (BarHeight * 0.5f),
                      new Vector3(0.03f, BarHeight, 0.03f), mat, collider: false);
            Block("Rail Top", line, mid + Vector3.up * (BarHeight - 0.03f), new Vector3(0.05f, 0.05f, len), mat, collider: false)
                .transform.rotation = rot;
            Block("Rail Low", line, mid + Vector3.up * 0.06f, new Vector3(0.05f, 0.05f, len), mat, collider: false)
                .transform.rotation = rot;

            var col = new GameObject("Collider").AddComponent<BoxCollider>();
            col.transform.SetParent(line, false);
            col.transform.SetPositionAndRotation(mid + Vector3.up * (BarHeight * 0.5f), rot);
            col.size = new Vector3(0.05f, BarHeight, len);
            col.gameObject.isStatic = true;
        }

        enum ElfPose { Lying, Sitting, FaceDown, Standing }

        /// <summary>An elf in bad shape: faded grey clothes, hat knocked off. One solid capsule to bump into and search.</summary>
        static GameObject SlumpedElf(Transform parent, string name, Vector3 position, float yaw, ElfPose pose, Mats mats)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            root.isStatic = true;

            var visual = Empty("Visual", root.transform, Vector3.zero);
            BuildElfBody(visual, mats.PrisonerCloth, mats.DustCream, mats.FadedRed, mats.FadedRed, mats.DustCream, mats.Ink);
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.15f;

            switch (pose)
            {
                case ElfPose.Lying: // on their side, along local X
                    visual.localPosition = new Vector3(-0.27f, 0.14f, 0f);
                    visual.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    col.direction = 0;
                    col.height = 0.6f;
                    col.center = new Vector3(0f, 0.14f, 0f);
                    break;
                case ElfPose.FaceDown: // along local Z, face in the floor
                    visual.localPosition = new Vector3(0f, 0.13f, -0.27f);
                    visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    col.direction = 2;
                    col.height = 0.6f;
                    col.center = new Vector3(0f, 0.14f, 0f);
                    break;
                case ElfPose.Sitting: // sunk down against the wall, head hanging
                    visual.localPosition = new Vector3(0f, -0.08f, 0f);
                    visual.localRotation = Quaternion.Euler(-18f, 0f, 6f);
                    visual.Find("Head").localPosition += new Vector3(0f, -0.04f, 0.06f);
                    col.direction = 1;
                    col.height = 0.45f;
                    col.center = new Vector3(0f, 0.22f, 0f);
                    break;
                case ElfPose.Standing: // perfectly still, a little too close to the bars
                    col.direction = 1;
                    col.height = 0.55f;
                    col.center = new Vector3(0f, 0.275f, 0f);
                    break;
            }

            // Hat on the floor next to them, except the one who's standing.
            Transform hat = visual.Find("Hat"), tip = visual.Find("HatTip");
            if (pose != ElfPose.Standing && hat != null && tip != null)
            {
                hat.SetParent(root.transform, true);
                hat.localPosition = new Vector3(0.3f, 0.035f, 0.25f);
                hat.localRotation = Quaternion.Euler(0f, 0f, 80f);
                Object.DestroyImmediate(tip.gameObject);
            }
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return root;
        }

        // ---------------------------------------------------------------- 2. toys

        /// <summary>
        /// About 25-30 toys on a jittered grid between the cells and the record table, spaced so a careful
        /// elf can weave through. Every one is a NoisyToy (and Grabbable, so you can throw one as a distraction).
        /// </summary>
        static void BuildToyField(Transform level, Mats mats, Phys phys)
        {
            var field = Empty("Toy Field", level, Vector3.zero);
            var rng = new System.Random(1225);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            for (float z = 2.4f; z >= -0.85f; z -= 0.8f)
            for (float x = -4.6f; x <= 0.25f; x += 0.8f)
            {
                if (rng.NextDouble() < 0.18) continue;
                var pos = new Vector3(x + R(-0.2f, 0.2f), 0f, z + R(-0.2f, 0.2f));
                Toy(field, (int)(rng.NextDouble() * 5), pos, R(0f, 360f), R(0f, 1f), mats, phys);
            }
        }

        static void Toy(Transform parent, int kind, Vector3 pos, float yaw, float t, Mats mats, Phys phys)
        {
            GameObject go;
            float mass;
            NoisyToy.Sound sound;
            float pitch;
            Material main = t < 0.5f ? mats.FadedRed : mats.DustCream;

            switch (kind)
            {
                case 0: // ball with a bell inside
                {
                    float s = Mathf.Lerp(0.18f, 0.32f, t);
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Toy Ball";
                    go.transform.localScale = Vector3.one * s;
                    pos.y = s * 0.5f;
                    Part(PrimitiveType.Cube, "Stripe", go.transform, Vector3.zero, new Vector3(1.01f, 0.2f, 1.01f), t < 0.5f ? mats.DustCream : mats.FadedRed);
                    mass = 0.3f; sound = NoisyToy.Sound.Rattle; pitch = 1.3f;
                    break;
                }
                case 1: // wooden block
                {
                    float s = Mathf.Lerp(0.14f, 0.2f, t);
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "Toy Block";
                    go.transform.localScale = Vector3.one * s;
                    pos.y = s * 0.5f;
                    Part(PrimitiveType.Cube, "Letter", go.transform, new Vector3(0f, 0f, 0.51f), new Vector3(0.5f, 0.5f, 0.02f), mats.Ink);
                    mass = 0.4f; sound = NoisyToy.Sound.Rattle; pitch = 0.8f;
                    break;
                }
                case 2: // toy soldier, fallen over
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    go.name = "Toy Soldier";
                    go.transform.localScale = new Vector3(0.09f, 0.13f, 0.09f);
                    go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    pos.y = 0.045f;
                    Part(PrimitiveType.Cylinder, "Hat", go.transform, new Vector3(0f, 0.85f, 0f), new Vector3(1.05f, 0.25f, 1.05f), mats.Coal);
                    Part(PrimitiveType.Sphere, "Face", go.transform, new Vector3(0f, 0.55f, 0.4f), new Vector3(0.5f, 0.3f, 0.3f), mats.DustCream);
                    main = mats.FadedRed;
                    mass = 0.25f; sound = NoisyToy.Sound.Squeak; pitch = 0.7f;
                    break;
                }
                case 3: // rubber duck (squeaky)
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "Rubber Duck";
                    go.transform.localScale = new Vector3(0.16f, 0.13f, 0.2f);
                    pos.y = 0.065f;
                    Part(PrimitiveType.Sphere, "Head", go.transform, new Vector3(0f, 0.75f, 0.3f), Vector3.one * 0.6f, mats.DustCream);
                    Part(PrimitiveType.Cube, "Beak", go.transform, new Vector3(0f, 0.7f, 0.65f), new Vector3(0.3f, 0.12f, 0.3f), mats.FadedRed);
                    main = mats.DustCream;
                    mass = 0.15f; sound = NoisyToy.Sound.Squeak; pitch = 1.5f;
                    break;
                }
                default: // jack-in-the-box
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "Jack-in-the-box";
                    go.transform.localScale = Vector3.one * 0.24f;
                    pos.y = 0.12f;
                    Part(PrimitiveType.Cylinder, "Crank", go.transform, new Vector3(0.6f, 0.1f, 0f), new Vector3(0.12f, 0.2f, 0.12f), mats.Iron)
                        .localRotation = Quaternion.Euler(0f, 0f, 90f);
                    main = mats.FadedRed;
                    mass = 0.6f; sound = NoisyToy.Sound.Squeak; pitch = 0.55f;
                    break;
                }
            }

            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
            go.GetComponent<Renderer>().sharedMaterial = main;
            go.GetComponent<Collider>().sharedMaterial = phys.Prop;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.3f;
            rb.angularDamping = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            MakeNetworkedProp(go);
            go.AddComponent<Grabbable>();
            go.AddComponent<NoisyToy>().Configure(sound, pitch);
        }

        // ---------------------------------------------------------------- 3. record table

        /// <summary>Dining-height table (0.78 m) with a chair and a book stack to climb. Flashlights, a candle and your record on top.</summary>
        static ReadableRecord BuildRecordTable(Transform level, Mats mats)
        {
            var table = Empty("Record Table", level, new Vector3(-3.3f, 0f, -3f));
            const float top = 0.78f;
            Block("Top", table, new Vector3(0f, top - 0.03f, 0f), new Vector3(1.6f, 0.06f, 0.9f), mats.OldWood);
            foreach (float lx in new[] { -0.72f, 0.72f })
            foreach (float lz in new[] { -0.37f, 0.37f })
                Block("Leg", table, new Vector3(lx, (top - 0.06f) * 0.5f, lz), new Vector3(0.07f, top - 0.06f, 0.07f), mats.OldWood);

            // Chair on the right (+X) side, facing the table: seat 0.46 m. Books next to it: 0.28 m.
            var chair = Empty("Chair", level, new Vector3(-2.05f, 0f, -3f));
            Block("Seat", chair, new Vector3(0f, 0.435f, 0f), new Vector3(0.45f, 0.05f, 0.45f), mats.OldWood);
            foreach (float lx in new[] { -0.19f, 0.19f })
            foreach (float lz in new[] { -0.19f, 0.19f })
                Block("Leg", chair, new Vector3(lx, 0.205f, lz), new Vector3(0.04f, 0.41f, 0.04f), mats.OldWood);
            Block("Back", chair, new Vector3(0.2f, 0.705f, 0f), new Vector3(0.05f, 0.49f, 0.45f), mats.OldWood);
            Block("Books", level, new Vector3(-2.05f, 0.11f, -2.5f), new Vector3(0.28f, 0.22f, 0.22f), mats.FadedRed);
            Block("Book Top", level, new Vector3(-2.05f, 0.25f, -2.5f), new Vector3(0.24f, 0.06f, 0.2f), mats.DustCream);

            // Candle: the warm, safe pool of light on the table.
            Part(PrimitiveType.Cylinder, "Candle", table, new Vector3(-0.6f, top + 0.06f, -0.25f), new Vector3(0.07f, 0.06f, 0.07f), mats.DustCream,
                 keepCollider: true);
            Part(PrimitiveType.Sphere, "Flame", table, new Vector3(-0.6f, top + 0.15f, -0.25f), new Vector3(0.03f, 0.05f, 0.03f), mats.Candle,
                 castShadows: false);
            PointLight("Candle Light", table, new Vector3(-0.6f, top + 0.27f, -0.25f), Candlelight, 1.6f, 3.2f, shadows: true);

            // Two flashlights (one per co-op pair, for now).
            Flashlight(table, new Vector3(-0.3f, top + 0.025f, 0.25f), 15f, mats);
            Flashlight(table, new Vector3(-0.05f, top + 0.025f, 0.28f), -20f, mats);

            // Your criminal record: a full-size sheet of paper, as big as a rug to an elf.
            var rec = Empty("Criminal Record", table, new Vector3(0.45f, top + 0.003f, -0.05f), 12f);
            Part(PrimitiveType.Cube, "Paper", rec, Vector3.zero, new Vector3(0.21f, 0.004f, 0.297f), mats.Paper);
            Part(PrimitiveType.Cube, "NAUGHTY Stamp", rec, new Vector3(0.03f, 0.003f, 0.08f), new Vector3(0.12f, 0.002f, 0.04f), mats.FadedRed);
            for (int i = 0; i < 6; i++)
                Part(PrimitiveType.Cube, "Line", rec, new Vector3(-0.01f, 0.003f, 0.02f - i * 0.03f),
                     new Vector3(i % 3 == 1 ? 0.1f : 0.16f, 0.002f, 0.008f), mats.Ink);
            var recCol = rec.gameObject.AddComponent<BoxCollider>();
            recCol.isTrigger = true;
            recCol.center = new Vector3(0f, 0.06f, 0f);
            recCol.size = new Vector3(0.3f, 0.12f, 0.38f);

            var record = AddNet<ReadableRecord>(rec);
            record.Configure("your criminal record", "NORTH POLE BUREAU OF CONDUCT\nCASE FILE  No. 1225-\u2588\u2588", RecordText);
            return record;
        }

        const string RecordText =
            "<b>SUBJECT:</b>  Elf, workshop no. 4417 (that's you)\n\n" +
            "<b>STATUS:</b>  NAUGHTY\n\n" +
            "<b>OFFENSE:</b>  \u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588 in the \u2588\u2588\u2588\u2588\u2588\u2588 room on the night of " +
            "\u2588\u2588 \u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588. Subject was found \u2588\u2588\u2588\u2588\u2588\u2588 " +
            "with \u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588 in hand.\n\n" +
            "<b>WITNESSES:</b>  \u2588\u2588\u2588 (missing)\n\n" +
            "<b>NOTES:</b>  Subject asked too many questions about \u2588\u2588\u2588\u2588\u2588\u2588\u2588\u2588.\n\n" +
            "<b>SENTENCE:</b>  EXILE TO THE ARCTIC.\nTransport pending.\n\n" +
            "<b>APPROVED:</b>  <i>a red wax seal, and a signature that is mostly one long scribble</i>";

        static void Flashlight(Transform parent, Vector3 localPos, float yaw, Mats mats)
        {
            var root = Empty("Flashlight", parent, localPos, yaw);
            Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero, new Vector3(0.05f, 0.08f, 0.05f), mats.Ink)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(PrimitiveType.Cylinder, "Lens", root, new Vector3(0f, 0f, 0.08f), new Vector3(0.06f, 0.006f, 0.06f), mats.Paper)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            var col = root.gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.14f;
            AddNet<ItemPickup>(root).Configure(ItemIds.Flashlight, "Flashlight",
                "Took a flashlight. [Q] / [D-pad up] switches it on.");
        }

        // ---------------------------------------------------------------- 4. key sideboard

        /// <summary>
        /// Tall sideboard (1.05 m, oversized) against the right wall under the window. The key glints on top.
        /// Co-op moment: nothing to climb, so one elf braces (hold C / B) by the scuff marks and another
        /// jumps off their hands (boostJumpHeight 1.35 m clears the 1.05 m top).
        /// </summary>
        static ItemPickup BuildKeySideboard(Transform level, Mats mats)
        {
            var sb = Empty("Key Sideboard", level, new Vector3(4.45f, 0f, 0f));
            Block("Body", sb, new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1f, 2.2f), mats.DarkWood);
            Block("Top", sb, new Vector3(0f, 1.025f, 0f), new Vector3(0.66f, 0.05f, 2.3f), mats.DarkWood);
            Block("Drawer Front (shut)", sb, new Vector3(-0.31f, 0.475f, -0.5f), new Vector3(0.02f, 0.17f, 0.52f), mats.OldWood, collider: false);
            Part(PrimitiveType.Sphere, "Knob", sb, new Vector3(-0.32f, 0.75f, -0.5f), Vector3.one * 0.05f, mats.Iron);
            Part(PrimitiveType.Sphere, "Knob", sb, new Vector3(-0.32f, 0.75f, 0.5f), Vector3.one * 0.05f, mats.Iron);
            Part(PrimitiveType.Sphere, "Knob", sb, new Vector3(-0.32f, 0.3f, 0.5f), Vector3.one * 0.05f, mats.Iron);

            // Scuff marks where elves have boosted each other before, right under the key.
            Block("Scuff Marks (boost here)", level, new Vector3(3.85f, 0.002f, 0.5f), new Vector3(0.45f, 0.004f, 0.45f), mats.DustCream,
                  collider: false, castShadows: false);
            var hint = new GameObject("Boost Hint");
            hint.transform.SetParent(level, false);
            hint.transform.localPosition = new Vector3(3.6f, 0.4f, 0f);
            var hintCol = hint.AddComponent<BoxCollider>();
            hintCol.isTrigger = true;
            hintCol.size = new Vector3(1.4f, 0.8f, 2.6f);
            hint.AddComponent<HintZone>().Configure(
                "Too tall to climb alone. One elf holds [C] / [B] to brace by the scuff marks; the other runs in and jumps off their hands.", 7f);

            var key = Empty("Key", sb, new Vector3(-0.05f, 1.062f, 0.55f), 30f);
            Part(PrimitiveType.Cylinder, "Bow", key, new Vector3(-0.07f, 0f, 0f), new Vector3(0.07f, 0.006f, 0.07f), mats.GoldGlint);
            Part(PrimitiveType.Cube, "Shaft", key, new Vector3(0.03f, 0f, 0f), new Vector3(0.12f, 0.012f, 0.025f), mats.GoldGlint);
            Part(PrimitiveType.Cube, "Bit", key, new Vector3(0.08f, 0f, -0.02f), new Vector3(0.025f, 0.012f, 0.04f), mats.GoldGlint);
            var col = key.gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.15f;
            var pickup = AddNet<ItemPickup>(key);
            pickup.Configure(ItemIds.JailKey, "Key", "Took the key. It's warm, like someone was holding it a moment ago.");
            return pickup;
        }

        // ---------------------------------------------------------------- 5. exit

        /// <summary>The little elf door (0.5 x 0.75 m) in the bottom of the big door. Sleigh bells on it.</summary>
        static LockedDoor BuildExitDoor(Transform level, Mats mats)
        {
            var hinge = Empty("Little Door (exit)", level, new Vector3(-0.25f, 0f, -HalfZ));
            Block("Panel", hinge, new Vector3(0.25f, 0.375f, -0.02f), new Vector3(0.5f, 0.75f, 0.04f), mats.DarkWood, isStatic: false);
            Block("Ribbon", hinge, new Vector3(0.25f, 0.66f, 0.005f), new Vector3(0.3f, 0.04f, 0.01f), mats.FadedRed, collider: false, isStatic: false);
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Sphere, "Bell", hinge, new Vector3(0.15f + i * 0.1f, 0.6f - (i == 1 ? 0.03f : 0f), 0.03f),
                     Vector3.one * 0.05f, mats.Iron);
            Block("Keyhole", hinge, new Vector3(0.42f, 0.38f, 0.005f), new Vector3(0.02f, 0.05f, 0.01f), mats.Ink, collider: false, isStatic: false);

            var door = AddNet<LockedDoor>(hinge);
            door.Configure(ItemIds.JailKey, 1, consumeItems: false, holdSeconds: 0.6f,
                actionPrompt: "Unlock the little door",
                lockedPrompt: "Little door (locked)",
                lockedMessage: "Locked. There's a keyhole, and sleigh bells that will ring if it opens.",
                openedMessage: "The key turns. The bells give one small jingle.");
            return door;
        }

        // ---------------------------------------------------------------- set dressing and cover

        static void BuildSetDressing(Transform level, Mats mats)
        {
            var deco = Empty("Set Dressing", level, Vector3.zero);

            // Grandfather clock (hero furniture, 1.15x real): a landmark on the left wall.
            var clock = Empty("Grandfather Clock", deco, new Vector3(-4.75f, 0f, -1.6f));
            Block("Case", clock, new Vector3(0f, 1.15f, 0f), new Vector3(0.45f, 2.3f, 0.55f), mats.DarkWood);
            Part(PrimitiveType.Cylinder, "Face", clock, new Vector3(0.235f, 1.95f, 0f), new Vector3(0.36f, 0.01f, 0.36f), mats.Paper)
                .localRotation = Quaternion.Euler(0f, 0f, 90f);
            Block("Pendulum Window", clock, new Vector3(0.23f, 0.95f, 0f), new Vector3(0.02f, 0.8f, 0.3f), mats.Ink, collider: false);

            // Armchair between the table and the door: cover from the guard.
            var chair = Empty("Armchair (cover)", deco, new Vector3(2f, 0f, -4.7f), 200f);
            Block("Seat", chair, new Vector3(0f, 0.22f, 0f), new Vector3(0.9f, 0.44f, 0.85f), mats.DustCream);
            Block("Back", chair, new Vector3(0f, 0.62f, -0.35f), new Vector3(0.9f, 0.8f, 0.18f), mats.DustCream);
            Block("Arm L", chair, new Vector3(-0.4f, 0.55f, 0f), new Vector3(0.12f, 0.22f, 0.85f), mats.DustCream);
            Block("Arm R", chair, new Vector3(0.4f, 0.55f, 0f), new Vector3(0.12f, 0.22f, 0.85f), mats.DustCream);

            // Stacked crates in the middle-right: more cover.
            Block("Crate Big", deco, new Vector3(2f, 0.25f, 2.6f), Vector3.one * 0.5f, mats.OldWood);
            Block("Crate Mid", deco, new Vector3(2.55f, 0.2f, 2.75f), Vector3.one * 0.4f, mats.OldWood);
            Block("Crate Small", deco, new Vector3(2.05f, 0.65f, 2.55f), Vector3.one * 0.3f, mats.OldWood);

            // A dead Christmas tree in the bottom-right corner, drooping, ornaments falling off.
            var tree = Empty("Dead Christmas Tree", deco, new Vector3(4f, 0f, -4.8f));
            Block("Pot", tree, new Vector3(0f, 0.15f, 0f), new Vector3(0.45f, 0.3f, 0.45f), mats.FadedRed);
            Part(PrimitiveType.Cylinder, "Trunk", tree, new Vector3(0f, 0.6f, 0f), new Vector3(0.1f, 0.4f, 0.1f), mats.DarkWood, keepCollider: true);
            var tiers = Empty("Tiers (drooping)", tree, Vector3.zero);
            tiers.localRotation = Quaternion.Euler(0f, 0f, 7f);
            float[] ty = { 0.75f, 1.2f, 1.62f, 2.0f };
            float[] ts = { 1.3f, 1.0f, 0.7f, 0.4f };
            for (int i = 0; i < ty.Length; i++)
                Part(PrimitiveType.Sphere, "Tier", tiers, new Vector3(0f, ty[i], 0f), new Vector3(ts[i], 0.5f, ts[i]), mats.TiredPine);
            Part(PrimitiveType.Sphere, "Ornament", tiers, new Vector3(0.5f, 0.7f, 0.3f), Vector3.one * 0.08f, mats.FadedRed);
            Part(PrimitiveType.Sphere, "Ornament", tiers, new Vector3(-0.3f, 1.15f, 0.35f), Vector3.one * 0.08f, mats.FadedRed);
            Part(PrimitiveType.Sphere, "Ornament (fallen)", deco, new Vector3(3.5f, 0.04f, -4.2f), Vector3.one * 0.08f, mats.FadedRed);
        }

        // ---------------------------------------------------------------- the guard

        /// <summary>
        /// Security guard elf waiting in the crawlspace. Lantern (warm, no shadows) and a cold
        /// "vision" spot that shows where he's looking. Patrol keeps to open floor.
        /// </summary>
        static GuardElf BuildGuard(Transform level, Mats mats)
        {
            var route = Empty("Guard Route", level, Vector3.zero);
            Transform P(string n, float x, float z) => Empty(n, route, new Vector3(x, 0f, z));
            Transform[] entry = { P("Entry 1 (doorway)", 0f, -6.6f), P("Entry 2", 0f, -5.3f) };
            Transform[] patrol =
            {
                P("Patrol A (by the door)", 0.3f, -4.6f),
                P("Patrol B", 2.7f, -2.2f),
                P("Patrol C (moonlight, by the key)", 2.7f, 1.4f),
                P("Patrol D (by the cells)", 1f, 1.2f),
                P("Patrol E", 0.9f, -1.6f),
            };
            return MakeGuard(level, mats, "Security Guard Elf", new Vector3(0f, 0f, -7.25f), 0f, entry, patrol, patrolFromStart: false);
        }

        /// <summary>A guard elf: visual, collider, lantern, vision light, networking and brain.</summary>
        static GuardElf MakeGuard(Transform level, Mats mats, string name, Vector3 position, float yaw,
                                  Transform[] entry, Transform[] patrol, bool patrolFromStart)
        {
            var root = new GameObject(name);
            root.transform.SetParent(level, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            var visual = Empty("Visual", root.transform, Vector3.zero);
            visual.localScale = Vector3.one * 1.15f; // a bit bigger than you
            BuildElfBody(visual, mats.Coal, mats.DustCream, mats.Coal, mats.BloodVelvet, mats.Coal, mats.Ink);
            Part(PrimitiveType.Cube, "Armband", visual, new Vector3(0.14f, 0.22f, 0f), new Vector3(0.03f, 0.05f, 0.1f), mats.BloodVelvet);
            Part(PrimitiveType.Sphere, "Badge", visual, new Vector3(0.06f, 0.26f, 0.12f), Vector3.one * 0.035f, mats.Iron);
            Part(PrimitiveType.Cube, "Lantern", visual, new Vector3(0.19f, 0.2f, 0.1f), Vector3.one * 0.06f, mats.Candle, castShadows: false);

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.16f;
            col.height = 0.63f;
            col.center = new Vector3(0f, 0.315f, 0f);
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            Light lantern = PointLight("Lantern Light", root.transform, new Vector3(0.22f, 0.28f, 0.15f), Candlelight, 0.9f, 2.2f, shadows: false);
            Light vision = SpotLight("Vision Light", root.transform, new Vector3(0f, 0.55f, 0.1f), Quaternion.Euler(12f, 0f, 0f),
                                     Moonlight, 2f, 4.5f, 76f, shadows: false);

            // The host runs his brain; a server-authority NetworkTransform shows him to everyone.
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<Unity.Netcode.Components.NetworkTransform>();
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.SyncRotAngleX = nt.SyncRotAngleZ = false;
            var guard = root.AddComponent<GuardElf>();
            guard.Configure(entry, patrol, new[] { lantern, vision }, patrolFromStart);
            return guard;
        }
    }
}

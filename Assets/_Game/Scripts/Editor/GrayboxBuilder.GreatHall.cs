using EvilSanta.Level;
using UnityEngine;

namespace EvilSanta.EditorTools
{
    /// <summary>
    /// The Great Hall: the hub of Santa's Workshop (design doc, "Santa's Workshop map"). Graybox.
    /// Through the jail's little door, a crawlspace and a mouse hole at the foot of the hall's north wall.
    /// One huge human-scale room at night, 24 m x 30 m with a 9 m ceiling (1 unit = 1 m):
    ///   - The great exit door on the far (south) wall, 6 m tall, locked the whole time. Its brass lock has
    ///     no keyhole, only three hollows for Wick's key. Looking at it finishes "The Locked Door" and autosaves.
    ///   - Six wing doors, three on each side wall, gated per the doc (not built yet; they say what opens them).
    ///   - Two patrolling guard elves: one loops the middle of the hall around a dead giant tree, one walks
    ///     in front of the great door. Get caught and you wake up in the jail's holding cell.
    ///   - Wick's first hall note points to a loose panel left of the mouse hole. It sticks: two elves pull
    ///     at once (the co-op moment). Behind it, inside the wall, is Wick's Hideout with his candle (save point).
    ///   - Reaching the hall finishes "Jailbreak" and autosaves (you'd wake up in the crawlspace).
    /// Top of the jail drawing (+Z) is north. The hall runs south from z = -10 to z = -40.
    /// </summary>
    public static partial class GrayboxBuilder
    {
        const float HallHalfX = 12f, HallNorthZ = -10f, HallSouthZ = -40f, HallCeiling = 9f, HallWall = 0.3f;
        static readonly Color AcidGreen = Hex("#A6E22E");

        static void BuildGreatHall(Transform level, Mats mats)
        {
            var hall = Empty("Great Hall", level, Vector3.zero);
            BuildHallShell(hall, mats);
            BuildPassageFromJail(hall, mats);
            BuildWickHideout(hall, mats);
            BuildGreatDoor(hall, mats);
            BuildWingGates(hall, mats);
            BuildHallDressing(hall, mats);
            BuildHallGuards(level, mats);

            // Reaching the hall = "Jailbreak" done. Autosave; a wipe after this wakes you in the crawlspace.
            var zone = new GameObject("Autosave: Jailbreak (hall entrance)").AddComponent<BoxCollider>();
            zone.transform.SetParent(hall, false);
            zone.transform.localPosition = new Vector3(0f, 0.4f, HallNorthZ - 0.8f);
            zone.size = new Vector3(2.4f, 0.8f, 1.2f);
            zone.isTrigger = true;
            Transform wake = WakeSpots(hall, "Wake Spots (Jailbreak autosave, crawlspace)", 180f,
                new Vector2(-0.35f, -6.8f), new Vector2(0.35f, -6.8f), new Vector2(-0.35f, -7.3f), new Vector2(0.35f, -7.3f));
            AddNet<AutosaveZone>(zone).Configure("the crawlspace",
                "JAILBREAK\n<size=28>Main mission complete. The Great Hall.</size>", wake);
        }

        // ---------------------------------------------------------------- shell

        static void BuildHallShell(Transform hall, Mats mats)
        {
            var shell = Empty("Shell", hall, Vector3.zero);
            float depth = HallNorthZ - HallSouthZ;
            float midZ = (HallNorthZ + HallSouthZ) * 0.5f;
            float w = HallHalfX * 2f + HallWall * 2f;
            float wx = HallHalfX + HallWall * 0.5f;
            float d = depth + HallWall * 2f;

            Block("Floor", shell, new Vector3(0f, -0.05f, midZ), new Vector3(w, 0.1f, d), mats.OldWood);
            Block("Ceiling", shell, new Vector3(0f, HallCeiling + 0.15f, midZ), new Vector3(w, 0.3f, d), mats.RoomShadow);
            Block("Wall West", shell, new Vector3(-wx, HallCeiling * 0.5f, midZ), new Vector3(HallWall, HallCeiling, d), mats.Wallpaper);
            Block("Wall East", shell, new Vector3(wx, HallCeiling * 0.5f, midZ), new Vector3(HallWall, HallCeiling, d), mats.Wallpaper);

            // North wall: two elf-sized holes at the floor. The mouse hole from the jail (x -0.3..0.3, 0.8 m)
            // and the loose panel into Wick's Hideout (x -6.3..-5.7, 0.7 m).
            float nz = HallNorthZ + HallWall * 0.5f;
            float edge = HallHalfX + HallWall;
            WallSpan(shell, "Wall North A", -edge, -6.3f, nz, HallCeiling, mats.Wallpaper);
            WallSpan(shell, "Wall North B", -5.7f, -0.3f, nz, HallCeiling, mats.Wallpaper);
            WallSpan(shell, "Wall North C", 0.3f, edge, nz, HallCeiling, mats.Wallpaper);
            Block("Header (panel)", shell, new Vector3(-6f, (0.7f + HallCeiling) * 0.5f, nz), new Vector3(0.6f, HallCeiling - 0.7f, HallWall), mats.Wallpaper);
            Block("Header (mouse hole)", shell, new Vector3(0f, (0.8f + HallCeiling) * 0.5f, nz), new Vector3(0.6f, HallCeiling - 0.8f, HallWall), mats.Wallpaper);

            // South wall: the great door's opening (x -2.5..2.5, 6 m tall).
            float sz = HallSouthZ - HallWall * 0.5f;
            WallSpan(shell, "Wall South L", -edge, -2.5f, sz, HallCeiling, mats.Wallpaper);
            WallSpan(shell, "Wall South R", 2.5f, edge, sz, HallCeiling, mats.Wallpaper);
            Block("Header (great door)", shell, new Vector3(0f, (6f + HallCeiling) * 0.5f, sz), new Vector3(5f, HallCeiling - 6f, HallWall), mats.Wallpaper);

            // Skirting boards at human scale: a 15 cm ledge, a kerb to an elf.
            Block("Skirting West", shell, new Vector3(-HallHalfX + 0.02f, 0.075f, midZ), new Vector3(0.04f, 0.15f, depth), mats.DarkWood, castShadows: false);
            Block("Skirting East", shell, new Vector3(HallHalfX - 0.02f, 0.075f, midZ), new Vector3(0.04f, 0.15f, depth), mats.DarkWood, castShadows: false);
        }

        /// <summary>A straight wall piece along X from x0 to x1, full height.</summary>
        static void WallSpan(Transform parent, string name, float x0, float x1, float z, float height, Material mat)
        {
            Block(name, parent, new Vector3((x0 + x1) * 0.5f, height * 0.5f, z), new Vector3(x1 - x0, height, HallWall), mat);
        }

        /// <summary>Four wake-up markers (Elf 1-4) as children of one object, for save points.</summary>
        static Transform WakeSpots(Transform parent, string name, float yaw, params Vector2[] xz)
        {
            var root = Empty(name, parent, Vector3.zero);
            for (int i = 0; i < xz.Length; i++)
            {
                Transform t = Empty($"Elf {i + 1}", root, new Vector3(xz[i].x, 0.05f, xz[i].y));
                t.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            return root;
        }

        // ---------------------------------------------------------------- jail -> hall

        /// <summary>The 2 m crawl from the jail's crawlspace to the mouse hole (0.6 m wide, 0.8 m high).</summary>
        static void BuildPassageFromJail(Transform hall, Mats mats)
        {
            var p = Empty("Passage (crawlspace to mouse hole)", hall, Vector3.zero);
            const float z0 = -7.7f, z1 = -9.7f;
            float mid = (z0 + z1) * 0.5f, len = z0 - z1;
            Block("Floor", p, new Vector3(0f, -0.05f, mid), new Vector3(0.8f, 0.1f, len), mats.DarkWood);
            Block("Ceiling", p, new Vector3(0f, 0.85f, mid), new Vector3(0.8f, 0.1f, len), mats.RoomShadow);
            Block("Wall L", p, new Vector3(-0.35f, 0.4f, mid), new Vector3(0.1f, 0.8f, len), mats.RoomShadow);
            Block("Wall R", p, new Vector3(0.35f, 0.4f, mid), new Vector3(0.1f, 0.8f, len), mats.RoomShadow);
            // Claw marks and a dropped hat on the way: somebody went through here in a hurry.
            Part(PrimitiveType.Cylinder, "Dropped Hat", p, new Vector3(0.15f, 0.02f, -8.4f), new Vector3(0.12f, 0.02f, 0.12f), mats.FadedRed);
        }

        // ---------------------------------------------------------------- Wick's Hideout

        /// <summary>
        /// A room inside the walls behind a loose panel (x -7.5..-4.5, z -9.7..-7.2, 1.2 m ceiling).
        /// The panel sticks: two elves pull at once. Inside: Wick's candle (main save), his bench, a note.
        /// </summary>
        static void BuildWickHideout(Transform hall, Mats mats)
        {
            var room = Empty("Wick's Hideout", hall, Vector3.zero);
            const float x0 = -7.5f, x1 = -4.5f, z0 = -9.7f, z1 = -7.2f, h = 1.2f;
            float mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f, wx = x1 - x0, wz = z1 - z0;
            Block("Floor", room, new Vector3(mx, -0.05f, mz), new Vector3(wx + 0.2f, 0.1f, wz), mats.DarkWood);
            Block("Ceiling", room, new Vector3(mx, h + 0.05f, mz), new Vector3(wx + 0.2f, 0.1f, wz + 0.1f), mats.RoomShadow);
            Block("Wall West", room, new Vector3(x0 - 0.05f, h * 0.5f, mz), new Vector3(0.1f, h, wz), mats.RoomShadow);
            Block("Wall East", room, new Vector3(x1 + 0.05f, h * 0.5f, mz), new Vector3(0.1f, h, wz), mats.RoomShadow);
            Block("Wall North", room, new Vector3(mx, h * 0.5f, z1 + 0.05f), new Vector3(wx + 0.2f, h, 0.1f), mats.RoomShadow);

            // The loose panel (hinge on the wall's west edge; swings into the hideout).
            var hinge = Empty("Loose Panel (two elves pull)", room, new Vector3(-6.3f, 0f, HallNorthZ + HallWall * 0.5f));
            Block("Panel", hinge, new Vector3(0.3f, 0.35f, 0f), new Vector3(0.6f, 0.7f, 0.06f), mats.Wallpaper, isStatic: false);
            Part(PrimitiveType.Sphere, "Scratched Flame", hinge, new Vector3(0.45f, 0.5f, -0.035f), new Vector3(0.04f, 0.07f, 0.01f), mats.Candle,
                 castShadows: false);
            var panel = AddNet<LockedDoor>(hinge);
            panel.Configure("", 1, consumeItems: false, holdSeconds: 1.2f,
                actionPrompt: "Pull the loose panel", lockedPrompt: "Loose panel", lockedMessage: "",
                openedMessage: "The panel scrapes open. There's a room behind it, inside the wall. Somebody lived here.",
                openAngle: -95f);
            panel.ConfigureTeam(2, 2.5f);

            // Wick's bench: candle moulds, wax, a tiny forge that's been cold a long time.
            var bench = Empty("Wick's Bench", room, new Vector3(-6.9f, 0f, -7.55f));
            Block("Top", bench, new Vector3(0f, 0.3f, 0f), new Vector3(0.9f, 0.04f, 0.4f), mats.OldWood);
            foreach (float lx in new[] { -0.4f, 0.4f })
                Block("Leg", bench, new Vector3(lx, 0.14f, 0f), new Vector3(0.04f, 0.28f, 0.35f), mats.OldWood);
            for (int i = 0; i < 4; i++)
                Part(PrimitiveType.Cylinder, "Candle Mould", bench, new Vector3(-0.3f + i * 0.12f, 0.36f, 0.05f), new Vector3(0.05f, 0.04f, 0.05f), mats.Iron,
                     keepCollider: true);
            Block("Cold Forge (later: Wick's key)", room, new Vector3(-5.9f, 0.2f, -7.5f), new Vector3(0.45f, 0.4f, 0.4f), mats.Coal);
            Block("Straw Bed", room, new Vector3(-7.1f, 0.06f, -8.9f), new Vector3(0.6f, 0.12f, 0.35f), mats.DustCream);

            var note = Empty("Wick Note (hideout)", bench, new Vector3(0.25f, 0.322f, -0.08f), 10f);
            Part(PrimitiveType.Cube, "Paper", note, Vector3.zero, new Vector3(0.12f, 0.003f, 0.16f), mats.Paper);
            var noteCol = note.gameObject.AddComponent<BoxCollider>();
            noteCol.isTrigger = true;
            noteCol.center = new Vector3(0f, 0.05f, 0f);
            noteCol.size = new Vector3(0.24f, 0.12f, 0.28f);
            AddNet<ReadableRecord>(note).Configure("Wick's notes", "pinned to the bench, in tiny handwriting", WickHideoutNote);

            BuildWickCandle(room, mats, "Wick's candle (hideout)", new Vector3(-5.1f, 0f, -7.6f), "Wick's Hideout",
                "This candle is bigger than the others. The wax is carved all the way round with flames. It feels like being expected.",
                new[] { new Vector2(-6.8f, -8.2f), new Vector2(-6.2f, -8.2f), new Vector2(-5.6f, -8.5f), new Vector2(-5.0f, -8.5f) }, 0f);
        }

        const string WickHideoutNote =
            "The big door. You've seen it by now.\n\n" +
            "No keyhole, just three hollows. I spent two winters working out what goes in them:\n\n" +
            "  - a flame: a live ember from the bakery oven. <i>She</i> is always in the kitchen.\n" +
            "  - a buckle: brass, off a harness in the stables. They smell you before they see you.\n" +
            "  - a key: the mould is on HIS desk. He sleeps in the chair. Don't wake him.\n\n" +
            "Bring them here. The forge still works if you're patient with it.\n\n" +
            "I'm sorry I couldn't take you with me.\n\n" +
            "<i>(a small candle flame)</i>";

        /// <summary>One of Wick's candles: a save point with its own wake-up spots for a team wipe.</summary>
        static WickCandle BuildWickCandle(Transform parent, Mats mats, string name, Vector3 position, string label, string firstLight,
                                          Vector2[] wakeXZ, float wakeYaw)
        {
            var root = Empty(name, parent, position);
            Part(PrimitiveType.Cylinder, "Wax", root, new Vector3(0f, 0.07f, 0f), new Vector3(0.09f, 0.07f, 0.09f), mats.DustCream, keepCollider: true);
            Part(PrimitiveType.Cube, "Carved Flame", root, new Vector3(0f, 0.08f, 0.046f), new Vector3(0.025f, 0.04f, 0.004f), mats.FadedRed, castShadows: false);
            Transform flame = Part(PrimitiveType.Sphere, "Flame", root, new Vector3(0f, 0.17f, 0f), new Vector3(0.03f, 0.05f, 0.03f), mats.Candle,
                                   castShadows: false);
            Light light = PointLight("Candle Light", root, new Vector3(0f, 0.3f, 0f), Candlelight, 1.2f, 2.5f, shadows: false);
            var col = root.gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.12f, 0f);
            col.radius = 0.2f;

            var wake = Empty("Wake Spots", root, Vector3.zero);
            wake.SetParent(parent, true); // world-space markers, not children of the candle
            wake.name = $"Wake Spots ({label})";
            for (int i = 0; i < wakeXZ.Length; i++)
            {
                Transform t = Empty($"Elf {i + 1}", wake, Vector3.zero);
                t.position = new Vector3(wakeXZ[i].x, position.y + 0.05f, wakeXZ[i].y);
                t.rotation = Quaternion.Euler(0f, wakeYaw, 0f);
            }

            var candle = AddNet<WickCandle>(root);
            candle.Configure(label, firstLight, wake, light, flame.GetComponent<Renderer>());
            return candle;
        }

        // ---------------------------------------------------------------- the great door

        static void BuildGreatDoor(Transform hall, Mats mats)
        {
            var door = Empty("Great Exit Door", hall, new Vector3(0f, 0f, HallSouthZ));
            var left = Empty("Leaf L (hinge)", door, new Vector3(-2.5f, 0f, 0f));
            var right = Empty("Leaf R (hinge)", door, new Vector3(2.5f, 0f, 0f));
            Block("Leaf", left, new Vector3(1.25f, 3f, 0f), new Vector3(2.5f, 6f, 0.25f), mats.DarkWood, isStatic: false);
            Block("Leaf", right, new Vector3(-1.25f, 3f, 0f), new Vector3(2.5f, 6f, 0.25f), mats.DarkWood, isStatic: false);
            foreach (float y in new[] { 0.9f, 3f, 5.1f })
            {
                Block("Iron Band", left, new Vector3(1.25f, y, 0.14f), new Vector3(2.4f, 0.14f, 0.03f), mats.Iron, collider: false, isStatic: false);
                Block("Iron Band", right, new Vector3(-1.25f, y, 0.14f), new Vector3(2.4f, 0.14f, 0.03f), mats.Iron, collider: false, isStatic: false);
            }

            // The strange lock: a brass plate at human height with three hollows (flame, buckle, key). No keyhole.
            var plate = Empty("Strange Lock", door, new Vector3(0f, 1.1f, 0.16f));
            Part(PrimitiveType.Cylinder, "Brass Plate", plate, Vector3.zero, new Vector3(0.36f, 0.015f, 0.36f), mats.GoldGlint)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(PrimitiveType.Sphere, "Hollow: Flame", plate, new Vector3(-0.09f, 0.03f, 0.012f), new Vector3(0.04f, 0.07f, 0.01f), mats.Ink);
            Part(PrimitiveType.Cube, "Hollow: Buckle", plate, new Vector3(0.09f, 0.03f, 0.012f), new Vector3(0.07f, 0.05f, 0.01f), mats.Ink);
            Part(PrimitiveType.Cube, "Hollow: Key", plate, new Vector3(0f, -0.08f, 0.012f), new Vector3(0.12f, 0.025f, 0.01f), mats.Ink);
            Part(PrimitiveType.Cube, "Scratched Flame (elf height)", door, new Vector3(0.3f, 0.35f, 0.13f), new Vector3(0.03f, 0.05f, 0.005f), mats.Candle,
                 castShadows: false);

            // Two tall sconces so it reads from the far end of the hall: warm, but not safe.
            foreach (float sx in new[] { -3.3f, 3.3f })
            {
                var sconce = Empty("Sconce", door, new Vector3(sx, 0f, 0.3f));
                Block("Bracket", sconce, new Vector3(0f, 2.1f, 0f), new Vector3(0.12f, 0.3f, 0.25f), mats.Iron, collider: false);
                Part(PrimitiveType.Cylinder, "Candle", sconce, new Vector3(0f, 2.4f, 0.05f), new Vector3(0.1f, 0.15f, 0.1f), mats.DustCream);
                Part(PrimitiveType.Sphere, "Flame", sconce, new Vector3(0f, 2.6f, 0.05f), new Vector3(0.05f, 0.09f, 0.05f), mats.Candle, castShadows: false);
                PointLight("Sconce Light", sconce, new Vector3(0f, 2.7f, 0.25f), Candlelight, 1.6f, 7f, shadows: false);
            }

            // What you look at to inspect it: a wide band at elf height across both leaves.
            var look = new GameObject("Great Door (look here)").AddComponent<BoxCollider>();
            look.transform.SetParent(door, false);
            look.transform.localPosition = new Vector3(0f, 0.75f, 0.45f);
            look.size = new Vector3(5f, 1.5f, 0.6f);
            look.isTrigger = true;
            // Wake-up spots for the autosave: the south-east corner, out of the door guard's sight.
            Transform wake = WakeSpots(hall, "Wake Spots (great door autosave)", 225f,
                new Vector2(9.5f, -38.5f), new Vector2(10.3f, -38.5f), new Vector2(9.5f, -37.8f), new Vector2(10.3f, -37.8f));
            AddNet<GreatExitDoor>(look).Configure(wake, left, right);
        }

        // ---------------------------------------------------------------- wing doors

        static void BuildWingGates(Transform hall, Mats mats)
        {
            var gates = Empty("Wing Doors", hall, Vector3.zero);
            WingDoor(gates, mats, west: true, -15f, "Wrapping Room",
                "The Wrapping Room. Open from the start: there's a spool of ribbon up on the wrapping table, long enough to climb. " +
                "<i>(Graybox: this wing isn't built yet.)</i>");
            WingDoor(gates, mats, west: true, -24f, "Toy Assembly Line",
                "The Toy Assembly Line. Open from the start: machines thumping, and a guard asleep on the belt with his badge out. " +
                "<i>(Graybox: not built yet.)</i>");
            WingDoor(gates, mats, west: true, -33f, "Kitchen and Bakery",
                "Shut tight. It smells of gingerbread, and someone is humming a carol, slowly. " +
                "You'd have to come in from the high pantry shelf, on a rope.  <b>Needs: ribbon rope</b>");
            WingDoor(gates, mats, west: false, -15f, "Reindeer Stables",
                "A badge reader at human height, and a smell of wet fur. Something on the other side breathes in when you get close.  " +
                "<b>Needs: guard badge</b>");
            WingDoor(gates, mats, west: false, -24f, "Mail Room and List Archive",
                "A mail slot far above you, and a badge reader. Paper rustles inside, on its own.  " +
                "<b>Needs: ribbon rope and guard badge</b>");
            Transform study = WingDoor(gates, mats, west: false, -33f, "Santa's Study",
                "There's light under this door. Acid green. Then it goes out, and something heavy shifts in a chair.  " +
                "<b>Needs: the Nice List seal</b>");

            // Santa's presence: acid-green light leaking under the Study door, flickering.
            Material acidGlow = Mat("M_AcidGlow_Emissive", AcidGreen, 0f, emission: AcidGreen * 2.5f);
            Transform strip = Part(PrimitiveType.Cube, "Light Under The Door", study, new Vector3(0.1f, 0.006f, 0f), new Vector3(0.12f, 0.008f, 1.05f),
                                   acidGlow, castShadows: false);
            Light acid = PointLight("Acid Light (Santa nearby)", study, new Vector3(0.2f, 0.08f, 0f), AcidGreen, 0.8f, 2.5f, shadows: false);
            acid.gameObject.AddComponent<LightFlicker>().Configure(strip.GetComponent<Renderer>());
        }

        /// <summary>A human-size door (1.1 x 2.4 m) on a side wall, with a WingGate you can look at from elf height.</summary>
        static Transform WingDoor(Transform parent, Mats mats, bool west, float z, string wing, string message)
        {
            float face = west ? -HallHalfX : HallHalfX;
            var root = Empty(wing, parent, new Vector3(face, 0f, z), west ? 0f : 180f);
            Block("Door", root, new Vector3(0.04f, 1.2f, 0f), new Vector3(0.08f, 2.4f, 1.1f), mats.DarkWood);
            Block("Frame Top", root, new Vector3(0.06f, 2.45f, 0f), new Vector3(0.12f, 0.1f, 1.3f), mats.OldWood, collider: false);
            Block("Frame L", root, new Vector3(0.06f, 1.2f, -0.6f), new Vector3(0.12f, 2.4f, 0.1f), mats.OldWood, collider: false);
            Block("Frame R", root, new Vector3(0.06f, 1.2f, 0.6f), new Vector3(0.12f, 2.4f, 0.1f), mats.OldWood, collider: false);
            Part(PrimitiveType.Sphere, "Knob (out of reach)", root, new Vector3(0.12f, 1f, 0.42f), Vector3.one * 0.07f, mats.Iron);

            var look = new GameObject("Look").AddComponent<BoxCollider>();
            look.transform.SetParent(root, false);
            look.transform.localPosition = new Vector3(0.35f, 0.6f, 0f);
            look.size = new Vector3(0.6f, 1.2f, 1.2f);
            look.isTrigger = true;
            AddNet<WingGate>(look).Configure(wing, message);
            return root;
        }

        // ---------------------------------------------------------------- dressing and cover

        static void BuildHallDressing(Transform hall, Mats mats)
        {
            var deco = Empty("Dressing and Cover", hall, Vector3.zero);

            // Wick's first hall note, just inside the mouse hole.
            var note = Empty("Wick Note (hall)", deco, new Vector3(-1.1f, 0.003f, HallNorthZ - 1.1f), 25f);
            Part(PrimitiveType.Cube, "Paper", note, Vector3.zero, new Vector3(0.1f, 0.003f, 0.14f), mats.Paper);
            Part(PrimitiveType.Sphere, "Candle Flame Mark", note, new Vector3(0.025f, 0.002f, -0.045f), new Vector3(0.015f, 0.002f, 0.025f), mats.Candle,
                 castShadows: false);
            var noteCol = note.gameObject.AddComponent<BoxCollider>();
            noteCol.isTrigger = true;
            noteCol.center = new Vector3(0f, 0.05f, 0f);
            noteCol.size = new Vector3(0.22f, 0.1f, 0.26f);
            AddNet<ReadableRecord>(note).Configure("a note with a candle flame on it", "another note, the same handwriting",
                "You made it out. Good.\n\n" +
                "Don't run for the big door. Not yet. You'll see why.\n\n" +
                "Go left along the wall. The panel with the flame scratched on it is loose. It sticks, so pull it with a friend, both at once.\n\n" +
                "Mind the ones with lanterns.\n\n<i>(a small candle flame)</i>");

            // Mrs. Claus's memo, dropped by a guard.
            var memo = Empty("Mrs. Claus Memo", deco, new Vector3(6.5f, 0.003f, -12.5f), -40f);
            Part(PrimitiveType.Cube, "Paper", memo, Vector3.zero, new Vector3(0.21f, 0.003f, 0.297f), mats.Paper);
            Part(PrimitiveType.Cube, "Pink Heart", memo, new Vector3(0.06f, 0.002f, 0.11f), new Vector3(0.03f, 0.002f, 0.03f), mats.FadedRed);
            var memoCol = memo.gameObject.AddComponent<BoxCollider>();
            memoCol.isTrigger = true;
            memoCol.center = new Vector3(0f, 0.05f, 0f);
            memoCol.size = new Vector3(0.3f, 0.1f, 0.38f);
            AddNet<ReadableRecord>(memo).Configure("a memo", "From the desk of Mrs. C.  (with a little heart)",
                "To all hall staff,\n\n" +
                "Wonderful work this week! Quota is up 40%. Only six elves needed re-wrapping, a new record!\n\n" +
                "Reminder: elves found outside their cells go straight back in. No exceptions, no matter how nicely they ask. " +
                "<i>He</i> says the jail gets stricter every time. Let's make him proud.\n\n" +
                "Cookies in the break room for whoever finds the hole in the north wall.\n\n" +
                "Merry Christmas!  xx");

            // A dead giant Christmas tree in the middle: the guard loops round it; you can hide under the branches.
            var tree = Empty("Dead Giant Tree", deco, new Vector3(0f, 0f, -21f));
            Block("Pot", tree, new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1f, 1.4f), mats.FadedRed);
            Part(PrimitiveType.Cylinder, "Trunk", tree, new Vector3(0f, 2.5f, 0f), new Vector3(0.3f, 1.6f, 0.3f), mats.DarkWood, keepCollider: true);
            var tiers = Empty("Tiers (drooping)", tree, Vector3.zero);
            tiers.localRotation = Quaternion.Euler(0f, 0f, -5f);
            float[] ty = { 1.9f, 3.1f, 4.2f, 5.2f, 6f };
            float[] ts = { 4.2f, 3.4f, 2.6f, 1.8f, 0.9f };
            for (int i = 0; i < ty.Length; i++)
                Part(PrimitiveType.Sphere, "Tier", tiers, new Vector3(0f, ty[i], 0f), new Vector3(ts[i], 1.2f, ts[i]), mats.TiredPine);
            Part(PrimitiveType.Sphere, "Ornament (cracked)", tiers, new Vector3(1.6f, 1.6f, 0.8f), Vector3.one * 0.35f, mats.FadedRed);
            Part(PrimitiveType.Sphere, "Ornament (fallen)", deco, new Vector3(-2.2f, 0.17f, -19.5f), Vector3.one * 0.34f, mats.FadedRed);

            // Long workbenches down both sides (1.05 m: a roof to walk under). Legs every 3 m.
            foreach (float bx in new[] { -9.5f, 9.5f })
            {
                var bench = Empty(bx < 0 ? "Workbench West" : "Workbench East", deco, new Vector3(bx, 0f, -19f));
                Block("Top", bench, new Vector3(0f, 1.02f, 0f), new Vector3(1.2f, 0.06f, 12f), mats.OldWood);
                for (float lz = -5.8f; lz <= 5.81f; lz += 2.9f)
                foreach (float lx in new[] { -0.52f, 0.52f })
                    Block("Leg", bench, new Vector3(lx, 0.5f, lz), new Vector3(0.08f, 1f, 0.08f), mats.OldWood);
                // Unfinished toys on top, half-painted faces looking down at the floor.
                for (int i = 0; i < 5; i++)
                    Part(PrimitiveType.Capsule, "Unfinished Toy", bench, new Vector3((i % 2 == 0 ? -0.25f : 0.2f), 1.2f, -5f + i * 2.3f),
                         new Vector3(0.18f, 0.16f, 0.18f), i % 2 == 0 ? mats.DustCream : mats.FadedRed);
            }

            // Crates and sacks for cover, off the guards' routes.
            Vector3[] crates =
            {
                new(-2f, 0f, -12.3f), new(-3f, 0f, -30f), new(3f, 0f, -30.5f), new(-7.6f, 0f, -20f),
                new(8f, 0f, -28f), new(-8.5f, 0f, -36f), new(8.5f, 0f, -36.5f),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                float s = i % 3 == 0 ? 1f : 0.8f;
                Block("Crate", deco, crates[i] + Vector3.up * (s * 0.5f), Vector3.one * s, mats.OldWood);
            }
            Part(PrimitiveType.Sphere, "Toy Sack", deco, new Vector3(2.2f, 0.45f, -12.6f), new Vector3(1.2f, 0.9f, 1f), mats.DustCream, keepCollider: true);
            Part(PrimitiveType.Sphere, "Toy Sack", deco, new Vector3(-9f, 0.4f, -27.5f), new Vector3(1f, 0.8f, 1f), mats.DustCream, keepCollider: true);

            // Overhead conveyor (a later mechanic: rides between floors), on two pillars.
            var conveyor = Empty("Overhead Conveyor", deco, new Vector3(0f, 0f, -30f));
            Block("Belt", conveyor, new Vector3(0f, 4.5f, 0f), new Vector3(24f, 0.15f, 0.9f), mats.Coal);
            Block("Rail N", conveyor, new Vector3(0f, 4.65f, 0.45f), new Vector3(24f, 0.15f, 0.05f), mats.Iron, collider: false);
            Block("Rail S", conveyor, new Vector3(0f, 4.65f, -0.45f), new Vector3(24f, 0.15f, 0.05f), mats.Iron, collider: false);
            foreach (float px in new[] { -6f, 6f })
                Block("Pillar", conveyor, new Vector3(px, 2.2f, 0f), new Vector3(0.4f, 4.4f, 0.4f), mats.Iron);
            for (int i = 0; i < 4; i++)
                Block("Hanging Present", conveyor, new Vector3(-7.5f + i * 5f, 3.9f, 0f), new Vector3(0.5f, 0.5f, 0.5f), i % 2 == 0 ? mats.PresentRed : mats.PresentGold,
                      collider: false);

            // Hanging lanterns, dim and far apart: pools of light you cross quickly. No shadows (Series S budget).
            foreach (float lz in new[] { -14f, -25f, -35f })
            {
                var lamp = Empty("Hanging Lantern", deco, new Vector3(lz < -30f ? -5f : 4f, 0f, lz));
                Block("Chain", lamp, new Vector3(0f, 7.2f, 0f), new Vector3(0.03f, 3.6f, 0.03f), mats.Iron, collider: false, castShadows: false);
                Part(PrimitiveType.Cube, "Lantern", lamp, new Vector3(0f, 5.25f, 0f), new Vector3(0.3f, 0.4f, 0.3f), mats.Candle, castShadows: false);
                PointLight("Lantern Light", lamp, new Vector3(0f, 5f, 0f), Candlelight, 2f, 10f, shadows: false);
            }
        }

        // ---------------------------------------------------------------- guards

        static void BuildHallGuards(Transform level, Mats mats)
        {
            var route = Empty("Hall Guard Routes", level, Vector3.zero);
            Transform P(string n, float x, float z) => Empty(n, route, new Vector3(x, 0f, z));

            // Middle guard: a loop round the dead tree.
            Transform[] middle =
            {
                P("Middle A", -5.5f, -15f), P("Middle B", 5.5f, -15f), P("Middle C", 5.5f, -27f), P("Middle D", -5.5f, -27f),
            };
            MakeGuard(level, mats, "Hall Guard (middle)", new Vector3(-5.5f, 0f, -15f), 90f, System.Array.Empty<Transform>(), middle,
                      patrolFromStart: true);

            // Door guard: walks back and forth in front of the great door.
            Transform[] door =
            {
                P("Door A", -4.5f, -33f), P("Door B", 4.5f, -33f), P("Door C", 4.5f, -36.5f), P("Door D", -4.5f, -36.5f),
            };
            MakeGuard(level, mats, "Hall Guard (great door)", new Vector3(4.5f, 0f, -36.5f), 270f, System.Array.Empty<Transform>(), door,
                      patrolFromStart: true);
        }
    }
}

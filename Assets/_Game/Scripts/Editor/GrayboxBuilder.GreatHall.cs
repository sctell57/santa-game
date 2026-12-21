using System.Collections.Generic;
using EvilSanta.Level;
using UnityEngine;

namespace EvilSanta.EditorTools
{
    /// <summary>
    /// The Great Hall: the hub of Santa's Workshop (design doc, "Santa's Workshop map"). Graybox.
    /// Through the jail's little door, a crawlspace and a mouse hole in the hallway's north wall.
    /// Not one big room any more: a long, narrow hallway at human scale (3 m wide, 4.5 m ceiling)
    /// that winds south through the house at night, about 90 m end to end (1 unit = 1 m):
    ///   - A safe place. No guards walk the hall at night: a notice on the wall says so. Take it in.
    ///   - Six wing doors, deliberately NOT in unlock order, so the workshop feels open:
    ///     Wrapping Room (open) and Stables (badge) by the mouse hole, Santa's Study in the middle,
    ///     Kitchen and Toy Assembly on either side of a loop, the Mail Room near the end.
    ///     Each door leaks a sound from its wing (WingAmbience).
    ///   - The hallway splits around a block and joins up again, so a group picks a side.
    ///   - Santa is never shown. Turning towards the Study the first time, the green light under his door goes out
    ///     and his footsteps cross behind the wall: the whole level shakes (SantaWalkTrigger).
    ///   - Wick's first hall note and the loose panel into Wick's Hideout (two elves pull, the co-op moment).
    ///   - The great exit door at the end, in a tall entry space you only see after the last turn.
    ///   - Reaching the hall finishes "Jailbreak" and autosaves (you'd wake up in the crawlspace).
    /// The layout is the HallMap below, like Stephen's graph paper: edit it and rebuild.
    /// Top of the jail drawing (+Z) is north. The hall runs south from z = -10 to z = -49.
    /// </summary>
    public static partial class GrayboxBuilder
    {
        /// <summary>
        /// The hallway seen from above, 1 character = 1 m. Row 0 is the north edge (z = -10), rows go south;
        /// column 0 is x = -14. '.' = hallway (4.5 m ceiling), 'V' = the great door's entry space (8 m),
        /// '#' = solid. Walls are built automatically wherever floor meets solid.
        /// </summary>
        static readonly string[] HallMap =
        {
            "####................########", //  z -10   mouse hole at x 0, Wick's panel at x -6 (north wall)
            "####................########",
            "####................########", //          Wrapping Room (south wall, west end), Stables (east wall)
            "#################...########",
            "#################...########",
            "#################...########",
            "#################...########",
            "#################...########",
            "#################...########",
            "######..............########", //  z -19   Santa's Study (north wall). His footsteps cross behind it.
            "######..............########",
            "######..............########",
            "######...######...##########", //  z -22   the loop: pick a side
            "######...######...##########",
            "######...######...##########",
            "######...######...##########", //          Kitchen (west side), Toy Assembly (east side)
            "######...######...##########",
            "######...######...##########",
            "######...######...##########",
            "######...######...##########",
            "#.................##########", //  z -30
            "#.................##########",
            "#.................##########",
            "#...########################", //          the snowy window (west wall)
            "#...########################",
            "#...########################",
            "#...########################",
            "#...########################",
            "#...########################",
            "#.............##############", //  z -39   Mail Room (south wall)
            "#.............##############",
            "#.............##############",
            "#########VVVVVVVVVV#########", //  z -42   the last turn: the great door's entry space
            "#########VVVVVVVVVV#########",
            "#########VVVVVVVVVV#########",
            "#########VVVVVVVVVV#########",
            "#########VVVVVVVVVV#########",
            "#########VVVVVVVVVV#########",
            "#########VVVVVVVVVV#########", //  z -49   the great door (south wall, x -2.5..2.5)
        };

        const float MapX0 = -14f, HallNorthZ = -10f, HallSouthZ = -49f;
        const float HallCeiling = 4.5f, EntryCeiling = 8f, HallWall = 0.3f;
        static readonly Color AcidGreen = Hex("#A6E22E");

        /// <summary>A hole in a wall: the mouse hole, Wick's panel, the great door.</summary>
        struct WallOpening
        {
            public bool AlongX;   // the wall runs along X (a north or south wall)
            public float Line;    // its z (or x for an east/west wall)
            public float From, To, Height;
        }

        static readonly WallOpening[] HallOpenings =
        {
            new() { AlongX = true, Line = HallNorthZ, From = -0.3f, To = 0.3f, Height = 0.8f },  // mouse hole from the jail
            new() { AlongX = true, Line = HallNorthZ, From = -6.3f, To = -5.7f, Height = 0.7f }, // loose panel into Wick's Hideout
            new() { AlongX = true, Line = HallSouthZ, From = -2.5f, To = 2.5f, Height = 6f },    // the great door
        };

        static void BuildGreatHall(Transform level, Mats mats)
        {
            var hall = Empty("Great Hall", level, Vector3.zero);
            BuildHallShell(hall, mats);
            BuildPassageFromJail(hall, mats);
            BuildWickHideout(hall, mats);
            BuildGreatDoor(hall, mats);
            BuildWingGates(hall, mats, out Light acidLight, out Renderer acidGlow);
            BuildHallLights(hall, mats);
            BuildHallDressing(hall, mats);
            BuildSantaWalk(hall, mats, acidLight, acidGlow);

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

            // A breath, not a warning: the first thing the hall tells you is that it's quiet.
            var calm = new GameObject("Hint: the hall is quiet").AddComponent<BoxCollider>();
            calm.transform.SetParent(hall, false);
            calm.transform.localPosition = new Vector3(0f, 0.4f, HallNorthZ - 1.8f);
            calm.size = new Vector3(3f, 0.8f, 1f);
            calm.isTrigger = true;
            calm.gameObject.AddComponent<HintZone>().Configure("It's quiet out here. Nobody's coming. Take a look around.", 5f);
        }

        // ---------------------------------------------------------------- shell (built from HallMap)

        static char HallCell(int row, int col) =>
            row < 0 || row >= HallMap.Length || col < 0 || col >= HallMap[row].Length ? '#' : HallMap[row][col];

        static float HallCellCeiling(char c) => c == 'V' ? EntryCeiling : c == '.' ? HallCeiling : 0f;

        static bool IsHallFloor(int row, int col) => HallCellCeiling(HallCell(row, col)) > 0f;

        static void BuildHallShell(Transform hall, Mats mats)
        {
            var shell = Empty("Shell", hall, Vector3.zero);
            var floors = Empty("Floors and Ceilings", shell, Vector3.zero);
            var walls = Empty("Walls", shell, Vector3.zero);
            int rows = HallMap.Length, cols = HallMap[0].Length;

            // Floor and ceiling: one strip per run of the same cell type in each row.
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols;)
                {
                    char ch = HallCell(r, c);
                    float h = HallCellCeiling(ch);
                    int end = c;
                    while (end + 1 < cols && HallCell(r, end + 1) == ch) end++;
                    if (h > 0f)
                    {
                        float x0 = MapX0 + c, x1 = MapX0 + end + 1, zc = HallNorthZ - r - 0.5f;
                        Block("Floor", floors, new Vector3((x0 + x1) * 0.5f, -0.05f, zc), new Vector3(x1 - x0, 0.1f, 1f), mats.OldWood);
                        Block("Ceiling", floors, new Vector3((x0 + x1) * 0.5f, h + 0.15f, zc), new Vector3(x1 - x0, 0.3f, 1f), mats.RoomShadow,
                              castShadows: false);
                    }
                    c = end + 1;
                }
            }

            // North/south walls: the line between row r-1 (north) and row r (south).
            for (int r = 0; r <= rows; r++)
            {
                float z = HallNorthZ - r;
                for (int c = 0; c < cols;)
                {
                    if (!WallKey(HallCell(r - 1, c), HallCell(r, c), out float y0, out float y1, out int side)) { c++; continue; }
                    int end = c;
                    while (end + 1 < cols && WallKey(HallCell(r - 1, end + 1), HallCell(r, end + 1), out float a, out float b, out int s) &&
                           a == y0 && b == y1 && s == side)
                        end++;
                    // side +1: the solid (or lower-ceiling) cell is north. Its row:
                    int solidRow = side > 0 ? r - 1 : r;
                    bool full = y0 == 0f;
                    float from = MapX0 + c, to = MapX0 + end + 1;
                    if (full && !IsHallFloor(solidRow, c - 1)) from -= HallWall;
                    if (full && !IsHallFloor(solidRow, end + 1)) to += HallWall;
                    HallWallRun(walls, mats, alongX: true, z, from, to, y0, y1, side);
                    c = end + 1;
                }
            }

            // East/west walls: the line between column c-1 (west) and column c (east).
            for (int c = 0; c <= cols; c++)
            {
                float x = MapX0 + c;
                for (int r = 0; r < rows;)
                {
                    if (!WallKey(HallCell(r, c - 1), HallCell(r, c), out float y0, out float y1, out int side)) { r++; continue; }
                    int end = r;
                    while (end + 1 < rows && WallKey(HallCell(end + 1, c - 1), HallCell(end + 1, c), out float a, out float b, out int s) &&
                           a == y0 && b == y1 && s == side)
                        end++;
                    // side +1: the solid (or lower-ceiling) cell is west (the first of the pair). Its column:
                    int solidCol = side > 0 ? c - 1 : c;
                    bool full = y0 == 0f;
                    float north = HallNorthZ - r, south = HallNorthZ - end - 1;
                    if (full && !IsHallFloor(r - 1, solidCol)) north += HallWall;
                    if (full && !IsHallFloor(end + 1, solidCol)) south -= HallWall;
                    HallWallRun(walls, mats, alongX: false, x, south, north, y0, y1, side);
                    r = end + 1;
                }
            }
        }

        /// <summary>
        /// Is there a wall between cells a and b (a is north/west, b is south/east)? A full wall where floor meets
        /// solid, or a header where two ceilings differ. side = +1 when a is the solid/lower one, -1 when b is.
        /// </summary>
        static bool WallKey(char a, char b, out float y0, out float y1, out int side)
        {
            float ha = HallCellCeiling(a), hb = HallCellCeiling(b);
            y0 = y1 = 0f;
            side = 0;
            if (ha == hb) return false;
            y0 = Mathf.Min(ha, hb);
            y1 = Mathf.Max(ha, hb);
            side = ha < hb ? 1 : -1;
            return true;
        }

        /// <summary>
        /// One straight wall on a grid line, set into the solid side (side +1 = north/west of the line), with any
        /// HallOpenings on that line cut out (a header is left above each). Full walls get a skirting board.
        /// </summary>
        static void HallWallRun(Transform parent, Mats mats, bool alongX, float line, float from, float to, float y0, float y1, int side)
        {
            float cur = from;
            var cuts = new List<WallOpening>();
            foreach (WallOpening o in HallOpenings)
                if (o.AlongX == alongX && Mathf.Abs(o.Line - line) < 0.01f && o.To > from && o.From < to) cuts.Add(o);
            cuts.Sort((p, q) => p.From.CompareTo(q.From));

            foreach (WallOpening o in cuts)
            {
                HallWallPiece(parent, mats, alongX, line, cur, o.From, y0, y1, side, skirting: y0 == 0f);
                if (o.Height < y1) HallWallPiece(parent, mats, alongX, line, o.From, o.To, Mathf.Max(y0, o.Height), y1, side, skirting: false);
                cur = o.To;
            }
            HallWallPiece(parent, mats, alongX, line, cur, to, y0, y1, side, skirting: y0 == 0f);
        }

        static void HallWallPiece(Transform parent, Mats mats, bool alongX, float line, float from, float to, float y0, float y1, int side,
                                  bool skirting)
        {
            float len = to - from;
            if (len < 0.01f || y1 - y0 < 0.01f) return;
            float mid = (from + to) * 0.5f, h = y1 - y0, y = (y0 + y1) * 0.5f;
            // North (+z) or west (-x) of the line is "side +1".
            float off = side * HallWall * 0.5f;
            if (alongX)
            {
                Block("Wall", parent, new Vector3(mid, y, line + off), new Vector3(len, h, HallWall), mats.Wallpaper);
                if (skirting)
                    Block("Skirting", parent, new Vector3(mid, 0.075f, line - side * 0.02f), new Vector3(len, 0.15f, 0.04f), mats.DarkWood,
                          castShadows: false);
            }
            else
            {
                Block("Wall", parent, new Vector3(line - off, y, mid), new Vector3(HallWall, h, len), mats.Wallpaper);
                if (skirting)
                    Block("Skirting", parent, new Vector3(line + side * 0.02f, 0.075f, mid), new Vector3(0.04f, 0.15f, len), mats.DarkWood,
                          castShadows: false);
            }
        }

        /// <summary>
        /// A point on a wall's surface and the direction into the hallway. Things hung on walls are built at
        /// the returned transform: local +X points into the hallway, local +Z runs along the wall.
        /// </summary>
        static Transform OnWall(string name, Transform parent, float x, float z, Vector3 intoHall)
        {
            float yaw = Mathf.Atan2(-intoHall.z, intoHall.x) * Mathf.Rad2Deg;
            return Empty(name, parent, new Vector3(x, 0f, z), yaw);
        }

        static readonly Vector3 North = Vector3.forward, South = Vector3.back, East = Vector3.right, West = Vector3.left;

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

            // Two tall sconces so it reads the moment you round the last turn: warm, but not safe.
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
            // Wake-up spots for the autosave: the entry space's south-east corner, facing the door.
            Transform wake = WakeSpots(hall, "Wake Spots (great door autosave)", 225f,
                new Vector2(3.6f, -47.4f), new Vector2(4.4f, -47.4f), new Vector2(3.6f, -46.7f), new Vector2(4.4f, -46.7f));
            AddNet<GreatExitDoor>(look).Configure(wake, left, right);
        }

        // ---------------------------------------------------------------- wing doors (out of unlock order on purpose)

        static void BuildWingGates(Transform hall, Mats mats, out Light acidLight, out Renderer acidGlow)
        {
            var gates = Empty("Wing Doors", hall, Vector3.zero);
            WingDoor(gates, mats, -8.5f, -13f, North, "Wrapping Room", WingSound.Snipping,
                "The Wrapping Room. Open from the start: scissors snipping on their own, and a spool of ribbon up on the wrapping table, " +
                "long enough to climb. <i>(Graybox: this wing isn't built yet.)</i>");
            WingDoor(gates, mats, 6f, -11.5f, West, "Reindeer Stables", WingSound.Breathing,
                "A badge reader at human height, and a smell of wet fur. Something on the other side breathes in when you get close.  " +
                "<b>Needs: guard badge</b>");
            Transform study = WingDoor(gates, mats, -2.5f, -19f, South, "Santa's Study", WingSound.Buzz,
                "There's light under this door. Acid green. It hums. You don't want to be standing here when it goes out.  " +
                "<b>Needs: the Nice List seal</b>");
            WingDoor(gates, mats, -8f, -26f, East, "Kitchen and Bakery", WingSound.Humming,
                "Shut tight. It smells of gingerbread, and someone is humming, slowly, the same few notes. " +
                "You'd have to come in from the high pantry shelf, on a rope.  <b>Needs: ribbon rope</b>");
            WingDoor(gates, mats, 4f, -26f, West, "Toy Assembly Line", WingSound.Machinery,
                "The Toy Assembly Line. Open from the start: machines thumping, and a guard asleep on the belt with his badge out. " +
                "<i>(Graybox: not built yet.)</i>");
            WingDoor(gates, mats, -10f, -42f, North, "Mail Room and List Archive", WingSound.Paper,
                "A mail slot far above you, and a badge reader. Paper rustles inside, on its own.  " +
                "<b>Needs: ribbon rope and guard badge</b>");

            // Santa's presence: acid-green light leaking under the Study door, flickering. Goes out when he walks.
            Material acidMat = Mat("M_AcidGlow_Emissive", AcidGreen, 0f, emission: AcidGreen * 2.5f);
            Transform strip = Part(PrimitiveType.Cube, "Light Under The Door", study, new Vector3(0.1f, 0.006f, 0f), new Vector3(0.12f, 0.008f, 1.05f),
                                   acidMat, castShadows: false);
            acidLight = PointLight("Acid Light (Santa nearby)", study, new Vector3(0.2f, 0.08f, 0f), AcidGreen, 0.9f, 2.8f, shadows: false);
            acidGlow = strip.GetComponent<Renderer>();
            acidLight.gameObject.AddComponent<LightFlicker>().Configure(acidGlow);
        }

        /// <summary>
        /// A human-size door (1.1 x 2.4 m) on a hallway wall, with a WingGate you can look at from elf height and a
        /// sound from the wing leaking through. It shudders in its frame when Santa walks.
        /// </summary>
        static Transform WingDoor(Transform parent, Mats mats, float x, float z, Vector3 intoHall, string wing, WingSound sound, string message)
        {
            Transform root = OnWall(wing, parent, x, z, intoHall);
            var door = Block("Door (shudders)", root, new Vector3(0.04f, 1.2f, 0f), new Vector3(0.08f, 2.4f, 1.1f), mats.DarkWood, isStatic: false);
            door.AddComponent<ShakeSwing>().Configure(0.6f, rattle: true, stiffness: 90f);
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

            // The wing's sound, from just behind the door.
            var voice = new GameObject("Sound (what's behind the door)");
            voice.transform.SetParent(root, false);
            voice.transform.localPosition = new Vector3(-0.4f, 0.3f, 0f);
            voice.AddComponent<AudioSource>().playOnAwake = false;
            voice.AddComponent<WingAmbience>().Configure(sound, sound == WingSound.Buzz ? 0.35f : 0.55f);
            return root;
        }

        // ---------------------------------------------------------------- light: candles at the corners, dark between

        static void BuildHallLights(Transform hall, Mats mats)
        {
            var lights = Empty("Lights", hall, Vector3.zero);
            // Candle sconces (the safe light) at the turns. No shadows (Series S budget).
            Sconce(lights, mats, 1.5f, -13f, North);   // facing the mouse hole: the first warm thing you see
            Sconce(lights, mats, -10f, -11.5f, East);  // west end, by Wick's panel
            Sconce(lights, mats, 6f, -16f, West);      // the turn south
            Sconce(lights, mats, 5f, -22f, North);     // the turn west
            Sconce(lights, mats, -8f, -20.5f, East);   // where the loop splits
            Sconce(lights, mats, -5f, -27f, West);     // the loop, west side
            Sconce(lights, mats, 1f, -24f, East);      // the loop, east side
            Sconce(lights, mats, -2f, -30f, South);    // where the loop joins
            Sconce(lights, mats, -13f, -31.5f, East);  // the turn south
            Sconce(lights, mats, -6f, -39f, South);    // the last stretch
            Sconce(lights, mats, -5f, -45f, East, 3f); // the entry space, high up

            // Hanging lanterns sway on their chains when Santa walks. The one by the Study is the one you'll watch.
            HangingLantern(lights, mats, -4f, -11.5f, HallCeiling, 1.6f, lit: false);
            HangingLantern(lights, mats, -0.5f, -20.5f, HallCeiling, 1.4f, lit: true);
            HangingLantern(lights, mats, -9f, -40.5f, HallCeiling, 1.6f, lit: false);
            HangingLantern(lights, mats, 0f, -45f, EntryCeiling, 3.2f, lit: true);
        }

        static void Sconce(Transform parent, Mats mats, float x, float z, Vector3 intoHall, float height = 2.1f)
        {
            Transform s = OnWall("Sconce", parent, x, z, intoHall);
            Block("Bracket", s, new Vector3(0.12f, height, 0f), new Vector3(0.25f, 0.3f, 0.12f), mats.Iron, collider: false);
            Part(PrimitiveType.Cylinder, "Candle", s, new Vector3(0.17f, height + 0.3f, 0f), new Vector3(0.1f, 0.15f, 0.1f), mats.DustCream);
            Part(PrimitiveType.Sphere, "Flame", s, new Vector3(0.17f, height + 0.5f, 0f), new Vector3(0.05f, 0.09f, 0.05f), mats.Candle, castShadows: false);
            PointLight("Sconce Light", s, new Vector3(0.45f, height + 0.5f, 0f), Candlelight, 1.3f, 6.5f, shadows: false);
        }

        static void HangingLantern(Transform parent, Mats mats, float x, float z, float ceiling, float chain, bool lit)
        {
            var pivot = Empty("Hanging Lantern (swings)", parent, new Vector3(x, ceiling, z));
            pivot.gameObject.AddComponent<ShakeSwing>().Configure(7f, rattle: false, stiffness: 6f);
            Block("Chain", pivot, new Vector3(0f, -chain * 0.5f, 0f), new Vector3(0.03f, chain, 0.03f), mats.Iron,
                  collider: false, isStatic: false, castShadows: false);
            Material glass = lit ? mats.Candle : mats.Coal;
            Part(PrimitiveType.Cube, "Lantern", pivot, new Vector3(0f, -chain - 0.2f, 0f), new Vector3(0.3f, 0.4f, 0.3f), glass, castShadows: false);
            if (lit) PointLight("Lantern Light", pivot, new Vector3(0f, -chain - 0.4f, 0f), Candlelight, 1.4f, 7f, shadows: false);
        }

        // ---------------------------------------------------------------- dressing: what you read and notice on the way

        static void BuildHallDressing(Transform hall, Mats mats)
        {
            var deco = Empty("Dressing", hall, Vector3.zero);

            // Wick's first hall note, just inside the mouse hole.
            FloorNote(deco, mats, "Wick Note (hall)", new Vector3(-1.1f, 0.003f, HallNorthZ - 1.1f), 25f,
                "a note with a candle flame on it", "another note, the same handwriting",
                "You made it out. Good.\n\n" +
                "Breathe. They don't walk this hall at night. Nobody does.\n\n" +
                "Go right along the wall. The panel with the flame scratched on it is loose. It sticks, so pull it with a friend, both at once.\n\n" +
                "And if the green light under the Study door goes out, keep very still.\n\n" +
                "<i>(a small candle flame)</i>");

            // The hall's rules, nailed low on the wall where elves will read them. Explains why it's empty.
            Transform notice = OnWall("Lights-Out Notice", deco, -2.5f, -13f, North);
            Block("Board", notice, new Vector3(0.015f, 0.5f, 0f), new Vector3(0.03f, 0.42f, 0.32f), mats.Paper);
            Block("Nail", notice, new Vector3(0.035f, 0.69f, 0f), new Vector3(0.02f, 0.02f, 0.02f), mats.Iron, collider: false);
            WallReadable(notice, "a notice, nailed low on the wall", "official, at elf height",
                "NOTICE TO ALL ELVES\n\n" +
                "This hall is CLOSED after lights-out.\n" +
                "No elf is to be in the hall after lights-out.\n" +
                "Elves found outside their cells will be returned to them.\n\n" +
                "The hall is not patrolled at night.\n" +
                "It does not need to be.\n\n" +
                "<i>By order of the Workshop.</i>");

            // Missing-elf posters, put up by other elves, at elf height. Most are just faces; two you can read.
            (float x, float z, Vector3 into)[] posters =
            {
                (6f, -18f, West), (-8f, -23.5f, East), (0.2f, -33f, North), (-2f, -39f, South), (-13f, -38f, East), (-5f, -42.6f, East),
            };
            foreach (var p in posters)
            {
                Transform t = OnWall("Missing Poster", deco, p.x, p.z, p.into);
                Poster(t, mats, 0.45f);
            }
            Transform pip = OnWall("Missing Poster (Pip)", deco, 4f, -23.5f, West);
            Poster(pip, mats, 0.45f);
            WallReadable(pip, "a missing poster", "crayon, and a drawing of an elf with big ears",
                "MISSING\n\n" +
                "PIP\n" +
                "Toy Assembly, night shift.\n" +
                "He's afraid of the dark. He always takes the long way round.\n\n" +
                "If you see him, tell him his sister is still waiting.\n\n" +
                "<i>(somebody has added another tally mark underneath. There are a lot of them.)</i>");
            Transform wanted = OnWall("Wanted Poster (Wick)", deco, -10f, -35f, West);
            Poster(wanted, mats, 0.5f);
            Block("Red Stamp", wanted, new Vector3(0.035f, 0.62f, 0.06f), new Vector3(0.005f, 0.05f, 0.12f), mats.FadedRed, collider: false);
            WallReadable(wanted, "a wanted poster", "printed, official, with a red stamp",
                "WANTED\n\n" +
                "WICK\n" +
                "Candlemaker, second class.\n\n" +
                "Left his post without permission.\n" +
                "If you see him, do not follow him. Do not listen to him.\n" +
                "Report to any guard.\n\n" +
                "<i>(in the corner, scratched very small: a candle flame.)</i>");

            // Something tall has been along here. Scrapes far above the door frames, across from the Study.
            Transform scrapes = OnWall("Scrapes (high up)", deco, -3.2f, -22f, North);
            for (int i = 0; i < 4; i++)
            {
                var g = Block("Scrape", scrapes, new Vector3(0.006f, 3.3f + i * 0.06f, -0.3f + i * 0.17f), new Vector3(0.012f, 1.3f, 0.045f), mats.Ink,
                              collider: false, castShadows: false);
                g.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            }

            // A coat hook bolted far too high. Nothing on it. Whatever hangs there isn't here right now.
            Transform hook = OnWall("Coat Hook (too high)", deco, -5f, -44f, East);
            Block("Plate", hook, new Vector3(0.02f, 4.6f, 0f), new Vector3(0.04f, 0.35f, 0.2f), mats.Iron, collider: false);
            Block("Arm", hook, new Vector3(0.3f, 4.5f, 0f), new Vector3(0.55f, 0.08f, 0.08f), mats.Iron, collider: false);
            Block("Tip", hook, new Vector3(0.55f, 4.62f, 0f), new Vector3(0.08f, 0.25f, 0.08f), mats.Iron, collider: false);

            // The window: snow and a low moon outside. The first look at Act 2. Cold light, not candlelight.
            Transform window = OnWall("Snowy Window", deco, -13f, -36f, East);
            Block("Night Outside", window, new Vector3(0.01f, 2.1f, 0f), new Vector3(0.02f, 2.4f, 1.6f), mats.NightSky, collider: false);
            Part(PrimitiveType.Sphere, "Moon", window, new Vector3(0.015f, 2.9f, 0.45f), new Vector3(0.01f, 0.22f, 0.22f), mats.Moon, castShadows: false);
            Block("Snow Bank", window, new Vector3(0.02f, 1.05f, 0f), new Vector3(0.02f, 0.3f, 1.6f), mats.DustCream, collider: false);
            Block("Mullion V", window, new Vector3(0.04f, 2.1f, 0f), new Vector3(0.06f, 2.4f, 0.06f), mats.DarkWood, collider: false);
            Block("Mullion H", window, new Vector3(0.04f, 2.1f, 0f), new Vector3(0.06f, 0.06f, 1.6f), mats.DarkWood, collider: false);
            Block("Sill", window, new Vector3(0.12f, 0.87f, 0f), new Vector3(0.24f, 0.06f, 1.8f), mats.OldWood);
            SpotLight("Moonlight Through The Window", window, new Vector3(0.3f, 3.2f, 0f), Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(50f, 0f, 0f),
                      Moonlight, 2.2f, 9f, 70f, shadows: false);

            // The dead giant tree, moved into the corner of the entry space. Too big for the hallway.
            var tree = Empty("Dead Giant Tree", deco, new Vector3(3.3f, 0f, -43.6f));
            tree.localScale = Vector3.one * 0.7f;
            Block("Pot", tree, new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1f, 1.4f), mats.FadedRed, isStatic: false);
            Part(PrimitiveType.Cylinder, "Trunk", tree, new Vector3(0f, 2.5f, 0f), new Vector3(0.3f, 1.6f, 0.3f), mats.DarkWood, keepCollider: true);
            var tiers = Empty("Tiers (drooping)", tree, Vector3.zero);
            tiers.localRotation = Quaternion.Euler(0f, 0f, -5f);
            float[] ty = { 1.9f, 3.1f, 4.2f, 5.2f, 6f };
            float[] ts = { 4.2f, 3.4f, 2.6f, 1.8f, 0.9f };
            for (int i = 0; i < ty.Length; i++)
                Part(PrimitiveType.Sphere, "Tier", tiers, new Vector3(0f, ty[i], 0f), new Vector3(ts[i], 1.2f, ts[i]), mats.TiredPine);
            Part(PrimitiveType.Sphere, "Ornament (cracked)", tiers, new Vector3(1.6f, 1.6f, 0.8f), Vector3.one * 0.35f, mats.FadedRed);
            Part(PrimitiveType.Sphere, "Ornament (fallen)", deco, new Vector3(1.4f, 0.12f, -44.6f), Vector3.one * 0.24f, mats.FadedRed);

            // A few crates and a sack in the corners: somewhere to sit, nothing to hide from.
            Vector3[] crates = { new(-9.5f, 0f, -10.6f), new(3.4f, 0f, -32.4f), new(-12.4f, 0f, -41.4f), new(-4.4f, 0f, -48.4f), new(5.4f, 0f, -18.6f) };
            for (int i = 0; i < crates.Length; i++)
            {
                float s = i % 2 == 0 ? 0.8f : 1f;
                Block("Crate", deco, crates[i] + Vector3.up * (s * 0.5f), Vector3.one * s, mats.OldWood);
            }
            Part(PrimitiveType.Sphere, "Toy Sack", deco, new Vector3(-12.3f, 0.4f, -30.7f), new Vector3(1f, 0.8f, 1f), mats.DustCream, keepCollider: true);
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Capsule, "Unfinished Toy (dropped)", deco, new Vector3(-6.2f + i * 0.35f, 0.09f, -28.8f - i * 0.2f),
                     new Vector3(0.18f, 0.16f, 0.18f), i % 2 == 0 ? mats.DustCream : mats.FadedRed, keepCollider: true)
                    .localRotation = Quaternion.Euler(90f, i * 40f, 0f);
        }

        static void FloorNote(Transform parent, Mats mats, string name, Vector3 pos, float yaw, string title, string subtitle, string body)
        {
            var note = Empty(name, parent, pos, yaw);
            Part(PrimitiveType.Cube, "Paper", note, Vector3.zero, new Vector3(0.1f, 0.003f, 0.14f), mats.Paper);
            Part(PrimitiveType.Sphere, "Candle Flame Mark", note, new Vector3(0.025f, 0.002f, -0.045f), new Vector3(0.015f, 0.002f, 0.025f), mats.Candle,
                 castShadows: false);
            var col = note.gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.05f, 0f);
            col.size = new Vector3(0.22f, 0.1f, 0.26f);
            AddNet<ReadableRecord>(note).Configure(title, subtitle, body);
        }

        /// <summary>A paper poster at the given height on a wall (built at an OnWall transform).</summary>
        static void Poster(Transform t, Mats mats, float centerY)
        {
            Block("Paper", t, new Vector3(0.006f, centerY, 0f), new Vector3(0.012f, 0.3f, 0.22f), mats.Paper, collider: false, castShadows: false);
            Part(PrimitiveType.Sphere, "Face", t, new Vector3(0.014f, centerY + 0.04f, 0f), new Vector3(0.005f, 0.1f, 0.09f), mats.Ink, castShadows: false);
        }

        /// <summary>Makes something on a wall readable: a trigger in front of it at elf reach.</summary>
        static void WallReadable(Transform t, string title, string subtitle, string body)
        {
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0.15f, 0.45f, 0f);
            col.size = new Vector3(0.3f, 0.6f, 0.4f);
            AddNet<ReadableRecord>(t).Configure(title, subtitle, body);
        }

        // ---------------------------------------------------------------- Santa walks (unseen)

        /// <summary>
        /// The first time anyone comes round the corner towards the Study door, the green light goes out and Santa's footsteps cross behind
        /// the north wall from east to west, then fade. The whole level shakes for every player. Nothing can catch you.
        /// </summary>
        static void BuildSantaWalk(Transform hall, Mats mats, Light acidLight, Renderer acidGlow)
        {
            var root = Empty("Santa Walks (Study tease)", hall, Vector3.zero);
            Transform from = Empty("Footsteps From", root, new Vector3(2.5f, 0f, -16.5f));
            Transform to = Empty("Footsteps To", root, new Vector3(-9.5f, 0f, -16.5f));
            // The corner where the hallway turns west towards the Study. Everyone has to come round it,
            // and the door is in view from here. His first step lands just behind the wall beside you.
            var zone = new GameObject("Trigger (the corner before the Study)").AddComponent<BoxCollider>();
            zone.transform.SetParent(root, false);
            zone.transform.localPosition = new Vector3(4.5f, 0.4f, -20.3f);
            zone.size = new Vector3(3.2f, 0.8f, 2.4f);
            zone.isTrigger = true;
            AddNet<SantaWalkTrigger>(zone).Configure(from, to, 4, 0.75f, acidLight, acidGlow, mats.DustCream);
        }
    }
}

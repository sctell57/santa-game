using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EvilSanta.Gameplay;
using EvilSanta.Level;
using EvilSanta.Net;
using EvilSanta.Player;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EvilSanta.EditorTools
{
    /// <summary>
    /// Shared graybox kit: palette materials, physics materials, the 0.55 m Elf and Present
    /// prefabs, the indoor-night lighting and Volume profile, the follow camera and block helpers.
    /// Each level lives in its own partial file (GrayboxBuilder.ElfJail.cs) with its own menu item.
    /// Safe to run again: assets are updated in place and the level scene is rebuilt.
    /// </summary>
    public static partial class GrayboxBuilder
    {
        const string Root = "Assets/_Game";
        const string MatDir = Root + "/Art/Materials";
        const string PhysDir = Root + "/Settings/Physics";
        const string PrefabDir = Root + "/Prefabs";

        // Palette from the Art Style Guide (creepy night version, 2026-12-17).
        static readonly Color NightSky = Hex("#141A33");
        static readonly Color Moonlight = Hex("#8FA6E0");
        static readonly Color RoomShadow = Hex("#1C1A24");
        static readonly Color Wallpaper = Hex("#5B4B5A");
        static readonly Color OldWood = Hex("#5A3B2A");
        static readonly Color DustCream = Hex("#B8A88C");
        static readonly Color TiredPine = Hex("#2E5246");
        static readonly Color FadedRed = Hex("#8A3A3A");
        static readonly Color Candlelight = Hex("#FFB45A");
        static readonly Color PresentRed = Hex("#E8434B");
        static readonly Color PresentGold = Hex("#FFB51F");
        static readonly Color ElfTeal = Hex("#18C7B8");
        static readonly Color Coal = Hex("#24212B");
        static readonly Color BloodVelvet = Hex("#6E1424");
        static readonly Color Ink = Hex("#1E2235");
        static readonly Color Paper = Hex("#F2E6CF");

        class Mats
        {
            public Material RoomShadow, Wallpaper, OldWood, DarkWood, DustCream, TiredPine, FadedRed, Candle,
                PresentRed, PresentGold, GoldGlint, ElfTeal, ElfTealGlow, Ink, Paper, Coal, BloodVelvet, Iron,
                NightSky, Moon, PrisonerCloth;
        }

        class Phys
        {
            public PhysicsMaterial Elf, Ice, Prop;
        }

        // ---------------------------------------------------------------- assets

        static void EnsureFolders()
        {
            string[] folders =
            {
                "Art", "Art/Materials", "Audio", "Prefabs", "Scenes", "Settings", "Settings/Physics",
                "Scripts/Network", "Scripts/AI",
            };
            foreach (string f in folders)
            {
                string path = $"{Root}/{f}";
                if (AssetDatabase.IsValidFolder(path)) continue;
                string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            }
            if (!AssetDatabase.IsValidFolder("Assets/ThirdParty")) AssetDatabase.CreateFolder("Assets", "ThirdParty");
        }

        static Mats CreateMaterials() => new Mats
        {
            RoomShadow = Mat("M_RoomShadow", RoomShadow, 0.05f),
            Wallpaper = Mat("M_FadedWallpaper", Wallpaper, 0.1f),
            OldWood = Mat("M_OldWood", OldWood, 0.25f),
            DarkWood = Mat("M_DarkWood", OldWood * 0.6f, 0.3f),
            DustCream = Mat("M_DustCream", DustCream, 0.1f),
            TiredPine = Mat("M_TiredPine", TiredPine, 0.1f),
            FadedRed = Mat("M_FadedRed", FadedRed, 0.2f),
            Candle = Mat("M_Candlelight_Emissive", Candlelight, 0.2f, emission: Candlelight * 3f),
            PresentRed = Mat("M_PresentRed", PresentRed, 0.35f),
            PresentGold = Mat("M_PresentGold", PresentGold, 0.45f),
            GoldGlint = Mat("M_GoldGlint_Emissive", PresentGold, 0.7f, emission: PresentGold * 1.6f),
            ElfTeal = Mat("M_ElfTeal", ElfTeal, 0.3f),
            ElfTealGlow = Mat("M_ElfTeal_Emissive", ElfTeal, 0.3f, emission: ElfTeal * 2f),
            Ink = Mat("M_Ink", Ink, 0.4f),
            Paper = Mat("M_Paper", Paper, 0.1f),
            Coal = Mat("M_Coal", Coal, 0.3f),
            BloodVelvet = Mat("M_BloodVelvet", BloodVelvet, 0.25f),
            Iron = Mat("M_Iron", Hex("#3A3640"), 0.55f, metallic: 0.6f),
            NightSky = Mat("M_NightSky_Emissive", NightSky, 0f, emission: NightSky * 1.5f),
            Moon = Mat("M_Moon_Emissive", Moonlight, 0f, emission: Moonlight * 2f),
            PrisonerCloth = Mat("M_PrisonerCloth", Hex("#4A4F4C"), 0.1f),
        };

        static Material Mat(string name, Color color, float smoothness, Color? emission = null, float metallic = 0f)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(lit);
                AssetDatabase.CreateAsset(m, path);
            }
            color.a = 1f;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Phys CreatePhysicsMaterials() => new Phys
        {
            Elf = PhysMat("PM_Elf_Frictionless", 0f, 0f, 0f, PhysicsMaterialCombine.Minimum),
            Ice = PhysMat("PM_Ice", 0.02f, 0.02f, 0f, PhysicsMaterialCombine.Minimum),
            Prop = PhysMat("PM_Present", 0.6f, 0.7f, 0.2f, PhysicsMaterialCombine.Average),
        };

        static PhysicsMaterial PhysMat(string name, float dynamicFriction, float staticFriction, float bounce, PhysicsMaterialCombine combine)
        {
            string path = $"{PhysDir}/{name}.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null)
            {
                pm = new PhysicsMaterial(name);
                AssetDatabase.CreateAsset(pm, path);
            }
            pm.dynamicFriction = dynamicFriction;
            pm.staticFriction = staticFriction;
            pm.bounciness = bounce;
            pm.frictionCombine = combine;
            pm.bounceCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        /// <summary>
        /// Keeps your tuned ElfTuning, except once: if it still has the Week 1 numbers for the
        /// 1.1 m elf (jump above 1 m), it's reset to the 0.55 m defaults.
        /// </summary>
        static ElfTuning LoadTuning()
        {
            ElfTuning tuning = LoadOrCreate<ElfTuning>(Root + "/Settings/ElfTuning.asset");
            if (tuning.jumpHeight > 1f)
            {
                string keepName = tuning.name;
                var fresh = ScriptableObject.CreateInstance<ElfTuning>();
                EditorUtility.CopySerialized(fresh, tuning);
                Object.DestroyImmediate(fresh);
                tuning.name = keepName;
                EditorUtility.SetDirty(tuning);
                Debug.Log("[Evil Santa] ElfTuning still had the 1.1 m elf numbers, so it was reset for the 0.55 m elf.");
            }
            return tuning;
        }

        /// <summary>Global Volume values from the Art Style Guide, indoor night.</summary>
        static VolumeProfile LoadOrCreateNightVolumeProfile(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null) return existing;

            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);

            var tonemap = p.Add<Tonemapping>();
            tonemap.mode.Override(TonemappingMode.Neutral);

            var color = p.Add<ColorAdjustments>();
            color.postExposure.Override(-0.2f);
            color.contrast.Override(20f);
            color.saturation.Override(-15f);

            var wb = p.Add<WhiteBalance>();
            wb.temperature.Override(-10f);

            var bloom = p.Add<Bloom>();
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.7f);

            var smh = p.Add<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(0.92f, 0.93f, 1.1f, 0f));     // cold blue-violet shadows
            smh.highlights.Override(new Vector4(1.06f, 1.0f, 0.92f, 0f));  // warm highlights

            var vignette = p.Add<Vignette>();
            vignette.intensity.Override(0.35f);
            vignette.smoothness.Override(0.4f);

            var grain = p.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.15f);

            foreach (VolumeComponent c in p.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            EditorUtility.SetDirty(p);
            return p;
        }

        // ---------------------------------------------------------------- prefabs

        static GameObject CreateElfPrefab(Mats mats, Phys phys, ElfTuning tuning)
        {
            // 0.55 m tall (knee height to a human), head about 40% of height, big mitts,
            // hat tip glows in team color so teammates read in the dark (Art Style Guide).
            var root = new GameObject("Elf") { tag = "Player" };

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = 0.55f;
            capsule.radius = 0.14f;
            capsule.center = new Vector3(0f, 0.275f, 0f);
            capsule.sharedMaterial = phys.Elf;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 10f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            BuildElfBody(visual, mats.ElfTeal, mats.Paper, mats.ElfTeal, mats.ElfTealGlow, mats.FadedRed, mats.Ink);

            // Flashlight beam: off until the elf picks up a flashlight.
            var beam = SpotLight("Flashlight Beam", root.transform, new Vector3(0.1f, 0.3f, 0.12f), Quaternion.Euler(4f, 0f, 0f),
                                 Hex("#FFE9C7"), 4f, 7f, 50f, shadows: true);
            beam.enabled = false;

            // Networking: this is the player prefab. Your own elf simulates itself and sends its
            // position (Owner-mode NetworkTransform); everyone else's elves are kinematic puppets.
            var netObj = root.AddComponent<NetworkObject>();
            netObj.DontDestroyWithOwner = false;
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.SyncRotAngleX = nt.SyncRotAngleZ = false;
            root.AddComponent<NetworkRigidbody>();

            var input = root.AddComponent<ElfInput>();
            var motor = root.AddComponent<ElfMotor>();
            var grabber = root.AddComponent<ElfGrabber>();
            var interactor = root.AddComponent<ElfInteractor>();
            var flashlight = root.AddComponent<ElfFlashlight>();
            root.AddComponent<ElfNetwork>();
            SetRef(motor, "tuning", tuning);
            SetRef(motor, "input", input);
            SetRef(flashlight, "beam", beam);
            // Off until ElfNetwork switches them on for your own elf.
            input.enabled = motor.enabled = grabber.enabled = interactor.enabled = false;

            string path = $"{PrefabDir}/Elf.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            RefreshPrefabNetworkId(prefab);
            return prefab;
        }

        /// <summary>The 0.55 m elf body out of primitives, feet at the parent's origin, facing +Z.</summary>
        static void BuildElfBody(Transform parent, Material body, Material skin, Material hat, Material hatTip, Material mitts, Material eyes)
        {
            Part(PrimitiveType.Capsule, "Body", parent, new Vector3(0f, 0.18f, 0f), new Vector3(0.28f, 0.18f, 0.25f), body);
            Part(PrimitiveType.Sphere, "Head", parent, new Vector3(0f, 0.42f, 0f), Vector3.one * 0.23f, skin);
            Part(PrimitiveType.Cube, "Eyes", parent, new Vector3(0f, 0.44f, 0.105f), new Vector3(0.11f, 0.03f, 0.02f), eyes);
            Part(PrimitiveType.Sphere, "Nose", parent, new Vector3(0f, 0.41f, 0.12f), Vector3.one * 0.04f, mitts);
            var h = Part(PrimitiveType.Cylinder, "Hat", parent, new Vector3(0f, 0.55f, -0.01f), new Vector3(0.18f, 0.07f, 0.18f), hat);
            h.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Part(PrimitiveType.Sphere, "HatTip", parent, new Vector3(0f, 0.635f, -0.04f), Vector3.one * 0.065f, hatTip);
            Part(PrimitiveType.Sphere, "MittL", parent, new Vector3(-0.17f, 0.21f, 0.03f), Vector3.one * 0.09f, mitts);
            Part(PrimitiveType.Sphere, "MittR", parent, new Vector3(0.17f, 0.21f, 0.03f), Vector3.one * 0.09f, mitts);
        }

        static void CreatePresentPrefabs(Mats mats, Phys phys)
        {
            // Sized for elf hands (Art Style Guide): small 0.3 m (one elf) to big 0.6 m (two elves).
            CreatePresentPrefab("Present_Small", 0.3f, 1.5f, mats.PresentRed, mats.PresentGold, phys);
            CreatePresentPrefab("Present_Medium", 0.45f, 3f, mats.PresentGold, mats.PresentRed, phys);
            CreatePresentPrefab("Present_Big", 0.6f, 6f, mats.PresentRed, mats.PresentGold, phys);
        }

        static GameObject CreatePresentPrefab(string name, float size, float mass, Material wrap, Material ribbon, Phys phys)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            root.name = name;
            root.transform.localScale = Vector3.one * size;
            root.GetComponent<Renderer>().sharedMaterial = wrap;
            root.GetComponent<Collider>().sharedMaterial = phys.Prop;

            // Ribbons are visual only (children of a scaled cube, so sizes are relative).
            Part(PrimitiveType.Cube, "RibbonX", root.transform, Vector3.zero, new Vector3(1.02f, 1.02f, 0.18f), ribbon);
            Part(PrimitiveType.Cube, "RibbonZ", root.transform, Vector3.zero, new Vector3(0.18f, 1.02f, 1.02f), ribbon);
            Part(PrimitiveType.Sphere, "Bow", root.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.35f, 0.2f, 0.35f), ribbon);

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            MakeNetworkedProp(root);
            root.AddComponent<Grabbable>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            RefreshPrefabNetworkId(prefab);
            return prefab;
        }

        // ---------------------------------------------------------------- scene

        /// <summary>Art Style Guide "Lighting (indoor night)": moonlight only through windows, near-black ambient, dark fog.</summary>
        static Light SetupIndoorNightLighting(Quaternion moonRotation)
        {
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = Moonlight;
            moon.intensity = 0.35f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = moonRotation;
            RenderSettings.sun = moon;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#1E2540");
            RenderSettings.ambientEquatorColor = Hex("#2A2633");
            RenderSettings.ambientGroundColor = Hex("#141219");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = RoomShadow;
            RenderSettings.fogDensity = 0.02f;

            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.3f;
            return moon;
        }

        /// <summary>Stephen wants first person (Dec 2026). Set false to go back to the orbiting camera.</summary>
        static readonly bool FirstPersonCamera = true;

        /// <summary>
        /// The scene's one camera. It waits at the first spawn (behind the host/join menu) and
        /// latches onto your own elf when it spawns (ElfNetwork calls ElfMotor.BindCamera).
        /// </summary>
        static void SetupCamera(Pose firstSpawn)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RoomShadow;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camGo.AddComponent<CinemachineBrain>();

            var pivot = new GameObject("Camera Pivot").AddComponent<ElfCameraRig>();
            pivot.transform.SetPositionAndRotation(firstSpawn.position + Vector3.up * 0.44f, firstSpawn.rotation);
            SetBool(pivot, "firstPerson", FirstPersonCamera);
            SetFloat(pivot, "eyeHeight", 0.44f);
            SetFloat(pivot, "pivotHeight", 0.45f);
            SetFloat(pivot, "minPitch", FirstPersonCamera ? -80f : -50f);
            SetFloat(pivot, "maxPitch", FirstPersonCamera ? 80f : 70f);
            SetFloat(pivot, "startPitch", FirstPersonCamera ? 0f : 3f);

            var vcamGo = new GameObject("Elf Camera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Follow = pivot.transform;
            vcam.Lens.NearClipPlane = 0.02f;
            vcam.Lens.FarClipPlane = 80f;

            if (FirstPersonCamera)
            {
                // Eyes of a 0.55 m elf: 44 cm off the floor, so every table is a roof.
                vcam.Lens.FieldOfView = 75f;
                vcamGo.AddComponent<CinemachineHardLockToTarget>();
                vcamGo.AddComponent<CinemachineRotateWithFollowTarget>();
            }
            else
            {
                // Style guide: about 2.5 m behind and 1 m up, close to the floor so furniture looms.
                vcam.Lens.FieldOfView = 60f;
                var follow = vcamGo.AddComponent<CinemachineThirdPersonFollow>();
                follow.ShoulderOffset = new Vector3(0.15f, 0.25f, 0f);
                follow.VerticalArmLength = 0.3f;
                follow.CameraSide = 0.6f;
                follow.CameraDistance = 2.5f;
                follow.Damping = new Vector3(0.1f, 0.3f, 0.3f);
                follow.AvoidObstacles.Enabled = true;
                follow.AvoidObstacles.CollisionFilter = Physics.DefaultRaycastLayers;
                follow.AvoidObstacles.IgnoreTag = "Player";
                follow.AvoidObstacles.CameraRadius = 0.1f;
                follow.AvoidObstacles.DampingIntoCollision = 0.05f;
                follow.AvoidObstacles.DampingFromCollision = 0.4f;
            }
        }


        // ---------------------------------------------------------------- networking

        /// <summary>
        /// A physics prop everyone sees move: whoever owns it simulates it (host at first; bumping or
        /// grabbing it hands it to that player). Stays when its owner leaves (ownership goes back to the host).
        /// </summary>
        static void MakeNetworkedProp(GameObject go)
        {
            var no = go.AddComponent<NetworkObject>();
            no.DontDestroyWithOwner = true;
            var nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            go.AddComponent<NetworkRigidbody>();
        }

        /// <summary>Add a networked component (Interactable, LevelExit...), with the NetworkObject it needs.</summary>
        static T AddNet<T>(GameObject go) where T : Component
        {
            if (!go.TryGetComponent(out NetworkObject _)) go.AddComponent<NetworkObject>();
            return go.AddComponent<T>();
        }

        static T AddNet<T>(Component c) where T : Component => AddNet<T>(c.gameObject);

        static readonly MethodInfo NetworkObjectOnValidate =
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>
        /// Netcode matches objects between players by an id baked from the asset/scene. Objects created
        /// by script before the asset is saved can miss it, so recompute it after saving.
        /// </summary>
        static void RefreshPrefabNetworkId(GameObject prefab)
        {
            if (prefab == null || !prefab.TryGetComponent(out NetworkObject no) || NetworkObjectOnValidate == null) return;
            NetworkObjectOnValidate.Invoke(no, null);
            EditorUtility.SetDirty(no);
            PrefabUtility.SavePrefabAsset(prefab);
        }

        static void RefreshSceneNetworkIds(Scene scene, string path)
        {
            if (NetworkObjectOnValidate != null)
            {
                foreach (NetworkObject no in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    NetworkObjectOnValidate.Invoke(no, null);
                    EditorUtility.SetDirty(no);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>NetworkManager (host-client, Unity Transport, player prefab = Elf) and the host/join menu.</summary>
        static void SetupNetworking(GameObject elfPrefab)
        {
            var list = LoadOrCreate<NetworkPrefabsList>(Root + "/Settings/NetworkPrefabs.asset");
            if (!list.Contains(elfPrefab)) list.Add(new NetworkPrefab { Prefab = elfPrefab });
            EditorUtility.SetDirty(list);

            var go = new GameObject("NetworkManager");
            var nm = go.AddComponent<NetworkManager>();
            var utp = go.AddComponent<UnityTransport>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = utp;
            nm.NetworkConfig.PlayerPrefab = elfPrefab;
            if (!nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(list))
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            // Scene management must stay on: with it off, joining players delete their copies of the
            // level's networked objects (toys, doors, pickups) and expect prefabs to respawn them.
            // With it on, a player who already has the host's level open reuses those objects.
            nm.NetworkConfig.EnableSceneManagement = true;
            nm.NetworkConfig.ConnectionApproval = false;

            new GameObject("Session Menu (host / join)").AddComponent<SessionMenu>();
        }

        // ---------------------------------------------------------------- building blocks

        static GameObject Block(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
                                bool collider = true, bool isStatic = true, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = isStatic;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
                              bool keepCollider = false, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        static Transform Empty(string name, Transform parent, Vector3 localPos, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static Light PointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        static Light SpotLight(string name, Transform parent, Vector3 localPos, Quaternion localRot, Color color,
                               float intensity, float range, float angle, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        // ---------------------------------------------------------------- helpers

        static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[Evil Santa] {target.GetType().Name}.{field} not found"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[Evil Santa] {target.GetType().Name}.{field} not found"); return; }
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[Evil Santa] {target.GetType().Name}.{field} not found"); return; }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddSceneToBuild(string path)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
    }
}

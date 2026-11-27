using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR;
using Unity.AI.Navigation;
using Filler.Core;
using Filler.Gameplay;
using Filler.Movement;
using Filler.UI;
using Filler.Visual;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using Filler.Modes;
using Filler.Monster;
using Filler.Network;
using Filler.Safety;
#endif

namespace Filler.EditorTools
{
    /// <summary>
    /// FILLER &gt; Build Greybox Park
    /// Builds the whole playable scene from primitives: Ticket Plaza lobby, Lemur Land park (funhouse, carousel,
    /// climbing tower, staff building), the log flume, the spectator booth, the VR lemur rig, the Filler mascot,
    /// all 4 game modes, and the NetworkLemur prefab. Re-run it any time to regenerate.
    /// </summary>
    public static class FillerBuilder
    {
        const string Root = "Assets/FILLER";
        const string Gen = Root + "/Generated";
        const string ScenePath = Root + "/Scenes/FillerPark.unity";

        static readonly Dictionary<string, Material> mats = new();
        static Shader ps1;

        [MenuItem("FILLER/Build Greybox Park", priority = 1)]
        public static void Build()
        {
#if !PHOTON_UNITY_NETWORKING
            EditorUtility.DisplayDialog("FILLER",
                "Import Photon PUN 2 (free) from the Asset Store first, then run FILLER > Build Greybox Park again.\n\nSee README.md.",
                "OK");
#else
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ps1 = Shader.Find("FILLER/PS1 Lit");
            if (!ps1) { EditorUtility.DisplayDialog("FILLER", "Shader 'FILLER/PS1 Lit' not found. Is URP installed?", "OK"); return; }

            SetupLayers();
            Folders();
            MakeMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var world = new GameObject("World").transform;
            var systems = new GameObject("Systems").transform;

            // --- lighting ---
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.45f, 0.5f, 0.8f);
            moon.intensity = 0.12f;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.sun = moon;

            BuildPlaza(world, out var lobbySpawn, out var prizeCounter, out var clockOut);
            BuildPark(world, out var parkSpawns, out var wanderPoints, out var keycardSpawns, out var fuses, out var fillerSpawn, out var monsterSpawn);
            BuildFlume(world, out var flumeSpawns, out var logs, out var water, out var lurker, out var flumeBounds);
            BuildBooth(world, out var spectatorSpawn);

            // --- nav mesh for the Filler ---
            var navGo = new GameObject("NavMesh");
            var surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.layerMask = 1 << Layers.Default;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            if (surface.navMeshData)
            {
                string navPath = Gen + "/FillerPark_NavMesh.asset";
                AssetDatabase.DeleteAsset(navPath);
                AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            }

            // --- Filler mascot ---
            var filler = BuildFiller(fillerSpawn, wanderPoints);

            // --- player rig ---
            var rig = BuildRig(lobbySpawn.position);

            // --- systems ---
            var boot = systems.gameObject.AddComponent<NetworkBootstrap>();
            boot.lobbySpawn = lobbySpawn;

            var relayGo = new GameObject("NoiseRelay");
            relayGo.transform.SetParent(systems);
            relayGo.AddComponent<PhotonView>();
            relayGo.AddComponent<NoiseRelay>();

            systems.gameObject.AddComponent<PlayerSafety>();
            systems.gameObject.AddComponent<AntiCheat>();
            systems.gameObject.AddComponent<LanternMode>();
            systems.gameObject.AddComponent<RetroSettings>();
            var refs = systems.gameObject.AddComponent<ShaderRefs>();
            refs.ps1 = ps1;
            refs.sonar = Shader.Find("FILLER/Sonar SeeThrough");
            refs.text = Shader.Find("FILLER/Text");

            var rmGo = new GameObject("RoundManager");
            rmGo.transform.SetParent(systems);
            var rm = rmGo.AddComponent<RoundManager>();
            rm.lobbySpawn = lobbySpawn;
            rm.spectatorSpawn = spectatorSpawn;
            rm.filler = filler;

            var loot = Mode<LootRunMode>(rmGo.transform, "Mode_LootRun");
            loot.roundSeconds = 600f; loot.minPlayers = 1; loot.usesFillerAI = true;
            loot.spawnPoints = parkSpawns;
            loot.keycardSpawns = keycardSpawns;

            var hunt = Mode<PlayAsMonsterMode>(rmGo.transform, "Mode_BeFiller");
            hunt.roundSeconds = 120f; hunt.minPlayers = 2; hunt.usesFillerAI = false;
            hunt.spawnPoints = parkSpawns;
            hunt.monsterSpawn = monsterSpawn;

            var flume = Mode<LogFlumeMode>(rmGo.transform, "Mode_LogFlume");
            flume.roundSeconds = 180f; flume.minPlayers = 1; flume.usesFillerAI = false;
            flume.spawnPoints = flumeSpawns;
            flume.logs = logs;
            flume.waterSurface = water;
            flume.lurker = lurker;
            flume.flumeArea = flumeBounds;

            var escape = Mode<EscapeRunMode>(rmGo.transform, "Mode_EscapeRun");
            escape.roundSeconds = 480f; escape.minPlayers = 1; escape.usesFillerAI = true;
            escape.spawnPoints = parkSpawns;
            escape.fuseBoxes = fuses;

            rm.modes = new GameModeBase[] { loot, hunt, flume, escape };

            BuildNetworkLemurPrefab();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.02f, 0.035f);
            RenderSettings.fogDensity = 0.06f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.06f, 0.05f, 0.07f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = rig;
            EditorUtility.DisplayDialog("FILLER", "Lemur Land is built.\n\nScene: " + ScenePath +
                "\n\nTick 'Offline Mode' on Systems > NetworkBootstrap to test alone, or add your Photon App ID to play online.", "Let's go");
#endif
        }

#if PHOTON_UNITY_NETWORKING
        // =====================================================================
        // setup
        // =====================================================================

        static void SetupLayers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var tm = new SerializedObject(assets[0]);
            var layers = tm.FindProperty("layers");
            void Set(int i, string n)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = n;
                else if (p.stringValue != n) Debug.LogWarning($"[FILLER] Layer {i} is '{p.stringValue}', FILLER expects '{n}'.");
            }
            Set(Layers.Player, "Player");
            Set(Layers.Loot, "Loot");
            Set(Layers.Monster, "Monster");
            tm.ApplyModifiedProperties();

            // your own body never bumps into prizes you carry or into the monster
            Physics.IgnoreLayerCollision(Layers.Player, Layers.Loot, true);
            Physics.IgnoreLayerCollision(Layers.Player, Layers.Monster, true);
            Physics.IgnoreLayerCollision(Layers.Player, Layers.Player, true);
        }

        static void Folders()
        {
            foreach (var f in new[] { Gen, Root + "/Scenes", Root + "/Resources" })
                if (!AssetDatabase.IsValidFolder(f))
                {
                    var parent = Path.GetDirectoryName(f).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(f));
                }
        }

        delegate Color Pattern(int x, int y);

        static Texture2D Tex(string name, Pattern p)
        {
            string path = Gen + "/tex_" + name + ".asset";
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = name };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    tex.SetPixel(x, y, p(x, y));
            tex.Apply();
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static float N(int x, int y, int s = 0) => Mathf.PerlinNoise(x * 0.31f + s * 7.1f, y * 0.29f + s * 3.3f);

        static void MakeMaterials()
        {
            mats.Clear();
            var concrete = Tex("concrete", (x, y) => Color.Lerp(new Color(0.25f, 0.24f, 0.23f), new Color(0.42f, 0.4f, 0.38f), N(x, y)));
            var planks = Tex("planks", (x, y) => Color.Lerp(new Color(0.22f, 0.13f, 0.07f), new Color(0.42f, 0.27f, 0.14f), N(x, y * 8, 1)) * (y % 8 == 0 ? 0.5f : 1f));
            var tent = Tex("tent", (x, y) => ((x / 8) % 2 == 0 ? new Color(0.55f, 0.08f, 0.1f) : new Color(0.75f, 0.7f, 0.62f)) * (0.8f + 0.2f * N(x, y, 2)));
            var tiles = Tex("tiles", (x, y) => (((x / 8) + (y / 8)) % 2 == 0 ? new Color(0.35f, 0.32f, 0.4f) : new Color(0.15f, 0.13f, 0.18f)) * (0.8f + 0.3f * N(x, y, 3)));
            var metal = Tex("metal", (x, y) => Color.Lerp(new Color(0.2f, 0.22f, 0.25f), new Color(0.45f, 0.3f, 0.2f), N(x, y, 4) * N(x, y, 5) * 1.6f));
            var water = Tex("water", (x, y) => Color.Lerp(new Color(0.02f, 0.08f, 0.1f), new Color(0.1f, 0.25f, 0.28f), N(x, y, 6)));
            var fur = Tex("fur", (x, y) => Color.Lerp(new Color(0.8f, 0.8f, 0.8f), Color.white, N(x * 3, y, 7)));
            var white = Tex("white", (x, y) => Color.white);

            Mat("Concrete", concrete, Color.white, 6f);
            Mat("Planks", planks, Color.white, 2f);
            Mat("Tent", tent, Color.white, 1f);
            Mat("Tiles", tiles, Color.white, 4f);
            Mat("Metal", metal, Color.white, 2f);
            Mat("Water", water, Color.white, 3f, new Color(0f, 0.04f, 0.05f));
            Mat("Fur", fur, Color.white, 1f);
            Mat("Plain", white, Color.white, 1f);
            Mat("Glow", white, Color.white, 1f, new Color(1f, 0.85f, 0.4f));
            Mat("Mascot", fur, new Color(0.85f, 0.55f, 0.75f), 1f);

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var screen = new Material(unlit ? unlit : ps1) { name = "Screen" };
            SaveMat(screen);
            mats["Screen"] = screen;
        }

        static void Mat(string name, Texture2D tex, Color color, float tiling, Color? emission = null)
        {
            var m = new Material(ps1) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one * tiling);
            m.SetColor("_BaseColor", color);
            m.SetColor("_Emission", emission ?? Color.black);
            SaveMat(m);
            mats[name] = m;
        }

        static void SaveMat(Material m)
        {
            string path = Gen + "/mat_" + m.name + ".mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
        }

        static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == path)) list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // =====================================================================
        // primitive helpers
        // =====================================================================

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, string mat,
            bool collider = true, int layer = Layers.Default, Quaternion? rot = null, bool local = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            if (local) { go.transform.localPosition = pos; go.transform.localRotation = rot ?? Quaternion.identity; }
            else { go.transform.position = pos; go.transform.rotation = rot ?? Quaternion.identity; }
            go.transform.localScale = scale;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null && mats.TryGetValue(mat, out var m)) go.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return go;
        }

        static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, string mat, float yaw = 0f)
            => Prim(PrimitiveType.Cube, name, parent, center, size, mat, true, Layers.Default, Quaternion.Euler(0, yaw, 0));

        static GameObject Tint(GameObject go, Color c, Color? emission = null)
        {
            var r = go.GetComponent<Renderer>();
            string baseName = r.sharedMaterial.name.Split('_')[0];
            string key = baseName + "_" + ColorUtility.ToHtmlStringRGB(c) + (emission.HasValue ? "_e" + ColorUtility.ToHtmlStringRGB(emission.Value) : "");
            if (!mats.TryGetValue(key, out var m))
            {
                m = new Material(r.sharedMaterial) { name = key };
                m.SetColor("_BaseColor", c);
                if (emission.HasValue) m.SetColor("_Emission", emission.Value);
                SaveMat(m);
                mats[key] = m;
            }
            r.sharedMaterial = m;
            return go;
        }

        static TextMesh Sign(Transform parent, string text, Vector3 pos, float yaw, float lineHeight, Color color, bool local = false)
        {
            var go = new GameObject("Sign_" + text.Split('\n')[0]);
            go.transform.SetParent(parent, false);
            if (local) { go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, yaw, 0); }
            else { go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0); }
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.fontSize = 64;
            tm.characterSize = lineHeight * 10f / 64f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            return tm;
        }

        /// <summary>A wall along X or Z with an optional doorway gap in the middle.</summary>
        static void Wall(Transform parent, Vector3 from, Vector3 to, float height, string mat, float gap = 0f, float thickness = 0.4f)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            Vector3 n = dir / len;
            float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
            if (gap <= 0f)
            {
                Box("Wall", parent, (from + to) / 2f + Vector3.up * height / 2f, new Vector3(thickness, height, len), mat, yaw);
                return;
            }
            float seg = (len - gap) / 2f;
            Box("Wall", parent, from + n * seg / 2f + Vector3.up * height / 2f, new Vector3(thickness, height, seg), mat, yaw);
            Box("Wall", parent, to - n * seg / 2f + Vector3.up * height / 2f, new Vector3(thickness, height, seg), mat, yaw);
            // lintel above the door
            Box("Lintel", parent, (from + to) / 2f + Vector3.up * (height - 0.4f), new Vector3(thickness, 0.8f, gap), mat, yaw);
        }

        static Transform Point(Transform parent, string name, Vector3 pos, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.rotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        static void LampPost(Transform parent, Vector3 pos, Color color)
        {
            Prim(PrimitiveType.Cylinder, "LampPost", parent, pos + Vector3.up * 1.6f, new Vector3(0.12f, 1.6f, 0.12f), "Metal");
            Tint(Prim(PrimitiveType.Sphere, "Bulb", parent, pos + Vector3.up * 3.3f, Vector3.one * 0.35f, "Glow", false), color, color);
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = pos + Vector3.up * 3.1f;
            l.type = LightType.Point;
            l.range = 9f;
            l.color = color;
            l.shadows = LightShadows.None;
            l.gameObject.AddComponent<FlickerLight>();
        }

        static void Loot(Transform parent, string name, Vector3 pos, int tickets, PrimitiveType shape, Vector3 scale, Color color, bool keycard = false)
        {
            var go = Prim(shape, name, parent, pos, scale, "Plain", true, Layers.Loot);
            Tint(go, color, color * 0.35f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var pv = go.AddComponent<PhotonView>();
            pv.OwnershipTransfer = OwnershipOption.Takeover;
            pv.Synchronization = ViewSynchronization.UnreliableOnChange;
            var item = go.AddComponent<LootItem>();
            item.displayName = name;
            item.tickets = tickets;
            item.isKeycard = keycard;
            pv.ObservedComponents = new List<Component> { item };
        }

        // =====================================================================
        // areas
        // =====================================================================

        static void BuildPlaza(Transform world, out Transform lobbySpawn, out PrizeCounter counter, out ExitZone clockOut)
        {
            var plaza = new GameObject("TicketPlaza (lobby)").transform;
            plaza.SetParent(world);

            Box("Ground", world, new Vector3(0, -0.5f, 30f), new Vector3(140f, 1f, 140f), "Concrete");
            Box("PlazaFloor", plaza, new Vector3(0, 0.02f, 0), new Vector3(18f, 0.05f, 22f), "Tiles");

            // fence around the plaza (front side opens into the park)
            Wall(plaza, new Vector3(-9, 0, -11), new Vector3(9, 0, -11), 2.2f, "Metal");
            Wall(plaza, new Vector3(-9, 0, -11), new Vector3(-9, 0, 11), 2.2f, "Metal");
            Wall(plaza, new Vector3(9, 0, -11), new Vector3(9, 0, 11), 2.2f, "Metal");

            // entrance arch
            Box("ArchL", plaza, new Vector3(-4, 3f, 11.5f), new Vector3(0.8f, 6f, 0.8f), "Tent");
            Box("ArchR", plaza, new Vector3(4, 3f, 11.5f), new Vector3(0.8f, 6f, 0.8f), "Tent");
            Box("ArchTop", plaza, new Vector3(0, 6.3f, 11.5f), new Vector3(9.6f, 1.2f, 0.8f), "Tent");
            Sign(plaza, "LEMUR LAND", new Vector3(0, 6.3f, 11.05f), 0f, 0.8f, new Color(1f, 0.75f, 0.3f));
            Sign(plaza, "CLOSED FOREVER", new Vector3(0, 5.3f, 11.05f), 0f, 0.3f, new Color(0.9f, 0.2f, 0.2f));

            lobbySpawn = Point(plaza, "LobbySpawn", new Vector3(0, 0.05f, -4f), 0f);
            Sign(plaza, "TICKET PLAZA\nturn your left palm to your face\n(or press Y) for the menu", new Vector3(0, 2.0f, 1.5f), 0f, 0.2f, new Color(1f, 0.9f, 0.8f));

            // prize counter
            var counterGo = new GameObject("PrizeCounter");
            counterGo.transform.SetParent(plaza);
            counterGo.transform.position = new Vector3(-5f, 0.6f, 6f);
            Box("CounterBase", counterGo.transform, new Vector3(-5f, 0.25f, 6f), new Vector3(1.6f, 0.5f, 1.6f), "Planks");
            Box("CounterBack", counterGo.transform, new Vector3(-5f, 1.2f, 6.85f), new Vector3(1.6f, 2.4f, 0.1f), "Tent");
            counter = counterGo.AddComponent<PrizeCounter>();
            counter.potLabel = Sign(counterGo.transform, "PRIZE COUNTER", new Vector3(-5f, 2.1f, 6.78f), 0f, 0.18f, Color.yellow);

            // clock-out turnstiles (LOOT RUN exit)
            Box("Turnstile1", plaza, new Vector3(4.5f, 0.5f, 6f), new Vector3(0.2f, 1f, 2f), "Metal");
            Box("Turnstile2", plaza, new Vector3(6.5f, 0.5f, 6f), new Vector3(0.2f, 1f, 2f), "Metal");
            var co = new GameObject("ClockOut (LootRun exit)");
            co.transform.SetParent(plaza);
            co.transform.position = new Vector3(5.5f, 1.5f, 6f);
            clockOut = co.AddComponent<ExitZone>();
            clockOut.mode = GameModeId.LootRun;
            clockOut.size = new Vector3(1.8f, 3f, 2f);
            clockOut.label = Sign(co.transform, "", new Vector3(5.5f, 2.6f, 6f), 0f, 0.15f, Color.green);

            LampPost(plaza, new Vector3(-7, 0, -8), new Color(1f, 0.6f, 0.3f));
            LampPost(plaza, new Vector3(7, 0, -8), new Color(1f, 0.6f, 0.3f));
            LampPost(plaza, new Vector3(-7, 0, 8), new Color(0.6f, 0.3f, 1f));

            // mode signs, so new players know what's what
            Sign(plaza, "LOOT RUN - prizes > Prize Counter > clock out\nBE FILLER - one of you is the monster\nLOG FLUME - don't touch the water\nESCAPE RUN - fix 3 fuses, open the back gate",
                new Vector3(8.7f, 1.6f, 0), 90f, 0.14f, new Color(0.9f, 0.85f, 0.75f));
            Sign(plaza, "IT CAN HEAR YOU", new Vector3(-8.7f, 1.6f, 0), -90f, 0.45f, new Color(0.8f, 0.1f, 0.15f));
        }

        static void BuildPark(Transform world, out Transform[] spawns, out Transform[] wander, out Transform[] keycardSpawns,
            out FuseBox[] fuses, out Transform fillerSpawn, out Transform monsterSpawn)
        {
            var park = new GameObject("Park").transform;
            park.SetParent(world);

            // perimeter (z 12 .. 72), front has the entrance gap, back has the locked back gate
            Wall(park, new Vector3(-30, 0, 12), new Vector3(30, 0, 12), 6f, "Planks", 8f);
            Wall(park, new Vector3(-30, 0, 12), new Vector3(-30, 0, 72), 6f, "Planks");
            Wall(park, new Vector3(30, 0, 12), new Vector3(30, 0, 72), 6f, "Planks");
            Wall(park, new Vector3(-30, 0, 72), new Vector3(30, 0, 72), 6f, "Planks", 5f);

            // front shutter: drops in ESCAPE RUN and BE FILLER
            var shutter = Box("FrontShutter", park, new Vector3(0, 2.5f, 12f), new Vector3(8f, 5f, 0.3f), "Metal");
            shutter.AddComponent<ModeBarrier>();

            // back gate (ESCAPE RUN)
            var gate = Box("BackGate", park, new Vector3(0, 2.5f, 72f), new Vector3(5f, 5f, 0.3f), "Metal");
            gate.AddComponent<PropDoor>().roomProperty = Props.GateOpen;
            Sign(park, "EXIT", new Vector3(0, 5.6f, 71.7f), 0f, 0.5f, new Color(0.2f, 1f, 0.3f));
            var outside = new GameObject("BackGateExit (EscapeRun)");
            outside.transform.SetParent(park);
            outside.transform.position = new Vector3(0, 1.5f, 76f);
            var ez = outside.AddComponent<ExitZone>();
            ez.mode = GameModeId.EscapeRun;
            ez.size = new Vector3(8f, 3f, 5f);
            Box("ExitPad", park, new Vector3(0, 0.03f, 76f), new Vector3(8f, 0.06f, 6f), "Tiles");
            ez.label = Sign(outside.transform, "", new Vector3(0, 3.2f, 73f), 0f, 0.3f, Color.green);

            // --- funhouse (west) ---
            var fh = new GameObject("Funhouse").transform;
            fh.SetParent(park);
            Vector3 c = new(-15f, 0, 36f);
            Wall(fh, c + new Vector3(-7, 0, -7), c + new Vector3(7, 0, -7), 6f, "Tent", 3f);
            Wall(fh, c + new Vector3(-7, 0, 7), c + new Vector3(7, 0, 7), 6f, "Tent", 3f);
            Wall(fh, c + new Vector3(-7, 0, -7), c + new Vector3(-7, 0, 7), 6f, "Tent");
            Wall(fh, c + new Vector3(7, 0, -7), c + new Vector3(7, 0, 7), 6f, "Tent", 3f);
            Box("FunhouseRoof", fh, c + new Vector3(0, 6.2f, 0), new Vector3(14.4f, 0.4f, 14.4f), "Tent");
            Box("FunhouseFloor", fh, c + new Vector3(0, 0.03f, 0), new Vector3(14f, 0.06f, 14f), "Tiles");
            // maze inside
            Wall(fh, c + new Vector3(-7, 0, -2), c + new Vector3(3, 0, -2), 3f, "Plain", 2f, 0.3f);
            Wall(fh, c + new Vector3(-3, 0, 3), c + new Vector3(7, 0, 3), 3f, "Plain", 2f, 0.3f);
            Wall(fh, c + new Vector3(0, 0, -7), c + new Vector3(0, 0, -2), 3f, "Plain", 0f, 0.3f);
            Sign(fh, "FUNHOUSE", c + new Vector3(0, 6.9f, -7.3f), 0f, 0.6f, new Color(1f, 0.4f, 0.8f));
            Sign(fh, "HA HA HA", c + new Vector3(-6.7f, 2f, 0), -90f, 0.5f, new Color(0.6f, 0.1f, 0.1f));
            fillerSpawn = Point(fh, "FillerCloset", c + new Vector3(-4.5f, 0, 5f), 180f);
            var light1 = new GameObject("FunhouseLight").AddComponent<Light>();
            light1.transform.SetParent(fh);
            light1.transform.position = c + new Vector3(0, 4.5f, 0);
            light1.type = LightType.Point; light1.range = 10f; light1.color = new Color(1f, 0.2f, 0.4f);
            light1.gameObject.AddComponent<FlickerLight>();

            // --- carousel (east) ---
            var car = new GameObject("Carousel").transform;
            car.SetParent(park);
            Vector3 cc = new(13f, 0, 32f);
            Prim(PrimitiveType.Cylinder, "Platform", car, cc + Vector3.up * 0.25f, new Vector3(10f, 0.25f, 10f), "Planks");
            Prim(PrimitiveType.Cylinder, "Roof", car, cc + Vector3.up * 4.6f, new Vector3(11f, 0.2f, 11f), "Tent");
            Prim(PrimitiveType.Cylinder, "CenterPole", car, cc + Vector3.up * 2.4f, new Vector3(1.2f, 2.2f, 1.2f), "Tent");
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                Vector3 p = cc + new Vector3(Mathf.Cos(a) * 3.8f, 0, Mathf.Sin(a) * 3.8f);
                Prim(PrimitiveType.Cylinder, "Pole", car, p + Vector3.up * 2.4f, new Vector3(0.08f, 2.2f, 0.08f), "Metal");
                // a "horse": a box body + head, tilted
                var horse = Box("Horse", car, p + Vector3.up * 1.4f, new Vector3(0.35f, 0.5f, 1.1f), "Plain", -a * Mathf.Rad2Deg);
                Tint(horse, i % 2 == 0 ? new Color(0.8f, 0.75f, 0.7f) : new Color(0.3f, 0.2f, 0.25f));
            }
            Sign(car, "CAROUSEL", cc + new Vector3(0, 5.4f, -5.6f), 0f, 0.5f, new Color(1f, 0.85f, 0.3f));

            // --- climbing tower (old drop ride) ---
            var tower = new GameObject("DropTower").transform;
            tower.SetParent(park);
            Vector3 tc = new(16f, 0, 58f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -1.5f : 1.5f, z = i < 2 ? -1.5f : 1.5f;
                Box("Leg", tower, tc + new Vector3(x, 7f, z), new Vector3(0.4f, 14f, 0.4f), "Metal");
            }
            for (int h = 2; h < 14; h += 2)
                Box("Rung", tower, tc + new Vector3(0, h, h % 4 == 0 ? -1.5f : 1.5f), new Vector3(3.4f, 0.3f, 0.3f), "Metal");
            Box("TopDeck", tower, tc + new Vector3(0, 14f, 0), new Vector3(4f, 0.3f, 4f), "Planks");
            Sign(tower, "DROP OF DOOM", tc + new Vector3(0, 15f, -2.1f), 0f, 0.4f, new Color(1f, 0.3f, 0.2f));

            // --- staff building (locked by keycard) ---
            var staff = new GameObject("StaffBuilding").transform;
            staff.SetParent(park);
            Vector3 sc = new(-20f, 0, 62f);
            Wall(staff, sc + new Vector3(-5, 0, -4), sc + new Vector3(5, 0, -4), 4f, "Metal", 2f);
            Wall(staff, sc + new Vector3(-5, 0, 4), sc + new Vector3(5, 0, 4), 4f, "Metal");
            Wall(staff, sc + new Vector3(-5, 0, -4), sc + new Vector3(-5, 0, 4), 4f, "Metal");
            Wall(staff, sc + new Vector3(5, 0, -4), sc + new Vector3(5, 0, 4), 4f, "Metal");
            Box("StaffRoof", staff, sc + new Vector3(0, 4.2f, 0), new Vector3(10.4f, 0.4f, 8.4f), "Metal");
            var door = Box("StaffDoor", staff, sc + new Vector3(0, 1.6f, -4f), new Vector3(2f, 3.2f, 0.2f), "Planks");
            door.AddComponent<PropDoor>().roomProperty = Props.StaffDoor;
            Sign(staff, "STAFF ONLY", sc + new Vector3(0, 3.6f, -4.25f), 0f, 0.35f, new Color(1f, 0.2f, 0.2f));
            var reader = Box("KeycardReader", staff, sc + new Vector3(1.6f, 1.3f, -4.25f), new Vector3(0.25f, 0.35f, 0.1f), "Metal");
            var lamp = Prim(PrimitiveType.Sphere, "ReaderLamp", reader.transform, new Vector3(0, 0.6f, -0.6f), Vector3.one * 0.3f, "Glow", false, 0, null, true);
            var kr = reader.AddComponent<KeycardReader>();
            kr.lamp = lamp.GetComponent<Renderer>();

            // --- loot ---
            var lootRoot = new GameObject("Loot").transform;
            lootRoot.SetParent(park);
            Color gold = new(1f, 0.8f, 0.2f), plush = new(0.8f, 0.4f, 0.7f), gem = new(0.3f, 0.9f, 1f);
            Vector3[] tokenSpots =
            {
                new(-18, 0.3f, 32), new(-11, 0.3f, 40), new(-13, 0.3f, 31), new(13, 0.8f, 28), new(9, 0.8f, 35),
                new(16, 14.4f, 58), new(0, 0.3f, 50), new(-25, 0.3f, 20), new(25, 0.3f, 20), new(-5, 0.3f, 66)
            };
            for (int i = 0; i < tokenSpots.Length; i++)
            {
                bool isPlush = i % 3 == 0;
                Loot(lootRoot, isPlush ? "PrizePlush" : "GoldenToken", tokenSpots[i], isPlush ? 15 : 10,
                    isPlush ? PrimitiveType.Capsule : PrimitiveType.Cylinder,
                    isPlush ? new Vector3(0.18f, 0.15f, 0.18f) : new Vector3(0.16f, 0.02f, 0.16f), isPlush ? plush : gold);
            }
            // big prizes behind the staff door
            Loot(lootRoot, "JeweledCrown", sc + new Vector3(-2, 0.4f, 1), 40, PrimitiveType.Sphere, Vector3.one * 0.2f, gem);
            Loot(lootRoot, "JeweledCrown", sc + new Vector3(2, 0.4f, 1), 40, PrimitiveType.Sphere, Vector3.one * 0.2f, gem);
            Loot(lootRoot, "GoldenTicketBox", sc + new Vector3(0, 0.4f, 2.5f), 60, PrimitiveType.Cube, Vector3.one * 0.25f, gold);
            Loot(lootRoot, "StaffKeycard", new Vector3(-14, 0.3f, 38), 0, PrimitiveType.Cube, new Vector3(0.12f, 0.01f, 0.08f), new Color(1f, 0.1f, 0.1f), true);

            keycardSpawns = new[]
            {
                Point(lootRoot, "KeycardSpawn1", new Vector3(-14, 0.3f, 38)),
                Point(lootRoot, "KeycardSpawn2", new Vector3(13, 0.8f, 36)),
                Point(lootRoot, "KeycardSpawn3", new Vector3(16, 14.4f, 59)),
                Point(lootRoot, "KeycardSpawn4", new Vector3(25, 0.3f, 66)),
            };

            // --- fuse boxes (ESCAPE RUN) ---
            Vector3[] fuseSpots = { c + new Vector3(5.5f, 1.3f, 5.8f), cc + new Vector3(0, 1.3f, -0.7f), tc + new Vector3(0, 1.3f, -1.8f) };
            fuses = new FuseBox[fuseSpots.Length];
            for (int i = 0; i < fuseSpots.Length; i++)
            {
                var fb = Box("FuseBox" + (i + 1), park, fuseSpots[i], new Vector3(0.45f, 0.6f, 0.2f), "Metal");
                fb.AddComponent<PhotonView>();
                var f = fb.AddComponent<FuseBox>();
                f.index = i;
                var fl = Prim(PrimitiveType.Sphere, "Lamp", fb.transform, new Vector3(0, 0.62f, 0), Vector3.one * 0.25f, "Glow", false, 0, null, true);
                f.lamp = fl.GetComponent<Renderer>();
                f.label = Sign(fb.transform, "FUSE", new Vector3(0, 0f, -0.6f), 0f, 0.08f, Color.white, true);
                f.label.transform.localScale = new Vector3(1f / 0.45f, 1f / 0.6f, 1f / 0.2f) * 0.5f;
            }

            // --- lights ---
            LampPost(park, new Vector3(-5, 0, 20), new Color(1f, 0.55f, 0.25f));
            LampPost(park, new Vector3(6, 0, 46), new Color(0.4f, 0.6f, 1f));
            LampPost(park, new Vector3(-6, 0, 56), new Color(1f, 0.3f, 0.3f));
            LampPost(park, new Vector3(22, 0, 44), new Color(1f, 0.55f, 0.25f));

            // --- points ---
            var pts = new GameObject("Points").transform;
            pts.SetParent(park);
            spawns = new Transform[6];
            for (int i = 0; i < spawns.Length; i++) spawns[i] = Point(pts, "ParkSpawn" + i, new Vector3(-5 + i * 2f, 0.05f, 15f), 0f);
            monsterSpawn = Point(pts, "FillerPlayerSpawn", new Vector3(0, 0.05f, 66f), 180f);
            Vector3[] wp =
            {
                new(-15, 0, 32), new(-15, 0, 40), new(-12, 0, 44), new(13, 0, 25), new(20, 0, 32), new(0, 0, 30),
                new(0, 0, 50), new(16, 0, 52), new(-20, 0, 55), new(-25, 0, 20), new(25, 0, 20), new(10, 0, 66)
            };
            wander = new Transform[wp.Length];
            for (int i = 0; i < wp.Length; i++) wander[i] = Point(pts, "Wander" + i, wp[i]);
        }

        static void BuildFlume(Transform world, out Transform[] spawns, out SinkingLog[] logs, out Transform water,
            out Transform lurker, out Bounds bounds)
        {
            var fl = new GameObject("LogFlume").transform;
            fl.SetParent(world);
            float x = 45f, z0 = 18f, z1 = 64f, waterY = 1.0f;

            // slippery trough walls you can't climb along
            var left = Box("TroughL", fl, new Vector3(x - 3.2f, 2f, (z0 + z1) / 2f), new Vector3(0.4f, 4f, z1 - z0), "Planks");
            var right = Box("TroughR", fl, new Vector3(x + 3.2f, 2f, (z0 + z1) / 2f), new Vector3(0.4f, 4f, z1 - z0), "Planks");
            left.AddComponent<SurfaceSlip>().slip = 0.85f;
            right.AddComponent<SurfaceSlip>().slip = 0.85f;

            var w = Prim(PrimitiveType.Cube, "Water", fl, new Vector3(x, waterY - 0.03f, (z0 + z1) / 2f), new Vector3(6f, 0.06f, z1 - z0), "Water", false);
            water = Point(fl, "WaterSurface", new Vector3(x, waterY, (z0 + z1) / 2f));

            Box("StartDock", fl, new Vector3(x, waterY + 0.1f, z0 - 2f), new Vector3(6.4f, 0.4f, 4f), "Planks");
            Box("FinishDock", fl, new Vector3(x, waterY + 0.1f, z1 + 2f), new Vector3(6.4f, 0.4f, 4f), "Planks");
            Sign(fl, "LOG FLUME\nDON'T SPLASH", new Vector3(x, 4.5f, z0 + 0.5f), 0f, 0.45f, new Color(0.4f, 0.9f, 1f));

            var finish = new GameObject("FinishZone");
            finish.transform.SetParent(fl);
            finish.transform.position = new Vector3(x, waterY + 1.5f, z1 + 2f);
            var fz = finish.AddComponent<ExitZone>();
            fz.mode = GameModeId.LogFlume;
            fz.propertyToSet = Props.Finished;
            fz.size = new Vector3(6f, 3f, 3.6f);
            fz.label = Sign(finish.transform, "", new Vector3(x, waterY + 3f, z1 + 3.9f), 0f, 0.4f, Color.green);

            var list = new List<SinkingLog>();
            int idx = 0;
            for (float z = z0 + 1.5f; z < z1 - 0.5f; z += 2.3f)
            {
                float off = ((idx % 3) - 1) * 1.6f;
                var log = Prim(PrimitiveType.Cylinder, "Log" + idx, fl, new Vector3(x + off, waterY + 0.05f, z), new Vector3(0.7f, 0.9f, 0.7f), "Planks",
                    true, Layers.Default, Quaternion.Euler(0, 0, 90));
                var s = log.AddComponent<SinkingLog>();
                s.index = idx;
                list.Add(s);
                idx++;
            }
            logs = list.ToArray();

            var lurk = Prim(PrimitiveType.Capsule, "TheThingInTheWater", fl, new Vector3(x, -2, 40), new Vector3(1.2f, 1.6f, 1.2f), "Plain", false);
            Tint(lurk, new Color(0.05f, 0.08f, 0.07f));
            Tint(Prim(PrimitiveType.Sphere, "EyeL", lurk.transform, new Vector3(-0.2f, 0.75f, -0.4f), Vector3.one * 0.15f, "Glow", false, 0, null, true), Color.white, Color.white);
            Tint(Prim(PrimitiveType.Sphere, "EyeR", lurk.transform, new Vector3(0.2f, 0.75f, -0.4f), Vector3.one * 0.15f, "Glow", false, 0, null, true), Color.white, Color.white);
            lurk.SetActive(false);
            lurker = lurk.transform;

            spawns = new Transform[6];
            for (int i = 0; i < 6; i++) spawns[i] = Point(fl, "FlumeSpawn" + i, new Vector3(x - 2.5f + i, waterY + 0.35f, z0 - 2.5f), 0f);
            bounds = new Bounds(new Vector3(x, waterY, (z0 + z1) / 2f), new Vector3(6.2f, 6f, z1 - z0));

            var l = new GameObject("FlumeLight").AddComponent<Light>();
            l.transform.SetParent(fl);
            l.transform.position = new Vector3(x, 6f, 40f);
            l.type = LightType.Point; l.range = 30f; l.intensity = 0.8f; l.color = new Color(0.3f, 0.7f, 0.9f);
        }

        static void BuildBooth(Transform world, out Transform spawn)
        {
            var booth = new GameObject("SpectatorBooth").transform;
            booth.SetParent(world);
            Vector3 c = new(0, 15f, -20f);
            Box("BoothFloor", booth, c, new Vector3(6f, 0.3f, 6f), "Tiles");
            Box("BoothRoof", booth, c + Vector3.up * 3.2f, new Vector3(6f, 0.3f, 6f), "Tent");
            Wall(booth, c + new Vector3(-3, 0, -3), c + new Vector3(3, 0, -3), 3.2f, "Metal");
            Wall(booth, c + new Vector3(-3, 0, 3), c + new Vector3(3, 0, 3), 3.2f, "Metal");
            Wall(booth, c + new Vector3(-3, 0, -3), c + new Vector3(-3, 0, 3), 3.2f, "Metal");
            Wall(booth, c + new Vector3(3, 0, -3), c + new Vector3(3, 0, 3), 3.2f, "Metal");
            spawn = Point(booth, "SpectatorSpawn", c + new Vector3(0, 0.2f, -1.5f), 0f);
            Sign(booth, "SPECTATOR BOOTH\nMONSTER CAM", c + new Vector3(0, 2.8f, 2.7f), 0f, 0.2f, new Color(1f, 0.4f, 0.4f));

            var screen = Prim(PrimitiveType.Quad, "MonsterCamScreen", booth, c + new Vector3(0, 1.6f, 2.75f), new Vector3(3.2f, 1.8f, 1f), null, false);
            screen.transform.rotation = Quaternion.Euler(0, 0, 0);
            screen.GetComponent<Renderer>().sharedMaterial = mats["Screen"];

            var camGo = new GameObject("MonsterCam");
            camGo.transform.SetParent(booth);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            var mc = camGo.AddComponent<MonsterCam>();
            mc.screen = screen.GetComponent<Renderer>();

            var l = new GameObject("BoothLight").AddComponent<Light>();
            l.transform.SetParent(booth);
            l.transform.position = c + Vector3.up * 2.5f;
            l.type = LightType.Point; l.range = 6f; l.intensity = 0.7f;
        }

        // =====================================================================
        // the Filler mascot
        // =====================================================================

        static void MascotLook(Transform parent, float scale, bool collidersOff = true)
        {
            Color pink = new(0.85f, 0.55f, 0.75f), dark = new(0.08f, 0.05f, 0.06f);
            int layer = Layers.Monster;
            GameObject P(PrimitiveType t, string n, Vector3 p, Vector3 s, string m) => Prim(t, n, parent, p * scale, s * scale, m, !collidersOff, layer, null, true);

            P(PrimitiveType.Sphere, "MascotHead", new Vector3(0, 0, 0), new Vector3(0.9f, 0.85f, 0.85f), "Mascot");
            P(PrimitiveType.Sphere, "EarL", new Vector3(-0.42f, 0.38f, 0), new Vector3(0.35f, 0.35f, 0.12f), "Mascot");
            P(PrimitiveType.Sphere, "EarR", new Vector3(0.42f, 0.38f, 0), new Vector3(0.35f, 0.35f, 0.12f), "Mascot");
            Tint(P(PrimitiveType.Sphere, "EyeL", new Vector3(-0.18f, 0.1f, 0.38f), new Vector3(0.2f, 0.24f, 0.1f), "Plain"), dark);
            Tint(P(PrimitiveType.Sphere, "EyeR", new Vector3(0.18f, 0.1f, 0.38f), new Vector3(0.2f, 0.24f, 0.1f), "Plain"), dark);
            Tint(P(PrimitiveType.Sphere, "PupilL", new Vector3(-0.17f, 0.12f, 0.43f), Vector3.one * 0.04f, "Glow"), Color.white, Color.white);
            Tint(P(PrimitiveType.Sphere, "PupilR", new Vector3(0.19f, 0.12f, 0.43f), Vector3.one * 0.04f, "Glow"), Color.white, Color.white);
            // the grin
            Tint(P(PrimitiveType.Cube, "Grin", new Vector3(0, -0.17f, 0.4f), new Vector3(0.52f, 0.13f, 0.05f), "Plain"), new Color(0.95f, 0.92f, 0.85f));
            for (int i = 0; i < 6; i++)
                Tint(P(PrimitiveType.Cube, "Tooth", new Vector3(-0.22f + i * 0.088f, -0.17f, 0.43f), new Vector3(0.012f, 0.13f, 0.01f), "Plain"), dark);
            _ = pink;
        }

        static FillerMascotAI BuildFiller(Transform spawn, Transform[] wander)
        {
            var go = new GameObject("FILLER (mascot)");
            go.layer = Layers.Monster;
            go.transform.SetPositionAndRotation(spawn.position, spawn.rotation);

            Prim(PrimitiveType.Capsule, "Body", go.transform, new Vector3(0, 1.1f, 0), new Vector3(0.9f, 1.1f, 0.7f), "Mascot", false, Layers.Monster, null, true);
            Prim(PrimitiveType.Cylinder, "ArmL", go.transform, new Vector3(-0.6f, 1.0f, 0.1f), new Vector3(0.14f, 0.8f, 0.14f), "Mascot", false, Layers.Monster, Quaternion.Euler(10, 0, 8), true);
            Prim(PrimitiveType.Cylinder, "ArmR", go.transform, new Vector3(0.6f, 1.0f, 0.1f), new Vector3(0.14f, 0.8f, 0.14f), "Mascot", false, Layers.Monster, Quaternion.Euler(10, 0, -8), true);
            var head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.localPosition = new Vector3(0, 2.35f, 0.05f);
            head.localRotation = Quaternion.Euler(8f, 0, 6f); // slightly broken tilt
            MascotLook(head, 1f);

            var eyes = new GameObject("Eyes").transform;
            eyes.SetParent(head, false);
            eyes.localPosition = new Vector3(0, 0.1f, 0.45f);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.45f;
            agent.height = 2.7f;
            agent.angularSpeed = 300f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.3f;

            var pv = go.AddComponent<PhotonView>();
            pv.Synchronization = ViewSynchronization.UnreliableOnChange;
            var ai = go.AddComponent<FillerMascotAI>();
            ai.eyes = eyes;
            ai.wanderPoints = wander;
            ai.musicBox = go.AddComponent<AudioSource>();
            ai.stingSource = head.gameObject.AddComponent<AudioSource>();
            ai.stingSource.spatialBlend = 1f;
            pv.ObservedComponents = new List<Component> { ai };

            var glow = new GameObject("GrinLight").AddComponent<Light>();
            glow.transform.SetParent(head, false);
            glow.transform.localPosition = new Vector3(0, -0.1f, 0.8f);
            glow.type = LightType.Point; glow.range = 2.5f; glow.intensity = 0.6f; glow.color = new Color(1f, 0.4f, 0.6f);
            return ai;
        }

        // =====================================================================
        // local VR rig
        // =====================================================================

        static GameObject BuildRig(Vector3 at)
        {
            var root = new GameObject("LemurRig (local player)");
            root.layer = Layers.Player;
            root.transform.position = at;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var bodyCol = root.AddComponent<CapsuleCollider>();
            bodyCol.radius = 0.2f;
            bodyCol.height = 0.75f;
            bodyCol.center = new Vector3(0, 0.9f, 0);

            var space = new GameObject("TrackingSpace").transform;
            space.SetParent(root.transform, false);

            var head = new GameObject("Head (camera)");
            head.layer = Layers.Player;
            head.tag = "MainCamera";
            head.transform.SetParent(space, false);
            head.transform.localPosition = new Vector3(0, 1.4f, 0);
            var cam = head.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 120f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.02f, 0.035f);
            head.AddComponent<AudioListener>();
            head.AddComponent<TrackedNode>().node = XRNode.Head;
            var headCol = head.AddComponent<SphereCollider>();
            headCol.radius = 0.15f;

            var lt = new GameObject("LeftController").transform;
            lt.SetParent(space, false);
            lt.localPosition = new Vector3(-0.25f, 1.0f, 0.2f);
            lt.gameObject.AddComponent<TrackedNode>().node = XRNode.LeftHand;
            var rt = new GameObject("RightController").transform;
            rt.SetParent(space, false);
            rt.localPosition = new Vector3(0.25f, 1.0f, 0.2f);
            rt.gameObject.AddComponent<TrackedNode>().node = XRNode.RightHand;

            Color handColor = new(0.12f, 0.1f, 0.1f);
            var lh = new GameObject("LeftHand").transform;
            lh.SetParent(root.transform, false);
            lh.position = lt.position;
            Tint(Prim(PrimitiveType.Sphere, "Paw", lh, Vector3.zero, Vector3.one * 0.085f, "Fur", false, Layers.Player, null, true), handColor);
            var rh = new GameObject("RightHand").transform;
            rh.SetParent(root.transform, false);
            rh.position = rt.position;
            Tint(Prim(PrimitiveType.Sphere, "Paw", rh, Vector3.zero, Vector3.one * 0.085f, "Fur", false, Layers.Player, null, true), handColor);

            var tip = new GameObject("Fingertip").transform;
            tip.SetParent(rh, false);
            tip.localPosition = new Vector3(0, -0.01f, 0.07f);
            Tint(Prim(PrimitiveType.Sphere, "TipDot", tip, Vector3.zero, Vector3.one * 0.015f, "Glow", false, Layers.Player, null, true), Color.white, Color.white);

            var loco = root.AddComponent<ArmLocomotion>();
            loco.headCollider = headCol;
            loco.bodyCollider = bodyCol;
            loco.leftHandTracked = lt;
            loco.rightHandTracked = rt;
            loco.leftHandFollower = lh;
            loco.rightHandFollower = rh;
            loco.locomotionLayers = Layers.ClimbMask;

            var lr = root.AddComponent<LocalRig>();
            lr.head = head.transform;
            lr.leftTracked = lt; lr.rightTracked = rt;
            lr.leftHand = lh; lr.rightHand = rh;
            lr.fingertip = tip;
            lr.locomotion = loco;

            root.AddComponent<SnapTurn>().locomotion = loco;
            root.AddComponent<MovementNoise>().locomotion = loco;
            var voice = head.AddComponent<VoiceNoise>();
            voice.head = head.transform;

            var gl = lh.gameObject.AddComponent<GrabHand>(); gl.hand = Hand.Left; gl.locomotion = loco;
            var gr = rh.gameObject.AddComponent<GrabHand>(); gr.hand = Hand.Right; gr.locomotion = loco;

            // flashlight
            var flGo = new GameObject("Flashlight");
            flGo.transform.SetParent(rh, false);
            flGo.transform.localPosition = new Vector3(0, 0, 0.05f);
            var spot = flGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 16f;
            spot.spotAngle = 45f;
            spot.intensity = 2.2f;
            spot.color = new Color(1f, 0.95f, 0.8f);
            spot.shadows = LightShadows.None;
            var fl = rh.gameObject.AddComponent<Flashlight>();
            fl.spot = spot;
            fl.hand = Hand.Right;

            // wrist menu
            var wm = lh.gameObject.AddComponent<WristMenu>();
            wm.wrist = lh;
            wm.head = head.transform;
            wm.panelMaterial = mats["Plain"];

            // toast text in front of your face
            var toastGo = new GameObject("Toast");
            toastGo.transform.SetParent(head.transform, false);
            var toastText = Sign(toastGo.transform, "", new Vector3(0, -0.05f, 0.9f), 0f, 0.035f, new Color(1f, 0.9f, 0.85f), true);
            toastGo.AddComponent<Toast>().text = toastText;

            // jumpscare face
            var faceRoot = new GameObject("JumpscareFace").transform;
            faceRoot.SetParent(head.transform, false);
            faceRoot.localPosition = new Vector3(0, 0, 0.45f);
            faceRoot.localRotation = Quaternion.Euler(0f, 180f, 0f); // face you
            MascotLook(faceRoot, 0.7f);
            var js = head.AddComponent<Jumpscare>();
            js.face = faceRoot.gameObject;

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = Layers.Player;
            return root;
        }

        // =====================================================================
        // network lemur prefab (what other players see)
        // =====================================================================

        static void BuildNetworkLemurPrefab()
        {
            var root = new GameObject("NetworkLemur");
            Color grey = new(0.55f, 0.53f, 0.5f), dark = new(0.08f, 0.07f, 0.07f), white = new(0.92f, 0.9f, 0.86f);
            var fur = new List<Renderer>();

            var head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            var lemurFace = new GameObject("LemurFace").transform;
            lemurFace.SetParent(head, false);
            GameObject P(Transform parent, PrimitiveType t, string n, Vector3 p, Vector3 s, string m)
                => Prim(t, n, parent, p, s, m, false, Layers.Player, null, true);

            fur.Add(P(lemurFace, PrimitiveType.Sphere, "Skull", Vector3.zero, new Vector3(0.26f, 0.24f, 0.26f), "Fur").GetComponent<Renderer>());
            fur.Add(P(lemurFace, PrimitiveType.Sphere, "EarL", new Vector3(-0.12f, 0.11f, -0.02f), new Vector3(0.09f, 0.11f, 0.04f), "Fur").GetComponent<Renderer>());
            fur.Add(P(lemurFace, PrimitiveType.Sphere, "EarR", new Vector3(0.12f, 0.11f, -0.02f), new Vector3(0.09f, 0.11f, 0.04f), "Fur").GetComponent<Renderer>());
            Tint(P(lemurFace, PrimitiveType.Sphere, "Mask", new Vector3(0, 0.01f, 0.09f), new Vector3(0.2f, 0.12f, 0.1f), "Plain"), white);
            Tint(P(lemurFace, PrimitiveType.Sphere, "EyeL", new Vector3(-0.05f, 0.02f, 0.13f), Vector3.one * 0.055f, "Glow"), new Color(1f, 0.6f, 0.1f), new Color(1f, 0.55f, 0.1f));
            Tint(P(lemurFace, PrimitiveType.Sphere, "EyeR", new Vector3(0.05f, 0.02f, 0.13f), Vector3.one * 0.055f, "Glow"), new Color(1f, 0.6f, 0.1f), new Color(1f, 0.55f, 0.1f));
            Tint(P(lemurFace, PrimitiveType.Sphere, "Snout", new Vector3(0, -0.04f, 0.14f), new Vector3(0.07f, 0.05f, 0.08f), "Plain"), dark);

            var monster = new GameObject("FillerCostume").transform;
            monster.SetParent(head, false);
            monster.localPosition = new Vector3(0, 0.05f, 0);
            MascotLook(monster, 0.45f);
            monster.gameObject.SetActive(false);

            var hat = new GameObject("HatAnchor").transform;
            hat.SetParent(head, false);
            hat.localPosition = new Vector3(0, 0.12f, 0);

            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            fur.Add(P(body, PrimitiveType.Capsule, "Torso", Vector3.zero, new Vector3(0.26f, 0.28f, 0.22f), "Fur").GetComponent<Renderer>());
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                var seg = P(body, PrimitiveType.Cylinder, "Tail" + i,
                    new Vector3(0, -0.15f + t * 0.6f, -0.18f - Mathf.Sin(t * 2.4f) * 0.25f),
                    new Vector3(0.06f, 0.05f, 0.06f), "Plain");
                seg.transform.localRotation = Quaternion.Euler(-60f + t * 90f, 0, 0);
                Tint(seg, i % 2 == 0 ? dark : white);
            }

            var lh = new GameObject("LeftHand").transform;
            lh.SetParent(root.transform, false);
            Tint(P(lh, PrimitiveType.Sphere, "Paw", Vector3.zero, Vector3.one * 0.085f, "Fur"), dark);
            var rh = new GameObject("RightHand").transform;
            rh.SetParent(root.transform, false);
            Tint(P(rh, PrimitiveType.Sphere, "Paw", Vector3.zero, Vector3.one * 0.085f, "Fur"), dark);
            var spot = new GameObject("Flashlight").AddComponent<Light>();
            spot.transform.SetParent(rh, false);
            spot.type = LightType.Spot; spot.range = 16f; spot.spotAngle = 45f; spot.intensity = 2.2f;
            spot.color = new Color(1f, 0.95f, 0.8f);
            spot.enabled = false;

            var tag = Sign(root.transform, "LEMUR", new Vector3(0, 0.35f, 0), 0f, 0.06f, Color.white, true);

            var voiceSrc = head.gameObject.AddComponent<AudioSource>();
            voiceSrc.spatialBlend = 1f;
            voiceSrc.playOnAwake = false;

            var pv = root.AddComponent<PhotonView>();
            pv.Synchronization = ViewSynchronization.UnreliableOnChange;
            var np = root.AddComponent<NetworkPlayer>();
            np.head = head; np.leftHand = lh; np.rightHand = rh; np.body = body;
            np.handLight = spot;
            np.nameTag = tag;
            np.hatAnchor = hat;
            np.furRenderers = fur.ToArray();
            np.lemurLook = lemurFace.gameObject;
            np.monsterLook = monster.gameObject;
            pv.ObservedComponents = new List<Component> { np };

            string path = Root + "/Resources/NetworkLemur.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        static T Mode<T>(Transform parent, string name) where T : GameModeBase
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<PhotonView>();
            return go.AddComponent<T>();
        }
#endif
    }
}

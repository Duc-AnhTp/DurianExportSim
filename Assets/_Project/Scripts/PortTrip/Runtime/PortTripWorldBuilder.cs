using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripWorldBuilder : MonoBehaviour
    {
        public Material StandardMaterialTemplate;
        public Material TransparentMaterialTemplate;

        public Vector3 TruckSpawnPos { get; private set; } = new Vector3(-52f, 0f, -26f);
        public Quaternion TruckSpawnRot { get; private set; } = Quaternion.Euler(0f, 90f, 0f); // Facing +X East
        public Vector3[] RoadRecoveryPoints { get; private set; }

        public readonly Dictionary<CheckpointId, Vector3> CheckpointPositions = new Dictionary<CheckpointId, Vector3>
        {
            { CheckpointId.Warehouse, new Vector3(52f, 0f, -8f) },
            { CheckpointId.Quarantine, new Vector3(-18f, 0f, 2f) },
            { CheckpointId.Port, new Vector3(32f, 0f, 28f) }
        };

        public System.Action<CheckpointId> OnCheckpointTriggered;

        Material _waterMat;
        Transform _cargoShip;
        Transform _quarantineArm;
        Transform _beaconRoot;
        Transform _beaconRing;
        bool _quarantineOpen;

        readonly List<GameObject> _leg1Chevrons = new List<GameObject>();
        readonly List<GameObject> _leg2Chevrons = new List<GameObject>();
        readonly List<GameObject> _leg3Chevrons = new List<GameObject>();
        readonly Dictionary<string, TextMeshPro> _signs = new Dictionary<string, TextMeshPro>();

        readonly List<Material> _matPool = new List<Material>();
        Material _stdBase;
        Material _transBase;

        public void BuildWorld(TMP_FontAsset uiFont)
        {
            _stdBase = StandardMaterialTemplate != null ? StandardMaterialTemplate : new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
            _transBase = TransparentMaterialTemplate != null ? TransparentMaterialTemplate : new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default"));

            SetupLightingAndAtmosphere();

            var worldRoot = new GameObject("PortWorld").transform;
            worldRoot.SetParent(transform, false);

            BuildWaterAndIslets(worldRoot);
            BuildQuayAndPerimeter(worldRoot);
            BuildRoadsAndMarkings(worldRoot);
            BuildEntranceGate(worldRoot, uiFont);
            BuildWarehouseStation(worldRoot, uiFont);
            BuildQuarantineStation(worldRoot, uiFont);
            BuildPortAndShipStation(worldRoot, uiFont);
            BuildPropsAndNature(worldRoot);
            BuildCheckpoints(worldRoot);
            BuildGuideChevrons(worldRoot);
            BuildActiveBeacon(worldRoot);
            BuildRecoveryPoints();

            SetActiveDestination(CheckpointId.Warehouse);
            RefreshSignLabels();
        }

        void SetupLightingAndAtmosphere()
        {
            // Bright warm sunny coastal atmosphere!
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.90f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.91f, 0.80f);
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.54f, 0.44f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.93f, 0.95f);
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 300f;

            var sun = FindObjectOfType<Light>();
            if (sun == null)
            {
                var go = new GameObject("SunLight", typeof(Light));
                sun = go.GetComponent<Light>();
            }
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.80f);
            sun.intensity = 1.02f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.80f, 0.92f, 0.96f);
                cam.farClipPlane = 450f;
                cam.nearClipPlane = 0.5f;
                cam.fieldOfView = 42f;
            }
        }

        Material MakeStd(Color color, float gloss = 0.22f, float metallic = 0.02f, Texture2D tex = null, Vector2? tiling = null)
        {
            var m = new Material(_stdBase);
            m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (tiling.HasValue) m.mainTextureScale = tiling.Value;
            }
            _matPool.Add(m);
            return m;
        }

        Material MakeEmissive(Color color, float intensity = 0.5f)
        {
            var m = MakeStd(color, 0.45f, 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            return m;
        }

        Material MakeTrans(Texture2D tex, Color tint)
        {
            var m = new Material(_transBase);
            m.mainTexture = tex;
            m.color = tint;
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
            _matPool.Add(m);
            return m;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = collider || scale.y > 0.3f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (!collider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        void BuildWaterAndIslets(Transform root)
        {
            var waterTex = PortTripTextures.CreateWaterTex();
            _waterMat = MakeStd(Color.white, 0.78f, 0.1f, waterTex, new Vector2(22f, 22f));
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "OceanWater";
            Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(root, false);
            water.transform.localPosition = new Vector3(0f, -1.6f, 0f);
            water.transform.localScale = new Vector3(60f, 1f, 60f);
            water.GetComponent<Renderer>().sharedMaterial = _waterMat;
            water.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Sunny tropical green islets on distant horizon
            var islandSand = MakeStd(new Color(0.95f, 0.87f, 0.64f), 0.1f);
            var islandGrass = MakeStd(new Color(0.32f, 0.64f, 0.34f), 0.12f);
            var hillPositions = new[]
            {
                new Vector3(-115f, -1f, 70f),
                new Vector3(110f, -1f, 92f),
                new Vector3(120f, -1f, -30f),
                new Vector3(-95f, -1f, -90f),
                new Vector3(20f, -1f, 118f)
            };
            float[] hillSizes = { 34f, 44f, 30f, 28f, 52f };
            for (int i = 0; i < hillPositions.Length; i++)
            {
                float s = hillSizes[i];
                Cyl(root, $"IsletBase_{i}", hillPositions[i], new Vector3(s, 1.4f, s * 0.78f), islandSand, false);
                var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hill.name = $"IsletHill_{i}";
                Destroy(hill.GetComponent<Collider>());
                hill.transform.SetParent(root, false);
                hill.transform.localPosition = hillPositions[i] + Vector3.up * 0.5f;
                hill.transform.localScale = new Vector3(s * 0.72f, s * 0.32f, s * 0.55f);
                hill.GetComponent<Renderer>().sharedMaterial = islandGrass;
            }
        }

        void BuildQuayAndPerimeter(Transform root)
        {
            var concreteTex = PortTripTextures.CreateConcreteTex();
            var quayMat = MakeStd(Color.white, 0.16f, 0f, concreteTex, new Vector2(18f, 14f));
            var wallMat = MakeStd(new Color(0.68f, 0.64f, 0.54f), 0.12f);
            var curbStripeMat = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateStripeBannerTex(new Color(0.96f, 0.76f, 0.16f), new Color(0.24f, 0.26f, 0.28f)), new Vector2(18f, 1f));
            var grassPatchMat = MakeStd(new Color(0.38f, 0.68f, 0.34f), 0.12f);

            // Main concrete island slab (X: -66..66, Z: -44..44, top surface at Y = 0)
            Box(root, "QuayFloor", new Vector3(0f, -1.0f, 0f), new Vector3(132f, 2.0f, 88f), quayMat, collider: true);
            // Edge fascia darker concrete lip
            Box(root, "QuayLipN", new Vector3(0f, -0.35f, 44.2f), new Vector3(133f, 0.9f, 0.6f), wallMat, false);
            Box(root, "QuayLipS", new Vector3(0f, -0.35f, -44.2f), new Vector3(133f, 0.9f, 0.6f), wallMat, false);
            Box(root, "QuayLipE", new Vector3(66.2f, -0.35f, 0f), new Vector3(0.6f, 0.9f, 88.8f), wallMat, false);
            Box(root, "QuayLipW", new Vector3(-66.2f, -0.35f, 0f), new Vector3(0.6f, 0.9f, 88.8f), wallMat, false);

            // Solid perimeter guard walls (hazard striped low barriers so truck collides physically & bounces cleanly!)
            Box(root, "PerimeterWall_North", new Vector3(0f, 0.55f, 42.8f), new Vector3(130f, 1.1f, 1.2f), curbStripeMat, collider: true);
            Box(root, "PerimeterWall_South", new Vector3(0f, 0.55f, -42.8f), new Vector3(130f, 1.1f, 1.2f), curbStripeMat, collider: true);
            Box(root, "PerimeterWall_East", new Vector3(64.8f, 0.55f, 0f), new Vector3(1.2f, 1.1f, 85f), curbStripeMat, collider: true);
            Box(root, "PerimeterWall_West", new Vector3(-64.8f, 0.55f, 0f), new Vector3(1.2f, 1.1f, 85f), curbStripeMat, collider: true);

            // Mooring bollards along North quay
            var bollardMat = MakeStd(new Color(0.22f, 0.24f, 0.26f), 0.35f, 0.4f);
            for (float x = -54f; x <= 54f; x += 18f)
                Cyl(root, $"Bollard_{x}", new Vector3(x, 0.5f, 41.2f), new Vector3(0.7f, 0.5f, 0.7f), bollardMat, false);

            // Lush tropical green lawn islands between roads (non-blocking decoration inside blocks!)
            Box(root, "Lawn_SW", new Vector3(-18f, 0.04f, -12f), new Vector3(34f, 0.08f, 14f), grassPatchMat, false);
            Box(root, "Lawn_SE", new Vector3(29f, 0.04f, -12f), new Vector3(32f, 0.08f, 14f), grassPatchMat, false);
            Box(root, "Lawn_NW", new Vector3(-18f, 0.04f, 15f), new Vector3(34f, 0.08f, 12f), grassPatchMat, false);
            Box(root, "Lawn_NE", new Vector3(29f, 0.04f, 15f), new Vector3(32f, 0.08f, 12f), grassPatchMat, false);
        }

        void BuildRoadsAndMarkings(Transform root)
        {
            var asphaltTex = PortTripTextures.CreateAsphaltTex();
            var roadMat = MakeStd(Color.white, 0.12f, 0f, asphaltTex, new Vector2(6f, 2f));
            var dashMat = MakeStd(new Color(0.98f, 0.96f, 0.88f), 0.15f);
            var curbMat = MakeStd(new Color(0.94f, 0.88f, 0.72f), 0.15f);

            void RoadH(string name, float xMin, float xMax, float z, float w = 12f)
            {
                float len = xMax - xMin;
                float cx = (xMin + xMax) * 0.5f;
                Box(root, $"Road_{name}", new Vector3(cx, 0.02f, z), new Vector3(len, 0.04f, w), roadMat, false);
                // Side white line strips
                Box(root, $"RoadLineN_{name}", new Vector3(cx, 0.045f, z + w * 0.44f), new Vector3(len - 2f, 0.02f, 0.28f), dashMat, false);
                Box(root, $"RoadLineS_{name}", new Vector3(cx, 0.045f, z - w * 0.44f), new Vector3(len - 2f, 0.02f, 0.28f), dashMat, false);
                // Dashed centerline
                for (float x = xMin + 4f; x < xMax - 3f; x += 6.5f)
                    Box(root, $"Dash_{name}_{x}", new Vector3(x, 0.048f, z), new Vector3(2.8f, 0.02f, 0.24f), dashMat, false);
            }

            void RoadV(string name, float x, float zMin, float zMax, float w = 12f)
            {
                float len = zMax - zMin;
                float cz = (zMin + zMax) * 0.5f;
                Box(root, $"Road_{name}", new Vector3(x, 0.02f, cz), new Vector3(w, 0.04f, len), roadMat, false);
                Box(root, $"RoadLineE_{name}", new Vector3(x + w * 0.44f, 0.045f, cz), new Vector3(0.28f, 0.02f, len - 2f), dashMat, false);
                Box(root, $"RoadLineW_{name}", new Vector3(x - w * 0.44f, 0.045f, cz), new Vector3(0.28f, 0.02f, len - 2f), dashMat, false);
                for (float z = zMin + 4f; z < zMax - 3f; z += 6.5f)
                    Box(root, $"Dash_{name}_{z}", new Vector3(x, 0.048f, z), new Vector3(0.24f, 0.02f, 2.8f), dashMat, false);
            }

            // Road grid (12m wide generous lanes!)
            RoadH("SouthAve", -60f, 58f, -26f);
            RoadH("CentralAve", -48f, 58f, 2f);
            RoadH("NorthQuay", -48f, 58f, 28f);
            RoadV("WestConn", -42f, -32f, 34f);
            RoadV("MidConn", 6f, -32f, 34f);
            RoadV("EastConn", 52f, -32f, 34f);

            // Start box markings at (-50, -26)
            var yellowMat = MakeStd(new Color(0.98f, 0.78f, 0.16f), 0.25f);
            Box(root, "StartPadL", new Vector3(-50f, 0.055f, -30.5f), new Vector3(7f, 0.02f, 0.45f), yellowMat);
            Box(root, "StartPadR", new Vector3(-50f, 0.055f, -21.5f), new Vector3(7f, 0.02f, 0.45f), yellowMat);
            Box(root, "StartPadF", new Vector3(-46.5f, 0.055f, -26f), new Vector3(0.45f, 0.02f, 9.2f), yellowMat);

            // Subtle corner curbs framing green tropical lawns cleanly (no grass covered!)
            var curbLow = new Vector3(0f, 0.07f, 0f);
            Box(root, "BlockCurb_SW", new Vector3(-18f, 0.07f, -12f), new Vector3(34.6f, 0.14f, 14.6f), curbMat, collider: false);
            Box(root, "BlockCurb_SE", new Vector3(29f, 0.07f, -12f), new Vector3(32.6f, 0.14f, 14.6f), curbMat, collider: false);
            Box(root, "BlockCurb_NW", new Vector3(-18f, 0.07f, 15f), new Vector3(34.6f, 0.14f, 12.6f), curbMat, collider: false);
            Box(root, "BlockCurb_NE", new Vector3(29f, 0.07f, 15f), new Vector3(32.6f, 0.14f, 12.6f), curbMat, collider: false);
            // Re-layer lush green lawns slightly above curbs so the green yard pops!
            var grassBright = MakeStd(new Color(0.28f, 0.60f, 0.30f), 0.10f);
            Box(root, "LawnTop_SW", new Vector3(-18f, 0.155f, -12f), new Vector3(33.2f, 0.04f, 13.2f), grassBright, false);
            Box(root, "LawnTop_SE", new Vector3(29f, 0.155f, -12f), new Vector3(31.2f, 0.04f, 13.2f), grassBright, false);
            Box(root, "LawnTop_NW", new Vector3(-18f, 0.155f, 15f), new Vector3(33.2f, 0.04f, 11.2f), grassBright, false);
            Box(root, "LawnTop_NE", new Vector3(29f, 0.155f, 15f), new Vector3(31.2f, 0.04f, 11.2f), grassBright, false);
        }

        void BuildEntranceGate(Transform root, TMP_FontAsset uiFont)
        {
            var pillarMat = MakeStd(new Color(0.96f, 0.92f, 0.80f), 0.2f);
            var roofMat = MakeStd(new Color(0.10f, 0.46f, 0.34f), 0.3f); // Emerald border gate
            var goldMat = MakeStd(new Color(0.96f, 0.74f, 0.18f), 0.45f, 0.12f);

            // Spanning across SouthAve at X = -44
            Box(root, "GatePillarN", new Vector3(-44f, 4.0f, -18.8f), new Vector3(1.8f, 8.0f, 1.8f), pillarMat, collider: true);
            Box(root, "GatePillarS", new Vector3(-44f, 4.0f, -33.2f), new Vector3(1.8f, 8.0f, 1.8f), pillarMat, collider: true);
            Box(root, "GateBeam", new Vector3(-44f, 7.6f, -26f), new Vector3(2.4f, 1.9f, 17.5f), roofMat, false);
            Box(root, "GateTrim", new Vector3(-44f, 8.65f, -26f), new Vector3(2.9f, 0.35f, 18.2f), goldMat, false);

            CreateSign(root, "sign_gate", new Vector3(-44f, 10.9f, -26f), Quaternion.identity, uiFont, new Color(1f, 0.98f, 0.88f), 7.5f);
        }

        void BuildWarehouseStation(Transform root, TMP_FontAsset uiFont)
        {
            // ① Warehouse at X = +52, Z = -8 (large golden-roofed tropical warehouse right beside road!)
            var wallMat = MakeStd(new Color(0.98f, 0.94f, 0.84f), 0.18f);
            var roofMat = MakeStd(new Color(0.84f, 0.38f, 0.18f), 0.28f); // Warm terracotta roof
            var awningMat = MakeStd(new Color(0.96f, 0.74f, 0.18f), 0.35f);
            var doorMat = MakeStd(new Color(0.28f, 0.22f, 0.18f), 0.15f);
            var crateMat = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());
            var pillarMat = MakeStd(new Color(0.95f, 0.72f, 0.18f), 0.38f, 0.1f);

            // Solid main building East of the road
            Box(root, "WarehouseBuilding", new Vector3(61.5f, 4.2f, -8f), new Vector3(7.2f, 8.4f, 18f), wallMat, collider: true);
            Box(root, "WarehouseRoof", new Vector3(61.5f, 8.9f, -8f), new Vector3(8.2f, 1.1f, 19.2f), roofMat, false);
            Box(root, "WarehouseAwning", new Vector3(57.2f, 5.2f, -8f), new Vector3(2.8f, 0.4f, 16f), awningMat, false);
            Box(root, "WarehouseDoor1", new Vector3(57.85f, 2.4f, -4f), new Vector3(0.2f, 4.4f, 4.2f), doorMat, false);
            Box(root, "WarehouseDoor2", new Vector3(57.85f, 2.4f, -12f), new Vector3(0.2f, 4.4f, 4.2f), doorMat, false);

            // Stacked golden durian crates on loading apron (non-blocking visual flair east edge)
            for (int i = 0; i < 4; i++)
            {
                float z = -15f + i * 2.1f;
                Box(root, $"WHCrate_{i}_0", new Vector3(59.0f, 0.6f, z), new Vector3(1.4f, 1.2f, 1.4f), crateMat, false);
                if (i % 2 == 0)
                    Box(root, $"WHCrate_{i}_1", new Vector3(59.0f, 1.8f, z), new Vector3(1.3f, 1.2f, 1.3f), crateMat, false);
            }

            // Roadway Archway over X = +52, Z = -8
            Box(root, "WHArchL", new Vector3(45.2f, 3.4f, -8f), new Vector3(1.0f, 6.8f, 1.0f), pillarMat, collider: true);
            Box(root, "WHArchR", new Vector3(58.4f, 3.4f, -8f), new Vector3(1.0f, 6.8f, 1.0f), pillarMat, collider: true);
            Box(root, "WHArchTop", new Vector3(52f, 6.9f, -8f), new Vector3(14.5f, 1.5f, 1.8f), roofMat, false);
            Box(root, "WHPad", new Vector3(52f, 0.055f, -8f), new Vector3(10.6f, 0.02f, 8.6f), MakeEmissive(new Color(0.98f, 0.78f, 0.22f), 0.16f));

            CreateSign(root, "sign_warehouse", new Vector3(52f, 10.2f, -8f), Quaternion.identity, uiFont, new Color(1f, 0.98f, 0.88f), 8.0f);
        }

        void BuildQuarantineStation(Transform root, TMP_FontAsset uiFont)
        {
            // ② Quarantine canopy spanning CentralAve at X = -18, Z = +2
            var whiteMat = MakeStd(new Color(0.96f, 0.98f, 0.98f), 0.28f);
            var tealMat = MakeStd(new Color(0.08f, 0.56f, 0.52f), 0.35f);
            var redMat = MakeStd(new Color(0.86f, 0.24f, 0.20f), 0.3f);
            var glassMat = MakeStd(new Color(0.68f, 0.90f, 0.96f), 0.8f, 0.1f);

            // Inspection booth on North edge of road
            Box(root, "QBooth", new Vector3(-18f, 2.2f, 10.6f), new Vector3(6.8f, 4.4f, 4.2f), whiteMat, collider: true);
            Box(root, "QBoothRoof", new Vector3(-18f, 4.6f, 10.6f), new Vector3(7.6f, 0.5f, 4.8f), tealMat, false);
            Box(root, "QBoothWindow", new Vector3(-18f, 2.6f, 8.45f), new Vector3(5.2f, 1.5f, 0.12f), glassMat, false);

            // Sleek open Quarantine Archway (NO wide roof hiding the truck or sealed cargo!)
            Box(root, "QArchN", new Vector3(-18f, 3.6f, 8.4f), new Vector3(1.1f, 7.2f, 1.1f), tealMat, collider: true);
            Box(root, "QArchS", new Vector3(-18f, 3.6f, -4.4f), new Vector3(1.1f, 7.2f, 1.1f), tealMat, collider: true);
            Box(root, "QCanopy", new Vector3(-18f, 7.3f, 2f), new Vector3(1.6f, 1.3f, 14.5f), tealMat, false);
            Box(root, "QCanopyTrim", new Vector3(-18f, 8.05f, 2f), new Vector3(2.0f, 0.28f, 15.0f), whiteMat, false);
            Box(root, "QPad", new Vector3(-18f, 0.055f, 2f), new Vector3(8.5f, 0.02f, 10.6f), MakeEmissive(new Color(0.14f, 0.80f, 0.72f), 0.16f));

            // Movable barrier arm (visual only so truck never gets unfairly snagged)
            var armPivot = new GameObject("QuarantineBarrierPivot").transform;
            armPivot.SetParent(root, false);
            armPivot.localPosition = new Vector3(-21.8f, 1.3f, 7.4f);
            _quarantineArm = armPivot;
            Box(armPivot, "BarrierArm", new Vector3(0f, 0f, -4.8f), new Vector3(0.28f, 0.28f, 9.6f), redMat, false);

            CreateSign(root, "sign_quarantine", new Vector3(-18f, 11.4f, 7.2f), Quaternion.identity, uiFont, new Color(1f, 0.99f, 0.94f), 8.0f);
        }

        void BuildPortAndShipStation(Transform root, TMP_FontAsset uiFont)
        {
            // ③ Port Delivery Berth at X = +32, Z = +28
            var craneYellow = MakeStd(new Color(0.96f, 0.74f, 0.14f), 0.35f, 0.15f);
            var steelDark = MakeStd(new Color(0.24f, 0.28f, 0.32f), 0.4f, 0.3f);
            var portGreen = MakeEmissive(new Color(0.12f, 0.72f, 0.46f), 0.22f);

            // Delivery berth gantry arch spanning NorthQuay at X = +32, Z = +28
            Box(root, "PortArchN", new Vector3(32f, 4.2f, 34.4f), new Vector3(1.2f, 8.4f, 1.2f), craneYellow, collider: true);
            Box(root, "PortArchS", new Vector3(32f, 4.2f, 21.6f), new Vector3(1.2f, 8.4f, 1.2f), craneYellow, collider: true);
            Box(root, "PortArchTop", new Vector3(32f, 8.2f, 28f), new Vector3(2.8f, 1.6f, 14.6f), portGreen, false);
            Box(root, "PortPad", new Vector3(32f, 0.055f, 28f), new Vector3(10f, 0.02f, 10.6f), portGreen);

            CreateSign(root, "sign_port", new Vector3(32f, 11.4f, 28f), Quaternion.identity, uiFont, Color.white, 8.2f);

            // Two towering yellow Gantry Cranes along the North water edge (Z = +39..+42)
            BuildGantryCrane(root, new Vector3(16f, 0f, 38.5f), craneYellow, steelDark);
            BuildGantryCrane(root, new Vector3(44f, 0f, 38.5f), craneYellow, steelDark);

            // Berthed Cargo Ship floating in the ocean just North of the quay (Z = +54)
            _cargoShip = BuildCargoShip(root, new Vector3(30f, -0.4f, 54.5f));
        }

        void BuildGantryCrane(Transform root, Vector3 pos, Material yellow, Material steel)
        {
            var g = new GameObject("GantryCrane").transform;
            g.SetParent(root, false);
            g.localPosition = pos;

            // 4 legs (rear legs off road at Z=38.5±2.5)
            Box(g, "LegFL", new Vector3(-4.2f, 10f, 2.2f), new Vector3(1.1f, 20f, 1.1f), yellow, false);
            Box(g, "LegFR", new Vector3(4.2f, 10f, 2.2f), new Vector3(1.1f, 20f, 1.1f), yellow, false);
            Box(g, "LegBL", new Vector3(-4.2f, 10f, -2.2f), new Vector3(1.1f, 20f, 1.1f), yellow, false);
            Box(g, "LegBR", new Vector3(4.2f, 10f, -2.2f), new Vector3(1.1f, 20f, 1.1f), yellow, false);
            // Cross beams
            Box(g, "BeamMid", new Vector3(0f, 11.5f, 0f), new Vector3(9.6f, 1.1f, 5.4f), yellow, false);
            Box(g, "BeamTop", new Vector3(0f, 19.8f, 0f), new Vector3(9.6f, 1.5f, 5.4f), yellow, false);
            // Long boom reaching out over the cargo ship (+Z)!
            Box(g, "Boom", new Vector3(0f, 19.4f, 10.5f), new Vector3(2.2f, 1.3f, 28f), yellow, false);
            Box(g, "Cab", new Vector3(1.4f, 17.5f, 8.5f), new Vector3(1.8f, 1.8f, 2.2f), steel, false);
            // Cables + spreader
            Box(g, "Cable", new Vector3(0f, 14.5f, 12.5f), new Vector3(0.25f, 8.5f, 0.25f), steel, false);
            Box(g, "Spreader", new Vector3(0f, 10.2f, 12.5f), new Vector3(3.2f, 0.6f, 5.8f), steel, false);
        }

        Transform BuildCargoShip(Transform root, Vector3 pos)
        {
            var ship = new GameObject("CargoShip").transform;
            ship.SetParent(root, false);
            ship.localPosition = pos;

            var hullRed = MakeStd(new Color(0.76f, 0.22f, 0.18f), 0.28f);
            var hullDark = MakeStd(new Color(0.14f, 0.22f, 0.30f), 0.35f);
            var deckMat = MakeStd(new Color(0.42f, 0.45f, 0.48f), 0.2f);
            var whiteMat = MakeStd(new Color(0.96f, 0.96f, 0.94f), 0.25f);
            var cColors = new[]
            {
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.12f, 0.56f, 0.44f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.86f, 0.34f, 0.22f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.18f, 0.44f, 0.72f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.94f, 0.70f, 0.18f)))
            };

            // Hull + bow
            Box(ship, "HullLower", new Vector3(0f, 0.0f, 0f), new Vector3(54f, 3.6f, 13.5f), hullRed, false);
            Box(ship, "HullUpper", new Vector3(0f, 3.0f, 0f), new Vector3(56f, 2.8f, 14.2f), hullDark, false);
            Box(ship, "Deck", new Vector3(0f, 4.5f, 0f), new Vector3(54f, 0.4f, 13.6f), deckMat, false);
            // Pointed bow East (+X)
            var bow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bow.name = "Bow";
            Destroy(bow.GetComponent<Collider>());
            bow.transform.SetParent(ship, false);
            bow.transform.localPosition = new Vector3(28f, 2.8f, 0f);
            bow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            bow.transform.localScale = new Vector3(9.8f, 5.4f, 9.8f);
            bow.GetComponent<Renderer>().sharedMaterial = hullDark;

            // Bridge superstructure (West end)
            Box(ship, "Bridge1", new Vector3(-21f, 8.0f, 0f), new Vector3(8.5f, 7.0f, 11.2f), whiteMat, false);
            Box(ship, "Bridge2", new Vector3(-20.5f, 13.2f, 0f), new Vector3(6.5f, 3.8f, 12.2f), whiteMat, false);
            Box(ship, "BridgeWin", new Vector3(-17.2f, 13.5f, 0f), new Vector3(0.25f, 1.5f, 10.6f), hullDark, false);
            Box(ship, "Funnel", new Vector3(-23.5f, 15.8f, 0f), new Vector3(2.8f, 4.4f, 3.2f), hullRed, false);

            // Stacked colorful containers on deck
            int ci = 0;
            for (int bx = 0; bx < 5; bx++)
            for (int bz = -1; bz <= 1; bz++)
            for (int by = 0; by < 2 + ((bx + bz) & 1); by++)
            {
                float x = -11f + bx * 7.4f;
                float z = bz * 3.4f;
                float y = 6.0f + by * 2.5f;
                Box(ship, $"ShipCont_{bx}_{bz}_{by}", new Vector3(x, y, z), new Vector3(6.6f, 2.35f, 2.9f), cColors[ci++ % cColors.Length], false);
            }
            return ship;
        }

        void BuildPropsAndNature(Transform root)
        {
            var containerMats = new[]
            {
                MakeStd(Color.white, 0.25f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.84f, 0.30f, 0.22f))),
                MakeStd(Color.white, 0.25f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.10f, 0.50f, 0.44f))),
                MakeStd(Color.white, 0.25f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.95f, 0.72f, 0.16f))),
                MakeStd(Color.white, 0.25f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.18f, 0.42f, 0.68f))),
            };

            // Colorful solid container stacks inside lawn blocks (real 3D obstacles if you cut corners!)
            PlaceContainerStack(root, new Vector3(-24f, 0.56f, -12f), 2, 2, containerMats[0], containerMats[2]);
            PlaceContainerStack(root, new Vector3(-11f, 0.56f, -12f), 2, 1, containerMats[1], containerMats[3]);
            PlaceContainerStack(root, new Vector3(22f, 0.56f, -12f), 2, 2, containerMats[3], containerMats[0]);
            PlaceContainerStack(root, new Vector3(36f, 0.56f, -12f), 1, 2, containerMats[2], containerMats[1]);
            PlaceContainerStack(root, new Vector3(-25f, 0.56f, 15f), 2, 2, containerMats[1], containerMats[0]);
            PlaceContainerStack(root, new Vector3(22f, 0.56f, 15f), 2, 2, containerMats[2], containerMats[3]);
            PlaceContainerStack(root, new Vector3(36f, 0.56f, 15f), 2, 1, containerMats[0], containerMats[1]);

            // Low-poly tropical palm trees around the port & corners
            var palmCoords = new[]
            {
                new Vector3(-56f, 0f, -36f), new Vector3(-42f, 0f, -36f), new Vector3(-18f, 0f, -36f),
                new Vector3(14f, 0f, -36f),  new Vector3(44f, 0f, -36f),
                new Vector3(-56f, 0f, -14f), new Vector3(-56f, 0f, 8f),   new Vector3(-56f, 0f, 30f),
                new Vector3(-4f, 0f, -12f),  new Vector3(-4f, 0f, 15f),
                new Vector3(14f, 0f, -12f),  new Vector3(14f, 0f, 15f),
                new Vector3(-54f, 0f, 36f),  new Vector3(-30f, 0f, 36f),  new Vector3(-2f, 0f, 36f)
            };
            var trunkMat = MakeStd(new Color(0.56f, 0.40f, 0.24f), 0.12f);
            var leafMat = MakeStd(new Color(0.22f, 0.62f, 0.28f), 0.22f);
            foreach (var p in palmCoords)
                BuildPalmTree(root, p, trunkMat, leafMat);

            // Sunny street lamps lining SouthAve & NorthQuay
            var poleMat = MakeStd(new Color(0.26f, 0.30f, 0.32f), 0.35f, 0.3f);
            var bulbMat = MakeEmissive(new Color(1f, 0.94f, 0.72f), 0.45f);
            for (float x = -36f; x <= 42f; x += 26f)
            {
                BuildLamp(root, new Vector3(x, 0f, -33.2f), poleMat, bulbMat);
                BuildLamp(root, new Vector3(x, 0f, 35.2f), poleMat, bulbMat);
            }
        }

        void PlaceContainerStack(Transform root, Vector3 basePos, int countZ, int height, Material m1, Material m2)
        {
            for (int iz = 0; iz < countZ; iz++)
            for (int ih = 0; ih < height; ih++)
            {
                Vector3 p = basePos + new Vector3(0f, 1.3f + ih * 2.6f, (iz - (countZ - 1) * 0.5f) * 3.1f);
                Box(root, $"Container_{basePos.x}_{iz}_{ih}", p, new Vector3(6.8f, 2.55f, 2.85f), (iz + ih) % 2 == 0 ? m1 : m2, collider: true);
            }
        }

        void BuildPalmTree(Transform root, Vector3 pos, Material trunk, Material leaf)
        {
            var t = new GameObject("Palm").transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            Cyl(t, "Trunk", new Vector3(0f, 2.4f, 0f), new Vector3(0.45f, 2.4f, 0.45f), trunk, false, Quaternion.Euler(4f, 0f, 5f));
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f;
                var rot = Quaternion.Euler(22f, angle, 0f);
                var frond = Box(t, $"Frond_{i}", new Vector3(0f, 4.8f, 0f) + rot * new Vector3(0f, 0f, 1.7f), new Vector3(0.9f, 0.16f, 3.4f), leaf, false, rot);
                frond.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        void BuildLamp(Transform root, Vector3 pos, Material pole, Material bulb)
        {
            Cyl(root, "LampPole", pos + Vector3.up * 3.0f, new Vector3(0.22f, 3.0f, 0.22f), pole, false);
            Box(root, "LampHead", pos + new Vector3(0f, 6.1f, 0f), new Vector3(0.9f, 0.3f, 0.9f), bulb, false);
        }

        void BuildCheckpoints(Transform root)
        {
            foreach (var kv in CheckpointPositions)
            {
                var go = new GameObject($"Checkpoint_{kv.Key}");
                go.transform.SetParent(root, false);
                go.transform.position = kv.Value + Vector3.up * 1.6f;
                var bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(11.0f, 3.6f, 11.0f);
                var trig = go.AddComponent<PortTripCheckpointTrigger>();
                trig.Checkpoint = kv.Key;
                trig.OnTruckEntered = id => OnCheckpointTriggered?.Invoke(id);
            }
        }

        void BuildGuideChevrons(Transform root)
        {
            var chevronTex = PortTripTextures.CreateChevronTex(new Color(1.0f, 0.85f, 0.20f, 0.95f));
            var matGold = MakeTrans(chevronTex, Color.white);
            var matTeal = MakeTrans(chevronTex, new Color(0.20f, 0.95f, 0.82f, 0.95f));
            var matGreen = MakeTrans(chevronTex, new Color(0.22f, 0.96f, 0.56f, 0.95f));

            // Leg 1: Start (-44,-26) -> (52,-26) -> (52,-12)
            SpawnChevronLine(root, _leg1Chevrons, new Vector3(-38f, 0.13f, -26f), new Vector3(46f, 0.13f, -26f), 11f, matGold);
            SpawnChevronLine(root, _leg1Chevrons, new Vector3(52f, 0.13f, -22f), new Vector3(52f, 0.13f, -12f), 8f, matGold);

            // Leg 2: Warehouse (52,-2) -> Central (52,2) -> (-12,2)
            SpawnChevronLine(root, _leg2Chevrons, new Vector3(46f, 0.13f, 2f), new Vector3(-12f, 0.13f, 2f), 10f, matTeal);

            // Leg 3: Quarantine (-24,2) -> (-42,2) -> (-42,28) -> Port (26,28)
            SpawnChevronLine(root, _leg3Chevrons, new Vector3(-24f, 0.13f, 2f), new Vector3(-38f, 0.13f, 2f), 7f, matGreen);
            SpawnChevronLine(root, _leg3Chevrons, new Vector3(-42f, 0.13f, 8f), new Vector3(-42f, 0.13f, 24f), 8f, matGreen);
            SpawnChevronLine(root, _leg3Chevrons, new Vector3(-36f, 0.13f, 28f), new Vector3(26f, 0.13f, 28f), 10.5f, matGreen);
        }

        static void SpawnChevronLine(Transform root, List<GameObject> bucket, Vector3 from, Vector3 to, float spacing, Material mat)
        {
            Vector3 diff = to - from;
            float dist = diff.magnitude;
            if (dist < 1f) return;
            Vector3 dir = diff / dist;
            Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
            int count = Mathf.Max(1, Mathf.FloorToInt(dist / spacing) + 1);
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (float)(count - 1);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "GuideChevron";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.position = Vector3.Lerp(from, to, t);
                q.transform.rotation = rot;
                q.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bucket.Add(q);
            }
        }

        void BuildActiveBeacon(Transform root)
        {
            _beaconRoot = new GameObject("ActiveDestinationBeacon").transform;
            _beaconRoot.SetParent(root, false);

            var arrowMat = MakeEmissive(new Color(1.0f, 0.84f, 0.14f), 0.7f);
            Box(_beaconRoot, "BeaconShaft", new Vector3(0f, 12.6f, 0f), new Vector3(1.1f, 3.2f, 1.1f), arrowMat, false);
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tip.name = "BeaconTip";
            Destroy(tip.GetComponent<Collider>());
            tip.transform.SetParent(_beaconRoot, false);
            tip.transform.localPosition = new Vector3(0f, 10.6f, 0f);
            tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tip.transform.localScale = new Vector3(2.4f, 2.4f, 1.1f);
            tip.GetComponent<Renderer>().sharedMaterial = arrowMat;

            var ringTex = PortTripTextures.CreateRingTex(new Color(1.0f, 0.88f, 0.18f, 0.92f));
            var ringMat = MakeTrans(ringTex, Color.white);
            var ringObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringObj.name = "BeaconRing";
            Destroy(ringObj.GetComponent<Collider>());
            ringObj.transform.SetParent(_beaconRoot, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            ringObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringObj.transform.localScale = new Vector3(13f, 13f, 1f);
            ringObj.GetComponent<Renderer>().sharedMaterial = ringMat;
            ringObj.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _beaconRing = ringObj.transform;
        }

        void BuildRecoveryPoints()
        {
            RoadRecoveryPoints = new[]
            {
                new Vector3(-50f, 0f, -26f), new Vector3(-28f, 0f, -26f), new Vector3(-6f, 0f, -26f),
                new Vector3(16f, 0f, -26f),  new Vector3(38f, 0f, -26f),  new Vector3(52f, 0f, -20f),
                new Vector3(52f, 0f, -8f),   new Vector3(52f, 0f, 2f),    new Vector3(30f, 0f, 2f),
                new Vector3(6f, 0f, 2f),     new Vector3(-18f, 0f, 2f),   new Vector3(-42f, 0f, 2f),
                new Vector3(-42f, 0f, 15f),  new Vector3(-42f, 0f, 28f),  new Vector3(-18f, 0f, 28f),
                new Vector3(6f, 0f, 28f),    new Vector3(24f, 0f, 28f),   new Vector3(32f, 0f, 28f)
            };
        }

        void CreateSign(Transform root, string key, Vector3 pos, Quaternion rot, TMP_FontAsset uiFont, Color color, float fontSize)
        {
            var holder = new GameObject($"SignBoard_{key}");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = pos;
            holder.transform.localRotation = rot;

            // Clean rounded-feel dark emerald signboard behind text so it NEVER clips or loses contrast!
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board";
            Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(holder.transform, false);
            board.transform.localPosition = new Vector3(0f, 0f, 0.14f);
            board.transform.localScale = new Vector3(9.4f, 2.15f, 0.18f);
            var bMat = MakeStd(new Color(0.06f, 0.25f, 0.19f), 0.2f);
            board.GetComponent<Renderer>().sharedMaterial = bMat;
            board.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var border = GameObject.CreatePrimitive(PrimitiveType.Cube);
            border.name = "Border";
            Destroy(border.GetComponent<Collider>());
            border.transform.SetParent(holder.transform, false);
            border.transform.localPosition = new Vector3(0f, 0f, 0.20f);
            border.transform.localScale = new Vector3(9.8f, 2.50f, 0.10f);
            border.GetComponent<Renderer>().sharedMaterial = MakeStd(new Color(0.96f, 0.74f, 0.18f), 0.35f);
            border.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var go = new GameObject($"Sign_{key}", typeof(TextMeshPro));
            go.transform.SetParent(holder.transform, false);
            go.transform.localPosition = Vector3.zero;
            var tmp = go.GetComponent<TextMeshPro>();
            if (uiFont != null) tmp.font = uiFont;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            var rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(9.2f, 2.0f);
            _signs[key] = tmp;
        }

        public void SetActiveDestination(CheckpointId next)
        {
            foreach (var g in _leg1Chevrons) g.SetActive(next == CheckpointId.Warehouse);
            foreach (var g in _leg2Chevrons) g.SetActive(next == CheckpointId.Quarantine);
            foreach (var g in _leg3Chevrons) g.SetActive(next == CheckpointId.Port);

            if (_beaconRoot != null)
            {
                bool show = CheckpointPositions.TryGetValue(next, out var pos);
                _beaconRoot.gameObject.SetActive(show);
                if (show) _beaconRoot.position = pos;
            }
        }

        public void SetQuarantineOpen(bool open)
        {
            _quarantineOpen = open;
        }

        public void RefreshSignLabels()
        {
            foreach (var kv in _signs)
                kv.Value.text = PortTripLoc.T(kv.Key);
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (Camera.main != null)
            {
                Vector3 camFwd = Camera.main.transform.forward;
                foreach (var kv in _signs)
                    if (kv.Value != null && kv.Value.transform.parent != null)
                        kv.Value.transform.parent.rotation = Quaternion.LookRotation(camFwd, Vector3.up);
            }
            if (_waterMat != null)
                _waterMat.mainTextureOffset = new Vector2(t * 0.025f, t * 0.014f);

            if (_cargoShip != null)
            {
                var p = _cargoShip.localPosition;
                p.y = -0.4f + Mathf.Sin(t * 1.0f) * 0.22f;
                _cargoShip.localPosition = p;
                _cargoShip.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 0.8f, 0f, Mathf.Cos(t * 0.55f) * 0.45f);
            }

            if (_quarantineArm != null)
            {
                float targetX = _quarantineOpen ? -82f : 0f;
                var cur = _quarantineArm.localEulerAngles;
                float angle = Mathf.MoveTowardsAngle(cur.x, targetX, Time.deltaTime * 120f);
                _quarantineArm.localRotation = Quaternion.Euler(angle, 0f, 0f);
            }

            if (_beaconRoot != null && _beaconRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 3.8f) * 0.9f;
                var shaft = _beaconRoot.Find("BeaconShaft");
                var tip = _beaconRoot.Find("BeaconTip");
                if (shaft != null) shaft.localPosition = new Vector3(0f, 12.6f + bob, 0f);
                if (tip != null) tip.localPosition = new Vector3(0f, 10.6f + bob, 0f);
                if (_beaconRing != null)
                {
                    float s = 12.5f + Mathf.Sin(t * 3.2f) * 1.6f;
                    _beaconRing.localScale = new Vector3(s, s, 1f);
                }
            }
        }

        void OnDestroy()
        {
            foreach (var m in _matPool)
                if (m != null) Destroy(m);
            _matPool.Clear();
        }
    }
}

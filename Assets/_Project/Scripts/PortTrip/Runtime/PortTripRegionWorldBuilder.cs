using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Thế giới 3D vùng xuất khẩu liên vùng r6 (440×280m, 123,200 m², gấp 10.6× diện tích r5).
    /// Xây trực tiếp từ PortTripRoadGraph để đảm bảo 0 lệch giữa đường 3D, GPS chỉ dẫn, va chạm và Minimap.
    /// </summary>
    public sealed class PortTripRegionWorldBuilder : MonoBehaviour
    {
        public Material StandardMaterialTemplate;
        public Material TransparentMaterialTemplate;

        public PortTripRoadGraph Graph { get; } = new PortTripRoadGraph();
        public Vector3 TruckSpawnPos { get; private set; } = new Vector3(0f, 0f, -70f);
        public Quaternion TruckSpawnRot { get; private set; } = Quaternion.Euler(0f, 0f, 0f); // Facing North (+Z) toward Central Crossroad!
        public Vector3[] RoadRecoveryPoints { get; private set; }

        public System.Action<MapLandmark> OnLandmarkTriggered;
        public System.Action<MapLandmark> OnLandmarkExited;

        // QA inspection hooks
        public float CraneAnimTime { get; private set; }
        public Vector3 ActiveCraneSpreaderWorldPos => _primaryTrolley != null ? _primaryTrolley.position : Vector3.zero;
        public int WorkerCount => _workers.Count;
        public int DurianTreeCount { get; private set; }
        public int MountainCount { get; private set; }
        public int ActiveChevronCount { get; private set; }

        struct CraneAnimRig
        {
            public Transform Trolley;
            public Transform CableL;
            public Transform CableR;
            public Transform Spreader;
            public Transform SpreaderRail;
            public Transform PayloadBox;
            public float PhaseOffset;
        }

        struct WorkerRig
        {
            public Transform Root;
            public Transform RightArm;
            public MapLandmark Station;
        }

        Material _waterMat;
        Material _riverMat;
        Transform _cargoShip;
        Transform _packingArm;
        Transform _borderArm;
        Transform _beaconRoot;
        Transform _beaconRing;
        Transform _primaryTrolley;
        bool _packingOpen;
        bool _borderOpen;
        bool _delivered;
        MapLandmark _activeTarget = MapLandmark.Orchard1;

        readonly List<CraneAnimRig> _cranes = new List<CraneAnimRig>();
        readonly List<WorkerRig> _workers = new List<WorkerRig>();
        readonly List<GameObject> _gpsChevronPool = new List<GameObject>();
        readonly Dictionary<string, TextMeshPro> _signs = new Dictionary<string, TextMeshPro>();
        readonly List<Material> _matPool = new List<Material>();
        Material _stdBase;
        Material _transBase;
        Material _chevMatGold, _chevMatTeal, _chevMatGreen;

        public void BuildWorld(TMP_FontAsset uiFont)
        {
            _stdBase = StandardMaterialTemplate != null ? StandardMaterialTemplate : new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
            _transBase = TransparentMaterialTemplate != null ? TransparentMaterialTemplate : new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default"));

            SetupLightingAndAtmosphere();

            var root = new GameObject("RegionWorld_r6").transform;
            root.SetParent(transform, false);

            BuildGroundWaterAndMountains(root);
            BuildRiverAndBridges(root);
            BuildRoadsFromGraph(root);
            BuildCompanyTownHQ(root, uiFont);
            BuildOrchard1Plain(root, uiFont);
            BuildOrchard2Highland(root, uiFont);
            BuildPackingInspectionHub(root, uiFont);
            BuildSeaportBuyerA(root, uiFont);
            BuildLandBorderBuyerB(root, uiFont);
            BuildLandmarksAndTrees(root);
            BuildSignpostsAtJunctions(root, uiFont);
            BuildLandmarkTriggers(root);
            BuildActiveBeacon(root);
            BuildGpsChevronPool(root);
            BuildRecoveryPoints();

            SetActiveTargetLandmark(MapLandmark.Orchard1);
            RefreshSignLabels();
        }

        void SetupLightingAndAtmosphere()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.86f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.88f, 0.84f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.45f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.89f, 0.95f);
            RenderSettings.fogStartDistance = 160f;
            RenderSettings.fogEndDistance = 420f;

            var sun = FindObjectOfType<Light>();
            if (sun == null) sun = new GameObject("SunLight", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.78f);
            sun.intensity = 0.94f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.66f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
            sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.76f, 0.89f, 0.95f);
                cam.farClipPlane = 850f;
                cam.nearClipPlane = 0.6f;
                cam.fieldOfView = 45f;
            }
        }

        Material MakeStd(Color color, float gloss = 0.22f, float metallic = 0.02f, Texture2D tex = null, Vector2? tiling = null)
        {
            var m = new Material(_stdBase) { color = color };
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
            var m = new Material(_transBase) { mainTexture = tex, color = tint };
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
            _matPool.Add(m);
            return m;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) { var c = go.GetComponent<Collider>(); if (c != null) Destroy(c); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = collider || scale.y > 0.35f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (!collider) { var c = go.GetComponent<Collider>(); if (c != null) Destroy(c); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Sphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            var c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        void BuildGroundWaterAndMountains(Transform root)
        {
            var waterTex = PortTripTextures.CreateWaterTex();
            _waterMat = MakeStd(Color.white, 0.62f, 0.04f, waterTex, new Vector2(56f, 56f));
            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "NorthernOcean";
            Destroy(ocean.GetComponent<Collider>());
            ocean.transform.SetParent(root, false);
            ocean.transform.localPosition = new Vector3(0f, -2.2f, 120f);
            ocean.transform.localScale = new Vector3(220f, 1f, 220f);
            ocean.GetComponent<Renderer>().sharedMaterial = _waterMat;
            ocean.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Warm coastal/agricultural ground south of river + north shore strip!
            var soilTex = PortTripTextures.CreateConcreteTex();
            var southGround = MakeStd(new Color(0.56f, 0.68f, 0.44f), 0.08f);
            var northQuayMat = MakeStd(Color.white, 0.14f, 0f, soilTex, new Vector2(36f, 12f));
            var curbStripeMat = MakeStd(Color.white, 0.2f, 0f, PortTripTextures.CreateStripeBannerTex(new Color(0.94f, 0.72f, 0.14f), new Color(0.24f, 0.26f, 0.28f)), new Vector2(30f, 1f));

            // Main southern landmass (z: -140 .. +45)
            Box(root, "LandSouth", new Vector3(0f, -1.0f, -47.5f), new Vector3(440f, 2.0f, 185f), southGround, collider: true);
            // Northern shore landmass (z: +67 .. +112)
            Box(root, "LandNorthShore", new Vector3(0f, -1.0f, 89.5f), new Vector3(440f, 2.0f, 45f), northQuayMat, collider: true);
            // Extra NE highland land behind Land Border Gate B (x: 115..225, z: 112..145)
            Box(root, "LandBorderHills", new Vector3(175f, -1.0f, 130f), new Vector3(120f, 2.0f, 46f), MakeStd(new Color(0.42f, 0.56f, 0.36f), 0.08f), collider: true);

            // Outer Perimeter safety guard walls (keep truck cleanly inside 440x280m!)
            Box(root, "Perimeter_South", new Vector3(0f, 0.8f, -135f), new Vector3(430f, 1.6f, 1.8f), curbStripeMat, collider: true);
            Box(root, "Perimeter_West", new Vector3(-214f, 0.8f, -12f), new Vector3(1.8f, 1.6f, 246f), curbStripeMat, collider: true);
            Box(root, "Perimeter_East", new Vector3(214f, 0.8f, -12f), new Vector3(1.8f, 1.6f, 246f), curbStripeMat, collider: true);
            Box(root, "Perimeter_NorthW", new Vector3(-55f, 0.8f, 111f), new Vector3(316f, 1.6f, 1.6f), curbStripeMat, collider: true);
            Box(root, "Perimeter_NorthE", new Vector3(175f, 0.8f, 111f), new Vector3(92f, 1.6f, 1.6f), curbStripeMat, collider: true);

            // Angular Low-Poly Faceted Limestone Karst Peaks (procedural cone-pyramid meshes — NO round macarons or blocky cubes!)
            var rockDark = MakeStd(new Color(0.42f, 0.48f, 0.45f), 0.08f);
            var rockLight = MakeStd(new Color(0.54f, 0.58f, 0.53f), 0.08f);
            var capGreen = MakeStd(new Color(0.24f, 0.50f, 0.28f), 0.10f);
            var mtnMesh = CreateFacetedPeakMesh(7);
            var mtnSpecs = new[]
            {
                (new Vector3(198f, 0f, 126f), 28f, 40f),
                (new Vector3(162f, 0f, 134f), 32f, 52f),
                (new Vector3(128f, 0f, 129f), 25f, 36f),
                (new Vector3(222f, 0f, 92f),  28f, 38f),
                (new Vector3(216f, 0f, 46f),  25f, 30f),
                (new Vector3(212f, 0f, -20f), 26f, 28f),
                (new Vector3(204f, 0f, -86f), 28f, 26f),
                (new Vector3(-226f, 0f, -95f),24f, 22f),
            };
            MountainCount = mtnSpecs.Length;
            for (int i = 0; i < mtnSpecs.Length; i++)
            {
                var (pos, rad, h) = mtnSpecs[i];
                var mGo = new GameObject($"KarstPeak_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                mGo.transform.SetParent(root, false);
                mGo.transform.localPosition = pos;
                mGo.transform.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
                mGo.transform.localScale = new Vector3(rad, h, rad * 0.92f);
                mGo.GetComponent<MeshFilter>().sharedMesh = mtnMesh;
                mGo.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? rockDark : rockLight;

                var cGo = new GameObject($"KarstCap_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                cGo.transform.SetParent(root, false);
                cGo.transform.localPosition = pos + Vector3.up * (h * 0.44f);
                cGo.transform.localRotation = Quaternion.Euler(0f, i * 37f + 18f, 0f);
                cGo.transform.localScale = new Vector3(rad * 0.60f, h * 0.56f, rad * 0.56f);
                cGo.GetComponent<MeshFilter>().sharedMesh = mtnMesh;
                cGo.GetComponent<MeshRenderer>().sharedMaterial = capGreen;
            }

            // Road continuation BEYOND Land Border Gate B (x = 165 -> 216) entering a dark cross-border mountain tunnel portal!
            var extRoadMat = MakeStd(Color.white, 0.12f, 0f, PortTripTextures.CreateAsphaltTex(), new Vector2(4f, 2f));
            Box(root, "BorderRoadContinue", new Vector3(190f, 0.02f, 95f), new Vector3(52f, 0.04f, PortTripRoadGraph.RoadWidth), extRoadMat, false);
            var tunnelDark = MakeStd(new Color(0.06f, 0.07f, 0.08f), 0.02f, 0f);
            var concreteArch = MakeStd(new Color(0.68f, 0.68f, 0.64f), 0.16f);
            Box(root, "TunnelPortalL", new Vector3(212f, 4.4f, 87.2f), new Vector3(3.2f, 8.8f, 2.2f), concreteArch, false);
            Box(root, "TunnelPortalR", new Vector3(212f, 4.4f, 102.8f), new Vector3(3.2f, 8.8f, 2.2f), concreteArch, false);
            Box(root, "TunnelPortalTop", new Vector3(212f, 9.2f, 95f), new Vector3(3.6f, 2.4f, 17.8f), concreteArch, false);
            Box(root, "TunnelInterior", new Vector3(213.4f, 4.1f, 95f), new Vector3(1.6f, 8.2f, 13.6f), tunnelDark, false);

            // Populate the 4 fenced field blocks with lush crop rows, cottages & farm trees (no bare flat green squares!)
            PopulateFieldScenery(root, new Vector3(-47.5f, 0f, -27.5f), 4, 3);
            PopulateFieldScenery(root, new Vector3(52.5f, 0f, -27.5f), 4, 3);
            PopulateFieldScenery(root, new Vector3(-120f, 0f, -27.5f), 2, 2);
            PopulateFieldScenery(root, new Vector3(122.5f, 0f, -27.5f), 1, 2);

            // Scenic field block curbs / low hedgerows preventing trucks from cutting straight across fields or orchards!
            var hedgeMat = MakeStd(new Color(0.24f, 0.48f, 0.24f), 0.10f);
            var woodFence = MakeStd(new Color(0.62f, 0.46f, 0.28f), 0.14f);
            // Block SW between (-145..-95, -70..15)
            Box(root, "FieldGuard_SW_N", new Vector3(-120f, 0.65f, 6f), new Vector3(34f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_SW_S", new Vector3(-120f, 0.65f, -61f), new Vector3(34f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_SW_E", new Vector3(-104f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            Box(root, "FieldGuard_SW_W", new Vector3(-136f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            // Block Center-W between (-95..0, -70..15)
            Box(root, "FieldGuard_CW_N", new Vector3(-47.5f, 0.65f, 6f), new Vector3(79f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_CW_S", new Vector3(-47.5f, 0.65f, -61f), new Vector3(79f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_CW_W", new Vector3(-86f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            Box(root, "FieldGuard_CW_E", new Vector3(-9f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            // Block Center-E between (0..105, -70..15)
            Box(root, "FieldGuard_CE_N", new Vector3(52.5f, 0.65f, 6f), new Vector3(89f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_CE_S", new Vector3(52.5f, 0.65f, -61f), new Vector3(89f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_CE_W", new Vector3(9f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            Box(root, "FieldGuard_CE_E", new Vector3(96f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            // Block SE between (105..140, -70..15)
            Box(root, "FieldGuard_SE_N", new Vector3(122.5f, 0.65f, 6f), new Vector3(19f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_SE_S", new Vector3(122.5f, 0.65f, -61f), new Vector3(19f, 1.3f, 1.6f), hedgeMat, collider: true);
            Box(root, "FieldGuard_SE_W", new Vector3(114f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
            Box(root, "FieldGuard_SE_E", new Vector3(131f, 0.65f, -27.5f), new Vector3(1.6f, 1.3f, 68f), woodFence, collider: true);
        }

        void BuildRiverAndBridges(Transform root)
        {
            var waterTex = PortTripTextures.CreateWaterTex();
            _riverMat = MakeStd(Color.white, 0.70f, 0.05f, waterTex, new Vector2(28f, 4f));
            // River channel z = 45..67 (width 22m, center z = 56)
            Box(root, "EastWestRiver", new Vector3(0f, -1.6f, PortTripRoadGraph.RiverCenterZ), new Vector3(440f, 0.4f, PortTripRoadGraph.RiverWidth), _riverMat, false);

            var bankMat = MakeStd(new Color(0.68f, 0.62f, 0.50f), 0.14f);
            var railYellow = MakeStd(new Color(0.95f, 0.74f, 0.14f), 0.35f, 0.15f);
            var steelWhite = MakeStd(new Color(0.90f, 0.92f, 0.94f), 0.4f, 0.25f);

            // Solid riverbank guardrails EVERYWHERE except the 3 bridge openings (x = -95, 0, +105; half-width 7.5m)!
            (float x0, float x1)[] bankSpans =
            {
                (-216f, -103f),
                (-87f, -8f),
                (8f, 97f),
                (113f, 216f)
            };
            foreach (float zBank in new[] { 44.6f, 67.4f })
            {
                for (int i = 0; i < bankSpans.Length; i++)
                {
                    float len = bankSpans[i].x1 - bankSpans[i].x0;
                    float cx = (bankSpans[i].x0 + bankSpans[i].x1) * 0.5f;
                    Box(root, $"RiverGuard_{zBank}_{i}", new Vector3(cx, 0.65f, zBank), new Vector3(len, 1.3f, 1.4f), bankMat, collider: true);
                    Box(root, $"RiverRailTop_{zBank}_{i}", new Vector3(cx, 1.45f, zBank), new Vector3(len, 0.2f, 0.35f), railYellow, false);
                }
            }

            // 3 Real Drivable Bridges (y=0 flush deck + solid side parapets!)
            float[] bridgeXs = { -95f, 0f, 105f };
            for (int i = 0; i < bridgeXs.Length; i++)
            {
                float bx = bridgeXs[i];
                var b = new GameObject($"Bridge_{i}").transform;
                b.SetParent(root, false);
                // Flush drivable deck (collider top at y=0.0 exactly!)
                Box(b, "Deck", new Vector3(bx, -0.5f, 56f), new Vector3(15.2f, 1.0f, 24.4f), bankMat, collider: true);
                Box(b, "ParapetW", new Vector3(bx - 7.8f, 0.8f, 56f), new Vector3(0.8f, 1.6f, 24.4f), bankMat, collider: true);
                Box(b, "ParapetE", new Vector3(bx + 7.8f, 0.8f, 56f), new Vector3(0.8f, 1.6f, 24.4f), bankMat, collider: true);
                Box(b, "RailW", new Vector3(bx - 7.8f, 1.75f, 56f), new Vector3(0.32f, 0.25f, 24.6f), railYellow, false);
                Box(b, "RailE", new Vector3(bx + 7.8f, 1.75f, 56f), new Vector3(0.32f, 0.25f, 24.6f), railYellow, false);

                // Iconic twin white cable-stayed pylons on Central Bridge!
                if (i == 1)
                {
                    Box(b, "PylonW", new Vector3(bx - 8.2f, 9.0f, 56f), new Vector3(1.2f, 18.0f, 1.4f), steelWhite, false);
                    Box(b, "PylonE", new Vector3(bx + 8.2f, 9.0f, 56f), new Vector3(1.2f, 18.0f, 1.4f), steelWhite, false);
                    Box(b, "PylonCross", new Vector3(bx, 16.5f, 56f), new Vector3(17.8f, 1.2f, 1.2f), steelWhite, false);
                    // Exact anchored diagonal cable stays: pylon top -> bridge deck edge (ZERO floating cables!)
                    foreach (float sx in new[] { -7.9f, 7.9f })
                    foreach (float dz in new[] { -1f, 1f })
                    {
                        Vector3 top = new Vector3(bx + sx, 16.5f, 56f);
                        Vector3 bot = new Vector3(bx + sx, 1.5f, 56f + dz * 11.2f);
                        Vector3 mid = (top + bot) * 0.5f;
                        Vector3 diff = bot - top;
                        float len = diff.magnitude;
                        var stay = Box(b, $"Stay_{sx}_{dz}", mid, new Vector3(0.18f, 0.18f, len), steelWhite, false, Quaternion.LookRotation(diff));
                        stay.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
        }

        void BuildRoadsFromGraph(Transform root)
        {
            var asphaltTex = PortTripTextures.CreateAsphaltTex();
            var roadMat = MakeStd(Color.white, 0.12f, 0f, asphaltTex, new Vector2(8f, 2f));
            var dashMat = MakeStd(new Color(0.96f, 0.94f, 0.85f), 0.15f);
            float w = PortTripRoadGraph.RoadWidth;

            foreach (var e in Graph.Edges)
            {
                var a = Graph.Nodes[e.A];
                var b = Graph.Nodes[e.B];
                float dx = b.X - a.X, dz = b.Z - a.Z;
                bool horiz = Mathf.Abs(dx) > Mathf.Abs(dz);
                float cx = (a.X + b.X) * 0.5f;
                float cz = (a.Z + b.Z) * 0.5f;
                float len = Mathf.Sqrt(dx * dx + dz * dz) + w;

                if (horiz)
                {
                    Box(root, $"Road_{a.Id}_{b.Id}", new Vector3(cx, 0.02f, cz), new Vector3(len, 0.04f, w), roadMat, false);
                    Box(root, $"EdgeN_{a.Id}_{b.Id}", new Vector3(cx, 0.045f, cz + w * 0.44f), new Vector3(len - 2f, 0.02f, 0.28f), dashMat, false);
                    Box(root, $"EdgeS_{a.Id}_{b.Id}", new Vector3(cx, 0.045f, cz - w * 0.44f), new Vector3(len - 2f, 0.02f, 0.28f), dashMat, false);
                    for (float x = Mathf.Min(a.X, b.X) + 8f; x < Mathf.Max(a.X, b.X) - 6f; x += 9f)
                        Box(root, $"DashH_{x}_{cz}", new Vector3(x, 0.048f, cz), new Vector3(3.6f, 0.02f, 0.26f), dashMat, false);
                }
                else
                {
                    Box(root, $"Road_{a.Id}_{b.Id}", new Vector3(cx, 0.02f, cz), new Vector3(w, 0.04f, len), roadMat, false);
                    Box(root, $"EdgeE_{a.Id}_{b.Id}", new Vector3(cx + w * 0.44f, 0.045f, cz), new Vector3(0.28f, 0.02f, len - 2f), dashMat, false);
                    Box(root, $"EdgeW_{a.Id}_{b.Id}", new Vector3(cx - w * 0.44f, 0.045f, cz), new Vector3(0.28f, 0.02f, len - 2f), dashMat, false);
                    for (float z = Mathf.Min(a.Z, b.Z) + 8f; z < Mathf.Max(a.Z, b.Z) - 6f; z += 9f)
                        Box(root, $"DashV_{cx}_{z}", new Vector3(cx, 0.048f, z), new Vector3(0.26f, 0.02f, 3.6f), dashMat, false);
                }
            }
        }

        void BuildCompanyTownHQ(Transform root, TMP_FontAsset uiFont)
        {
            var plazaMat = MakeStd(new Color(0.84f, 0.78f, 0.66f), 0.14f);
            var hqWall = MakeStd(new Color(0.95f, 0.93f, 0.87f), 0.22f);
            var hqRoof = MakeStd(new Color(0.10f, 0.42f, 0.68f), 0.35f);
            var glass = MakeStd(new Color(0.55f, 0.82f, 0.96f), 0.85f, 0.15f);
            var terra = MakeStd(new Color(0.82f, 0.38f, 0.20f), 0.2f);
            var yellow = MakeStd(new Color(0.95f, 0.74f, 0.14f), 0.3f);

            Box(root, "HQ_Plaza", new Vector3(0f, 0.03f, -92f), new Vector3(68f, 0.06f, 34f), plazaMat, false);
            // Main Export Company HQ Building behind spawn
            Box(root, "HQ_Building", new Vector3(0f, 6.0f, -98f), new Vector3(26f, 12.0f, 12f), hqWall, collider: true);
            Box(root, "HQ_Roof", new Vector3(0f, 12.4f, -98f), new Vector3(28f, 1.0f, 13.6f), hqRoof, false);
            Box(root, "HQ_GlassLobby", new Vector3(0f, 3.0f, -91.9f), new Vector3(16f, 5.2f, 0.2f), glass, false);
            Box(root, "HQ_WinBand2", new Vector3(0f, 8.6f, -91.9f), new Vector3(22f, 2.2f, 0.2f), glass, false);
            Box(root, "HQ_Canopy", new Vector3(0f, 5.8f, -89.5f), new Vector3(18f, 0.5f, 5.0f), yellow, false);

            // Surrounding Town Market Buildings
            Box(root, "TownHouse_W", new Vector3(-24f, 3.5f, -96f), new Vector3(12f, 7f, 10f), hqWall, collider: true);
            Box(root, "TownRoof_W", new Vector3(-24f, 7.5f, -96f), new Vector3(13.2f, 1.0f, 11.2f), terra, false);
            Box(root, "TownHouse_E", new Vector3(24f, 4.0f, -96f), new Vector3(12f, 8f, 10f), hqWall, collider: true);
            Box(root, "TownRoof_E", new Vector3(24f, 8.5f, -96f), new Vector3(13.2f, 1.0f, 11.2f), MakeStd(new Color(0.10f, 0.50f, 0.36f), 0.3f), false);

            // Start pad box on South Ave facing North toward Packing & Orchards
            Box(root, "HQ_StartPad", new Vector3(0f, 0.06f, -70f), new Vector3(10f, 0.02f, 10f), MakeEmissive(new Color(0.18f, 0.62f, 0.90f), 0.20f));
            CreateSign(root, "r6_sign_hq", new Vector3(0f, 15.2f, -96f), uiFont, new Color(1f, 0.98f, 0.88f), 9.0f);
        }

        void BuildOrchard1Plain(Transform root, TMP_FontAsset uiFont)
        {
            var padMat = MakeStd(new Color(0.68f, 0.64f, 0.52f), 0.14f);
            var wood = MakeStd(new Color(0.56f, 0.38f, 0.22f), 0.15f);
            var roof = MakeStd(new Color(0.76f, 0.42f, 0.16f), 0.22f);
            var crateMat = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());

            // Western Plain Durian Orchard around (-145, -20)
            Box(root, "Orch1_Pad", new Vector3(-145f, 0.055f, -20f), new Vector3(12f, 0.02f, 12f), MakeEmissive(new Color(0.95f, 0.74f, 0.16f), 0.22f));
            Box(root, "Orch1_Apron", new Vector3(-164f, 0.03f, -20f), new Vector3(18f, 0.06f, 24f), padMat, false);
            Box(root, "Orch1_Shed", new Vector3(-168f, 3.0f, -20f), new Vector3(8f, 6f, 14f), wood, collider: true);
            Box(root, "Orch1_Roof", new Vector3(-168f, 6.4f, -20f), new Vector3(9.6f, 0.9f, 15.6f), roof, false);
            for (int i = 0; i < 4; i++)
                Box(root, $"Orch1_Crate_{i}", new Vector3(-160f, 0.7f, -26f + i * 2.4f), new Vector3(1.8f, 1.4f, 1.8f), crateMat, false);
            // Bright roadside awning stall + fruit trees framing Orchard 1 purchase pad!
            Box(root, "Orch1_RoadStallAwning", new Vector3(-156f, 4.2f, -20f), new Vector3(5.6f, 0.4f, 11.5f), MakeStd(new Color(0.95f, 0.74f, 0.16f)), false);
            BuildDurianTree(root, new Vector3(-155f, 0f, -9f), 1.0f);
            BuildDurianTree(root, new Vector3(-155f, 0f, -31f), 1.0f);

            // Lush rows of Durian trees WITH visible hanging golden fruits!
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 6; c++)
            {
                Vector3 tp = new Vector3(-196f + r * 11f, 0f, -58f + c * 14f);
                if (Mathf.Abs(tp.z - (-20f)) < 12f && tp.x > -176f) continue;
                BuildDurianTree(root, tp, 1.0f);
            }
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 4; c++)
                BuildDurianTree(root, new Vector3(-124f + r * 12f, 0f, -46f + c * 14f), 0.95f);

            BuildWorker(root, new Vector3(-156f, 0f, -16f), Quaternion.Euler(0f, 90f, 0f), new Color(0.98f, 0.44f, 0.12f), MapLandmark.Orchard1);
            CreateSign(root, "r6_sign_orch1", new Vector3(-145f, 11.2f, -20f), uiFont, new Color(1f, 0.98f, 0.88f), 9.0f);
        }

        void BuildOrchard2Highland(Transform root, TMP_FontAsset uiFont)
        {
            var padMat = MakeStd(new Color(0.64f, 0.62f, 0.54f), 0.14f);
            var barnWall = MakeStd(new Color(0.86f, 0.80f, 0.66f), 0.18f);
            var barnRoof = MakeStd(new Color(0.62f, 0.24f, 0.16f), 0.24f);
            var terraceGrass = MakeStd(new Color(0.32f, 0.52f, 0.30f), 0.1f);
            var crateMat = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());

            // Eastern Highland Durian Orchard around (140, -25) with scenic green slope terrace!
            Box(root, "Orch2_Pad", new Vector3(140f, 0.055f, -25f), new Vector3(12f, 0.02f, 12f), MakeEmissive(new Color(0.90f, 0.48f, 0.14f), 0.24f));
            Box(root, "Orch2_Terrace", new Vector3(172f, 1.4f, -25f), new Vector3(44f, 2.8f, 66f), terraceGrass, false);
            Box(root, "Orch2_Apron", new Vector3(158f, 0.03f, -25f), new Vector3(16f, 0.06f, 24f), padMat, false);
            Box(root, "Orch2_Barn", new Vector3(166f, 3.6f, -25f), new Vector3(9f, 7.2f, 15f), barnWall, collider: true);
            Box(root, "Orch2_Roof", new Vector3(166f, 7.6f, -25f), new Vector3(10.6f, 1.0f, 16.6f), barnRoof, false);
            for (int i = 0; i < 4; i++)
                Box(root, $"Orch2_Crate_{i}", new Vector3(156f, 0.7f, -31f + i * 2.4f), new Vector3(1.8f, 1.4f, 1.8f), crateMat, false);
            // Bright roadside awning stall + fruit trees framing Orchard 2 purchase pad!
            Box(root, "Orch2_RoadStallAwning", new Vector3(152f, 4.2f, -25f), new Vector3(5.6f, 0.4f, 11.5f), MakeStd(new Color(0.90f, 0.46f, 0.14f)), false);
            BuildDurianTree(root, new Vector3(151f, 0f, -14f), 1.02f);
            BuildDurianTree(root, new Vector3(151f, 0f, -36f), 1.02f);

            // Highland Durian Trees elevated on terrace + road-side rows
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 5; c++)
                BuildDurianTree(root, new Vector3(176f + r * 12f, 2.8f, -52f + c * 14f), 1.08f);
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 4; c++)
                BuildDurianTree(root, new Vector3(120f - r * 11f, 0f, -50f + c * 13f), 0.96f);

            BuildWorker(root, new Vector3(152f, 0f, -20f), Quaternion.Euler(0f, -90f, 0f), new Color(0.95f, 0.78f, 0.14f), MapLandmark.Orchard2);
            CreateSign(root, "r6_sign_orch2", new Vector3(140f, 11.4f, -25f), uiFont, new Color(1f, 0.98f, 0.88f), 9.0f);
        }

        void BuildDurianTree(Transform root, Vector3 pos, float scale)
        {
            DurianTreeCount++;
            var t = new GameObject("DurianTree").transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            var trunkMat = MakeStd(new Color(0.46f, 0.31f, 0.18f), 0.12f);
            var leafMat = MakeStd(new Color(0.18f, 0.48f, 0.22f), 0.18f);
            var fruitMat = MakeStd(new Color(0.96f, 0.80f, 0.14f), 0.32f);

            Cyl(t, "Trunk", new Vector3(0f, 2.1f * scale, 0f), new Vector3(0.62f * scale, 2.1f * scale, 0.62f * scale), trunkMat, false);
            Sphere(t, "Canopy1", new Vector3(0f, 4.9f * scale, 0f), new Vector3(4.6f * scale, 3.8f * scale, 4.6f * scale), leafMat);
            Sphere(t, "Canopy2", new Vector3(0.9f * scale, 6.2f * scale, 0.6f * scale), new Vector3(3.0f * scale, 2.6f * scale, 3.0f * scale), leafMat);
            // Visible hanging golden durian fruits!
            Sphere(t, "Fruit1", new Vector3(1.5f * scale, 3.4f * scale, 1.0f * scale), Vector3.one * (0.72f * scale), fruitMat);
            Sphere(t, "Fruit2", new Vector3(-1.3f * scale, 3.6f * scale, 1.1f * scale), Vector3.one * (0.68f * scale), fruitMat);
            Sphere(t, "Fruit3", new Vector3(0.2f * scale, 3.3f * scale, -1.6f * scale), Vector3.one * (0.70f * scale), fruitMat);
        }

        void BuildPackingInspectionHub(Transform root, TMP_FontAsset uiFont)
        {
            var whiteMat = MakeStd(new Color(0.94f, 0.95f, 0.92f), 0.24f);
            var tealMat = MakeStd(new Color(0.08f, 0.54f, 0.48f), 0.32f);
            var yellowMat = MakeStd(new Color(0.94f, 0.72f, 0.14f), 0.35f);
            var redMat = MakeStd(new Color(0.86f, 0.24f, 0.20f), 0.3f);
            var crateMat = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());

            // Mandatory Packing & Inspection Hall on Central Mid-Valley Hub (0, 15) — FREE (0 toll!)
            Box(root, "Pack_Hall", new Vector3(-26f, 4.0f, 30f), new Vector3(24f, 8f, 12f), whiteMat, collider: true);
            Box(root, "Pack_Roof", new Vector3(-26f, 8.5f, 30f), new Vector3(25.6f, 1.1f, 13.6f), tealMat, false);
            Box(root, "Pack_Awning", new Vector3(-26f, 5.2f, 22.8f), new Vector3(22f, 0.5f, 3.8f), yellowMat, false);
            for (int i = 0; i < 4; i++)
                Box(root, $"Pack_Crate_{i}", new Vector3(-32f + i * 2.4f, 0.7f, 23f), new Vector3(1.6f, 1.4f, 1.6f), crateMat, false);
            BuildForklift(root, new Vector3(-16f, 0f, 26f), Quaternion.Euler(0f, 180f, 0f), crateMat);

            // Open Archway spanning road at (0, 15) (zero wide roof hiding truck!)
            Box(root, "Pack_ArchW", new Vector3(-8.4f, 4.0f, 15f), new Vector3(1.2f, 8.0f, 1.2f), tealMat, collider: true);
            Box(root, "Pack_ArchE", new Vector3(8.4f, 4.0f, 15f), new Vector3(1.2f, 8.0f, 1.2f), tealMat, collider: true);
            Box(root, "Pack_ArchTop", new Vector3(0f, 8.0f, 15f), new Vector3(18.2f, 1.5f, 2.0f), tealMat, false);
            Box(root, "Pack_ArchTrim", new Vector3(0f, 8.9f, 15f), new Vector3(18.8f, 0.35f, 2.4f), whiteMat, false);
            Box(root, "Pack_Pad", new Vector3(0f, 0.055f, 15f), new Vector3(12f, 0.02f, 12f), MakeEmissive(new Color(0.14f, 0.78f, 0.70f), 0.22f));

            var armPivot = new GameObject("PackingBarrierPivot").transform;
            armPivot.SetParent(root, false);
            armPivot.localPosition = new Vector3(-6.8f, 1.35f, 22.8f);
            _packingArm = armPivot;
            Box(armPivot, "PackArm", new Vector3(6.8f, 0f, 0f), new Vector3(13.2f, 0.32f, 0.32f), redMat, false);

            BuildWorker(root, new Vector3(-10.5f, 0f, 22f), Quaternion.Euler(0f, 180f, 0f), new Color(0.76f, 0.92f, 0.18f), MapLandmark.PackingPlant);
            CreateSign(root, "r6_sign_pack", new Vector3(0f, 12.2f, 15f), uiFont, Color.white, 9.2f);
        }

        void BuildSeaportBuyerA(Transform root, TMP_FontAsset uiFont)
        {
            var craneYellow = MakeStd(new Color(0.94f, 0.72f, 0.14f), 0.35f, 0.15f);
            var steelDark = MakeStd(new Color(0.24f, 0.28f, 0.32f), 0.4f, 0.3f);
            var glassBlue = MakeStd(new Color(0.55f, 0.82f, 0.96f), 0.85f, 0.15f);
            var portGreen = MakeEmissive(new Color(0.12f, 0.72f, 0.46f), 0.24f);
            var lockBar = MakeStd(new Color(0.82f, 0.84f, 0.86f), 0.72f, 0.75f);

            // Seaport berth at NW (-155, 95) along Northern Ocean!
            Box(root, "PortA_Pad", new Vector3(-155f, 0.055f, 95f), new Vector3(13f, 0.02f, 12f), portGreen);
            Box(root, "PortA_ArchN", new Vector3(-155f, 4.4f, 102.6f), new Vector3(1.2f, 8.8f, 1.2f), craneYellow, collider: true);
            Box(root, "PortA_ArchS", new Vector3(-155f, 4.4f, 87.4f), new Vector3(1.2f, 8.8f, 1.2f), craneYellow, collider: true);
            Box(root, "PortA_ArchTop", new Vector3(-155f, 8.6f, 95f), new Vector3(2.8f, 1.6f, 16.6f), portGreen, false);

            // Steel crane rails & 2 working gantry cranes (same polished r5 design!)
            Box(root, "PortA_Rail1", new Vector3(-155f, 0.08f, 105.0f), new Vector3(58f, 0.14f, 0.45f), steelDark, false);
            Box(root, "PortA_Rail2", new Vector3(-155f, 0.08f, 109.4f), new Vector3(58f, 0.14f, 0.45f), steelDark, false);
            var contTeal = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.12f, 0.56f, 0.44f)));
            var contCoral = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.86f, 0.34f, 0.22f)));
            var contGold = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.92f, 0.70f, 0.16f)));
            var r1 = BuildWorkingGantryCrane(root, new Vector3(-168f, 0f, 107.2f), craneYellow, steelDark, glassBlue, contCoral, 0f);
            _primaryTrolley = r1.Trolley;
            _cranes.Add(r1);
            _cranes.Add(BuildWorkingGantryCrane(root, new Vector3(-142f, 0f, 107.2f), craneYellow, steelDark, glassBlue, contTeal, 3.1f));

            _cargoShip = BuildCargoShip(root, new Vector3(-155f, -0.4f, 124f));

            // Container stacks near Seaport
            PlaceContainerStack(root, new Vector3(-186f, 0.05f, 80f), 2, 2, contCoral, contGold, lockBar);
            PlaceContainerStack(root, new Vector3(-130f, 0.05f, 80f), 2, 1, contTeal, contCoral, lockBar);

            BuildWorker(root, new Vector3(-148f, 0f, 103.6f), Quaternion.Euler(0f, 180f, 0f), new Color(0.98f, 0.44f, 0.12f), MapLandmark.SeaportA);
            CreateSign(root, "r6_sign_port", new Vector3(-155f, 12.6f, 95f), uiFont, Color.white, 9.4f);
        }

        void BuildLandBorderBuyerB(Transform root, TMP_FontAsset uiFont)
        {
            var redMat = MakeStd(new Color(0.80f, 0.20f, 0.18f), 0.3f);
            var goldMat = MakeStd(new Color(0.96f, 0.76f, 0.16f), 0.42f, 0.15f);
            var creamMat = MakeStd(new Color(0.95f, 0.92f, 0.84f), 0.2f);
            var padMat = MakeEmissive(new Color(0.86f, 0.24f, 0.20f), 0.20f);
            var glass = MakeStd(new Color(0.55f, 0.82f, 0.96f), 0.85f, 0.15f);

            // Grand Land Border Customs Gate at NE (165, 95) framed by limestone mountains!
            Box(root, "BorderB_Pad", new Vector3(165f, 0.055f, 95f), new Vector3(13f, 0.02f, 12f), padMat);
            Box(root, "BorderB_PillarN", new Vector3(165f, 5.2f, 103.0f), new Vector3(2.2f, 10.4f, 2.2f), creamMat, collider: true);
            Box(root, "BorderB_PillarS", new Vector3(165f, 5.2f, 87.0f), new Vector3(2.2f, 10.4f, 2.2f), creamMat, collider: true);
            Box(root, "BorderB_Beam", new Vector3(165f, 9.8f, 95f), new Vector3(4.2f, 2.6f, 19.6f), redMat, false);
            Box(root, "BorderB_RoofTrim", new Vector3(165f, 11.4f, 95f), new Vector3(5.6f, 0.7f, 22.0f), goldMat, false);

            // Customs inspection booth + twin flagpoles
            Box(root, "BorderB_Booth", new Vector3(156f, 2.4f, 105.5f), new Vector3(10f, 4.8f, 4.8f), creamMat, collider: true);
            Box(root, "BorderB_BoothRoof", new Vector3(156f, 5.1f, 105.5f), new Vector3(11.2f, 0.6f, 5.6f), redMat, false);
            Box(root, "BorderB_BoothWin", new Vector3(156f, 2.8f, 103.0f), new Vector3(7.5f, 1.8f, 0.14f), glass, false);
            BuildFlagpole(root, new Vector3(174f, 0f, 104.5f), redMat, goldMat);
            BuildFlagpole(root, new Vector3(178f, 0f, 104.5f), redMat, goldMat);

            // Border barrier arm
            var armPivot = new GameObject("BorderBarrierPivot").transform;
            armPivot.SetParent(root, false);
            armPivot.localPosition = new Vector3(165f, 1.35f, 101.5f);
            _borderArm = armPivot;
            Box(armPivot, "BorderArm", new Vector3(0f, 0f, -6.2f), new Vector3(0.32f, 0.32f, 12.2f), redMat, false);

            // Queue of 3 freight trucks beyond the customs gate (visual depth!)
            BuildMiniTruck(root, new Vector3(183f, 0f, 95f), Quaternion.Euler(0f, 90f, 0f), new Color(0.86f, 0.88f, 0.90f));
            BuildMiniTruck(root, new Vector3(193f, 0f, 95f), Quaternion.Euler(0f, 90f, 0f), new Color(0.22f, 0.48f, 0.72f));
            BuildMiniTruck(root, new Vector3(203f, 0f, 95f), Quaternion.Euler(0f, 90f, 0f), new Color(0.18f, 0.56f, 0.40f));

            BuildWorker(root, new Vector3(162f, 0f, 102.6f), Quaternion.Euler(0f, 180f, 0f), new Color(0.98f, 0.44f, 0.12f), MapLandmark.LandBorderB);
            CreateSign(root, "r6_sign_border", new Vector3(165f, 14.5f, 95f), uiFont, new Color(1f, 0.98f, 0.88f), 9.6f);
        }

        void BuildFlagpole(Transform root, Vector3 pos, Material flagMat, Material trimMat)
        {
            Cyl(root, "Pole", pos + Vector3.up * 5.5f, new Vector3(0.22f, 5.5f, 0.22f), trimMat, false);
            Box(root, "Flag", pos + new Vector3(1.4f, 9.8f, 0f), new Vector3(2.8f, 1.6f, 0.12f), flagMat, false);
        }

        void BuildLandmarksAndTrees(Transform root)
        {
            var trunkMat = MakeStd(new Color(0.50f, 0.34f, 0.20f), 0.12f);
            var leafMat = MakeStd(new Color(0.20f, 0.54f, 0.24f), 0.2f);
            var pineMat = MakeStd(new Color(0.14f, 0.38f, 0.22f), 0.16f);

            // Boulevard palm trees along South & Mid highways
            for (float x = -125f; x <= 125f; x += 32f)
            {
                if (Mathf.Abs(x) < 18f || Mathf.Abs(x + 95f) < 16f || Mathf.Abs(x - 105f) < 16f) continue;
                BuildPalmTree(root, new Vector3(x, 0f, -81f), trunkMat, leafMat);
                BuildPalmTree(root, new Vector3(x, 0f, -59f), trunkMat, leafMat);
                BuildPalmTree(root, new Vector3(x, 0f, 27f), trunkMat, leafMat);
            }
            // Mountain pines around NE border hills
            Vector3[] pines =
            {
                new Vector3(132f, 0f, 108f), new Vector3(144f, 0f, 112f),
                new Vector3(186f, 0f, 110f), new Vector3(196f, 0f, 108f),
                new Vector3(122f, 0f, 82f),  new Vector3(188f, 0f, 82f)
            };
            foreach (var p in pines)
            {
                Cyl(root, "PineTrunk", p + Vector3.up * 1.4f, new Vector3(0.4f, 1.4f, 0.4f), trunkMat, false);
                Sphere(root, "PineTop1", p + Vector3.up * 4.2f, new Vector3(3.4f, 4.4f, 3.4f), pineMat);
                Sphere(root, "PineTop2", p + Vector3.up * 6.8f, new Vector3(2.1f, 3.0f, 2.1f), pineMat);
            }
        }

        void BuildSignpostsAtJunctions(Transform root, TMP_FontAsset uiFont)
        {
            // Compact roadside guide posts slightly offset from bridge deck so signs never block camera!
            CreateSign(root, "r6_jct_hq", new Vector3(18f, 7.2f, -54f), uiFont, new Color(1f, 0.96f, 0.78f), 5.6f);
            CreateSign(root, "r6_jct_north", new Vector3(18f, 7.2f, 80f), uiFont, new Color(1f, 0.96f, 0.78f), 5.8f);
        }

        void BuildLandmarkTriggers(Transform root)
        {
            foreach (var n in Graph.Nodes)
            {
                if (n.Landmark == MapLandmark.None || n.Landmark == MapLandmark.CompanyHQ) continue;
                var go = new GameObject($"Trigger_{n.Landmark}");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(n.X, 1.8f, n.Z);
                var bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(13f, 4.0f, 13f);
                var trig = go.AddComponent<PortTripRegionTrigger>();
                trig.Landmark = n.Landmark;
                trig.OnTruckEntered = lm => OnLandmarkTriggered?.Invoke(lm);
                trig.OnTruckExited = lm => OnLandmarkExited?.Invoke(lm);
            }
        }

        void BuildActiveBeacon(Transform root)
        {
            _beaconRoot = new GameObject("ActiveDestinationBeacon").transform;
            _beaconRoot.SetParent(root, false);
            var arrowMat = MakeEmissive(new Color(1.0f, 0.84f, 0.14f), 0.75f);
            Box(_beaconRoot, "BeaconShaft", new Vector3(0f, 18.0f, 0f), new Vector3(1.6f, 4.8f, 1.6f), arrowMat, false);
            var tip = Box(_beaconRoot, "BeaconTip", new Vector3(0f, 15.0f, 0f), new Vector3(3.4f, 3.4f, 1.6f), arrowMat, false, Quaternion.Euler(0f, 0f, 45f));

            var ringTex = PortTripTextures.CreateRingTex(new Color(1.0f, 0.88f, 0.18f, 0.94f));
            var ringMat = MakeTrans(ringTex, Color.white);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "BeaconRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(_beaconRoot, false);
            ring.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(16f, 16f, 1f);
            ring.GetComponent<Renderer>().sharedMaterial = ringMat;
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _beaconRing = ring.transform;
        }

        void BuildGpsChevronPool(Transform root)
        {
            var chevronTex = PortTripTextures.CreateChevronTex(new Color(1.0f, 0.86f, 0.16f, 0.96f));
            _chevMatGold = MakeTrans(chevronTex, Color.white);
            _chevMatTeal = MakeTrans(chevronTex, new Color(0.18f, 0.95f, 0.84f, 0.96f));
            _chevMatGreen = MakeTrans(chevronTex, new Color(0.24f, 0.98f, 0.56f, 0.96f));

            for (int i = 0; i < 64; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"GpsChev_{i}";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.localScale = new Vector3(4.2f, 4.2f, 1f);
                q.GetComponent<Renderer>().sharedMaterial = _chevMatGold;
                q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                q.SetActive(false);
                _gpsChevronPool.Add(q);
            }
        }

        /// <summary>
        /// Vẽ lại các mũi tên dẫn đường nổi bật DỌC THEO mạng đường thực tế (0 bao giờ xuyên nhà, sông hay núi!).
        /// </summary>
        public void UpdateGpsPathVisuals(GpsGuidance guidance, Vector3 truckPos)
        {
            int used = 0;
            if (guidance.Valid && guidance.NodePath != null && guidance.NodePath.Count > 0)
            {
                Material mat = guidance.TargetLandmark == MapLandmark.PackingPlant ? _chevMatTeal
                             : (guidance.TargetLandmark == MapLandmark.SeaportA || guidance.TargetLandmark == MapLandmark.LandBorderB ? _chevMatGreen : _chevMatGold);

                Vector3 prev = new Vector3(guidance.NearestRoadX, 0.14f, guidance.NearestRoadZ);
                for (int ni = 0; ni < guidance.NodePath.Count && used < _gpsChevronPool.Count; ni++)
                {
                    var node = Graph.Nodes[guidance.NodePath[ni]];
                    Vector3 cur = new Vector3(node.X, 0.14f, node.Z);
                    Vector3 diff = cur - prev;
                    float dist = diff.magnitude;
                    if (dist >= 4f)
                    {
                        Vector3 dir = diff / dist;
                        Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
                        float step = 12f;
                        for (float d = 4f; d <= dist - 2f && used < _gpsChevronPool.Count; d += step)
                        {
                            var q = _gpsChevronPool[used++];
                            q.SetActive(true);
                            q.transform.position = prev + dir * d;
                            q.transform.rotation = rot;
                            q.GetComponent<Renderer>().sharedMaterial = mat;
                        }
                    }
                    prev = cur;
                }
            }
            ActiveChevronCount = used;
            for (int i = used; i < _gpsChevronPool.Count; i++)
                if (_gpsChevronPool[i].activeSelf) _gpsChevronPool[i].SetActive(false);
        }

        void BuildRecoveryPoints()
        {
            var pts = new List<Vector3>();
            foreach (var n in Graph.Nodes)
                pts.Add(new Vector3(n.X, 0f, n.Z));
            RoadRecoveryPoints = pts.ToArray();
        }

        CraneAnimRig BuildWorkingGantryCrane(Transform root, Vector3 pos, Material yellow, Material steel, Material glass, Material payloadMat, float phaseOffset)
        {
            var g = new GameObject("WorkingGantryCrane").transform;
            g.SetParent(root, false);
            g.localPosition = pos;
            Box(g, "BogieFL", new Vector3(-4.2f, 0.45f, 2.2f), new Vector3(2.2f, 0.9f, 1.4f), steel, false);
            Box(g, "BogieFR", new Vector3(4.2f, 0.45f, 2.2f), new Vector3(2.2f, 0.9f, 1.4f), steel, false);
            Box(g, "BogieBL", new Vector3(-4.2f, 0.45f, -2.2f), new Vector3(2.2f, 0.9f, 1.4f), steel, false);
            Box(g, "BogieBR", new Vector3(4.2f, 0.45f, -2.2f), new Vector3(2.2f, 0.9f, 1.4f), steel, false);
            Box(g, "LegFL", new Vector3(-4.2f, 10.2f, 2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow, false);
            Box(g, "LegFR", new Vector3(4.2f, 10.2f, 2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow, false);
            Box(g, "LegBL", new Vector3(-4.2f, 10.2f, -2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow, false);
            Box(g, "LegBR", new Vector3(4.2f, 10.2f, -2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow, false);
            Box(g, "BraceL1", new Vector3(-4.2f, 5.8f, 0f), new Vector3(0.36f, 0.36f, 10.6f), yellow, false, Quaternion.Euler(56f, 0f, 0f));
            Box(g, "BraceR1", new Vector3(4.2f, 5.8f, 0f), new Vector3(0.36f, 0.36f, 10.6f), yellow, false, Quaternion.Euler(56f, 0f, 0f));
            Box(g, "BraceF1", new Vector3(0f, 15.2f, 2.2f), new Vector3(9.4f, 0.38f, 0.38f), yellow, false, Quaternion.Euler(0f, 0f, 34f));
            Box(g, "StayF", new Vector3(0f, 22.8f, 8.5f), new Vector3(0.24f, 0.24f, 18.0f), steel, false, Quaternion.Euler(22f, 0f, 0f));
            Box(g, "StayB", new Vector3(0f, 22.8f, -5.0f), new Vector3(0.24f, 0.24f, 11.2f), steel, false, Quaternion.Euler(-38f, 0f, 0f));
            Box(g, "ApexPostL", new Vector3(-1.4f, 23.0f, 0f), new Vector3(0.55f, 6.2f, 0.55f), yellow, false);
            Box(g, "ApexPostR", new Vector3(1.4f, 23.0f, 0f), new Vector3(0.55f, 6.2f, 0.55f), yellow, false);
            Box(g, "ApexCross", new Vector3(0f, 26.0f, 0f), new Vector3(3.4f, 0.55f, 0.55f), yellow, false);
            Box(g, "BeamMid", new Vector3(0f, 11.4f, 0f), new Vector3(9.6f, 0.9f, 5.4f), yellow, false);
            Box(g, "BeamTop", new Vector3(0f, 19.8f, 0f), new Vector3(9.6f, 1.3f, 5.4f), yellow, false);
            Box(g, "Boom", new Vector3(0f, 19.4f, 9.5f), new Vector3(2.2f, 1.2f, 26f), yellow, false);

            var trolley = new GameObject("CraneTrolley").transform;
            trolley.SetParent(g, false);
            trolley.localPosition = new Vector3(0f, 18.4f, 8f);
            Box(trolley, "TrolleyCar", Vector3.zero, new Vector3(2.8f, 0.9f, 3.2f), steel, false);
            Box(trolley, "OpCab", new Vector3(1.75f, -1.05f, 0.35f), new Vector3(1.55f, 1.65f, 2.15f), yellow, false);
            Box(trolley, "OpGlassFront", new Vector3(1.75f, -0.95f, 1.44f), new Vector3(1.25f, 1.05f, 0.08f), glass, false);
            var cableL = Box(trolley, "CableL", new Vector3(-0.95f, -3.5f, 0f), new Vector3(0.18f, 6.2f, 0.18f), steel, false).transform;
            var cableR = Box(trolley, "CableR", new Vector3(0.95f, -3.5f, 0f), new Vector3(0.18f, 6.2f, 0.18f), steel, false).transform;
            var spreader = Box(trolley, "Spreader", new Vector3(0f, -6.7f, 0f), new Vector3(2.95f, 0.45f, 6.35f), yellow, false).transform;
            var spreaderRail = Box(trolley, "SpreaderRail", new Vector3(0f, -6.42f, 0f), new Vector3(2.2f, 0.18f, 5.4f), steel, false).transform;
            var payload = Box(trolley, "LiftedContainer", new Vector3(0f, -8.2f, 0f), new Vector3(2.85f, 2.55f, 6.2f), payloadMat, false).transform;

            return new CraneAnimRig { Trolley = trolley, CableL = cableL, CableR = cableR, Spreader = spreader, SpreaderRail = spreaderRail, PayloadBox = payload, PhaseOffset = phaseOffset };
        }

        Transform BuildCargoShip(Transform root, Vector3 pos)
        {
            var ship = new GameObject("CargoShip").transform;
            ship.SetParent(root, false);
            ship.localPosition = pos;
            var hullRed = MakeStd(new Color(0.74f, 0.20f, 0.16f), 0.28f);
            var hullDark = MakeStd(new Color(0.14f, 0.22f, 0.30f), 0.35f);
            var deckMat = MakeStd(new Color(0.40f, 0.43f, 0.46f), 0.2f);
            var whiteMat = MakeStd(new Color(0.92f, 0.92f, 0.90f), 0.25f);
            var winMat = MakeStd(new Color(0.16f, 0.32f, 0.46f), 0.85f, 0.2f);
            var cColors = new[]
            {
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.12f, 0.56f, 0.44f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.86f, 0.34f, 0.22f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.18f, 0.44f, 0.72f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.92f, 0.68f, 0.16f)))
            };
            Box(ship, "HullLower", Vector3.zero, new Vector3(54f, 3.6f, 13.5f), hullRed, false);
            Box(ship, "HullUpper", new Vector3(0f, 3.0f, 0f), new Vector3(56f, 2.8f, 14.2f), hullDark, false);
            Box(ship, "Deck", new Vector3(0f, 4.5f, 0f), new Vector3(54f, 0.4f, 13.6f), deckMat, false);
            Box(ship, "Bridge1", new Vector3(-21f, 8.0f, 0f), new Vector3(8.5f, 7.0f, 11.2f), whiteMat, false);
            Box(ship, "Bridge2", new Vector3(-20.5f, 13.2f, 0f), new Vector3(6.5f, 3.8f, 12.2f), whiteMat, false);
            Box(ship, "BridgeWinFront", new Vector3(-17.2f, 13.6f, 0f), new Vector3(0.25f, 1.45f, 10.6f), winMat, false);
            Box(ship, "BridgeWinSideS", new Vector3(-20.5f, 13.6f, -6.12f), new Vector3(5.6f, 1.45f, 0.20f), winMat, false);
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 4; c++)
                Box(ship, $"CabinWinS_{r}_{c}", new Vector3(-23.6f + c * 1.75f, 6.9f + r * 2.5f, -5.62f), new Vector3(0.95f, 0.72f, 0.14f), winMat, false);
            Box(ship, "Funnel", new Vector3(-23.5f, 15.8f, 0f), new Vector3(2.8f, 4.4f, 3.2f), hullRed, false);
            int ci = 0;
            for (int bx = 0; bx < 5; bx++)
            for (int bz = -1; bz <= 1; bz++)
            for (int by = 0; by < 2 + ((bx + bz) & 1); by++)
                Box(ship, $"ShipCont_{bx}_{bz}_{by}", new Vector3(-11f + bx * 7.4f, 6.0f + by * 2.5f, bz * 3.4f), new Vector3(6.6f, 2.35f, 2.9f), cColors[ci++ % cColors.Length], false);
            return ship;
        }

        void PlaceContainerStack(Transform root, Vector3 basePos, int countZ, int height, Material m1, Material m2, Material lockMat)
        {
            var frameDark = MakeStd(new Color(0.20f, 0.22f, 0.24f), 0.35f, 0.4f);
            for (int iz = 0; iz < countZ; iz++)
            for (int ih = 0; ih < height; ih++)
            {
                Vector3 p = basePos + new Vector3(0f, 1.3f + ih * 2.6f, (iz - (countZ - 1) * 0.5f) * 3.1f);
                var c = Box(root, $"Cont_{basePos.x}_{iz}_{ih}", p, new Vector3(6.8f, 2.55f, 2.85f), (iz + ih) % 2 == 0 ? m1 : m2, collider: true);
                foreach (float sx in new[] { 0.505f, -0.505f })
                {
                    Box(c.transform, "DoorSeam", new Vector3(sx, 0f, 0f), new Vector3(0.018f, 0.90f, 0.025f), frameDark, false);
                    Box(c.transform, "LockBar1", new Vector3(sx * 1.01f, 0f, -0.20f), new Vector3(0.022f, 0.88f, 0.036f), lockMat, false);
                    Box(c.transform, "LockBar2", new Vector3(sx * 1.01f, 0f, 0.20f), new Vector3(0.022f, 0.88f, 0.036f), lockMat, false);
                }
            }
        }

        void BuildForklift(Transform root, Vector3 pos, Quaternion rot, Material crateMat)
        {
            var fl = new GameObject("PortForklift").transform;
            fl.SetParent(root, false);
            fl.localPosition = pos;
            fl.localRotation = rot;
            var yellow = MakeStd(new Color(0.95f, 0.72f, 0.12f), 0.38f);
            var dark = MakeStd(new Color(0.18f, 0.20f, 0.22f), 0.3f);
            Box(fl, "Body", new Vector3(0f, 0.75f, -0.2f), new Vector3(1.35f, 0.9f, 2.0f), yellow, false);
            Box(fl, "Cage", new Vector3(0f, 1.65f, -0.35f), new Vector3(1.25f, 0.9f, 1.3f), dark, false);
            Box(fl, "CrateLoad", new Vector3(0f, 0.92f, 1.65f), new Vector3(1.1f, 1.05f, 1.1f), crateMat, false);
        }

        void BuildMiniTruck(Transform root, Vector3 pos, Quaternion rot, Color cabCol)
        {
            var t = new GameObject("QueuedTruck").transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            t.localRotation = rot;
            var cab = MakeStd(cabCol, 0.35f);
            var glass = MakeStd(new Color(0.24f, 0.42f, 0.58f), 0.85f, 0.15f);
            var dark = MakeStd(new Color(0.18f, 0.20f, 0.22f), 0.25f);
            var box = MakeStd(new Color(0.92f, 0.90f, 0.84f), 0.22f);
            Box(t, "Cab", new Vector3(0f, 1.1f, 1.25f), new Vector3(1.8f, 1.3f, 1.3f), cab, false);
            Box(t, "Windshield", new Vector3(0f, 1.32f, 1.91f), new Vector3(1.52f, 0.58f, 0.06f), glass, false);
            Box(t, "Cargo", new Vector3(0f, 1.45f, -1.0f), new Vector3(2.0f, 1.9f, 3.2f), box, false);
            Cyl(t, "W1", new Vector3(-0.92f, 0.38f, 1.15f), new Vector3(0.76f, 0.18f, 0.76f), dark, false, Quaternion.Euler(0, 0, 90));
            Cyl(t, "W2", new Vector3(0.92f, 0.38f, 1.15f), new Vector3(0.76f, 0.18f, 0.76f), dark, false, Quaternion.Euler(0, 0, 90));
            Cyl(t, "W3", new Vector3(-0.92f, 0.38f, -1.35f), new Vector3(0.76f, 0.18f, 0.76f), dark, false, Quaternion.Euler(0, 0, 90));
            Cyl(t, "W4", new Vector3(0.92f, 0.38f, -1.35f), new Vector3(0.76f, 0.18f, 0.76f), dark, false, Quaternion.Euler(0, 0, 90));
        }

        void BuildWorker(Transform root, Vector3 pos, Quaternion rot, Color vestColor, MapLandmark station)
        {
            var w = new GameObject($"Worker_{station}").transform;
            w.SetParent(root, false);
            w.localPosition = pos;
            w.localRotation = rot;
            var skin = MakeStd(new Color(0.92f, 0.76f, 0.60f), 0.15f);
            var pants = MakeStd(new Color(0.16f, 0.24f, 0.34f), 0.15f);
            var vest = MakeStd(vestColor, 0.25f);
            var stripe = MakeEmissive(new Color(0.95f, 0.98f, 0.85f), 0.35f);
            var hat = MakeStd(new Color(0.98f, 0.82f, 0.14f), 0.45f);
            Box(w, "LegL", new Vector3(-0.18f, 0.45f, 0f), new Vector3(0.24f, 0.9f, 0.26f), pants, false);
            Box(w, "LegR", new Vector3(0.18f, 0.45f, 0f), new Vector3(0.24f, 0.9f, 0.26f), pants, false);
            Box(w, "Torso", new Vector3(0f, 1.25f, 0f), new Vector3(0.68f, 0.78f, 0.38f), vest, false);
            Box(w, "ReflectiveBand", new Vector3(0f, 1.15f, 0f), new Vector3(0.71f, 0.12f, 0.41f), stripe, false);
            Box(w, "Head", new Vector3(0f, 1.90f, 0f), new Vector3(0.40f, 0.38f, 0.38f), skin, false);
            Cyl(w, "HardHatBrim", new Vector3(0f, 2.09f, 0.04f), new Vector3(0.66f, 0.04f, 0.72f), hat, false);
            Cyl(w, "HardHatDome", new Vector3(0f, 2.18f, 0f), new Vector3(0.50f, 0.13f, 0.50f), hat, false);
            Box(w, "ArmL", new Vector3(-0.48f, 1.25f, 0f), new Vector3(0.20f, 0.68f, 0.20f), vest, false);
            var armPivot = new GameObject("ArmRPivot").transform;
            armPivot.SetParent(w, false);
            armPivot.localPosition = new Vector3(0.48f, 1.54f, 0f);
            Box(armPivot, "ArmR", new Vector3(0f, -0.32f, 0f), new Vector3(0.20f, 0.68f, 0.20f), vest, false);
            _workers.Add(new WorkerRig { Root = w, RightArm = armPivot, Station = station });
        }

        void BuildPalmTree(Transform root, Vector3 pos, Material trunk, Material leaf)
        {
            var t = new GameObject("Palm").transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            Cyl(t, "Trunk", new Vector3(0f, 2.6f, 0f), new Vector3(0.48f, 2.6f, 0.48f), trunk, false, Quaternion.Euler(4f, 0f, 5f));
            for (int i = 0; i < 6; i++)
            {
                var rot = Quaternion.Euler(22f, i * 60f, 0f);
                Box(t, $"Frond_{i}", new Vector3(0f, 5.2f, 0f) + rot * new Vector3(0f, 0f, 1.8f), new Vector3(0.95f, 0.16f, 3.6f), leaf, false, rot);
            }
        }

        void CreateSign(Transform root, string key, Vector3 pos, TMP_FontAsset uiFont, Color color, float fontSize)
        {
            var holder = new GameObject($"SignBoard_{key}");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = pos;
            Box(holder.transform, "Board", new Vector3(0f, 0f, 0.14f), new Vector3(13.6f, 2.5f, 0.2f), MakeStd(new Color(0.06f, 0.25f, 0.19f), 0.2f), false);
            Box(holder.transform, "Border", new Vector3(0f, 0f, 0.22f), new Vector3(14.1f, 2.9f, 0.1f), MakeStd(new Color(0.96f, 0.74f, 0.18f), 0.35f), false);
            var go = new GameObject($"Sign_{key}", typeof(TextMeshPro));
            go.transform.SetParent(holder.transform, false);
            var tmp = go.GetComponent<TextMeshPro>();
            if (uiFont != null) tmp.font = uiFont;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.rectTransform.sizeDelta = new Vector2(13.2f, 2.3f);
            _signs[key] = tmp;
        }

        public void SetActiveTargetLandmark(MapLandmark lm)
        {
            _activeTarget = lm;
            _delivered = (lm == MapLandmark.None);
            if (_beaconRoot != null)
            {
                if (lm == MapLandmark.None) _beaconRoot.gameObject.SetActive(false);
                else
                {
                    var node = Graph.GetNode(PortTripRoadGraph.NodeIdForLandmark(lm));
                    _beaconRoot.gameObject.SetActive(true);
                    _beaconRoot.position = new Vector3(node.X, 0f, node.Z);
                }
            }
        }

        public void SetPackingOpen(bool open) => _packingOpen = open;
        public void SetBorderOpen(bool open) => _borderOpen = open;

        public void RefreshSignLabels()
        {
            foreach (var kv in _signs)
                kv.Value.text = PortTripLoc.T(kv.Key);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Camera.main != null)
            {
                Vector3 camFwd = Camera.main.transform.forward;
                foreach (var kv in _signs)
                    if (kv.Value != null && kv.Value.transform.parent != null)
                        kv.Value.transform.parent.rotation = Quaternion.LookRotation(camFwd, Vector3.up);
            }
            if (dt <= 0f) return;

            CraneAnimTime += dt;
            float t = CraneAnimTime;

            if (_waterMat != null) _waterMat.mainTextureOffset = new Vector2(t * 0.02f, t * 0.01f);
            if (_riverMat != null) _riverMat.mainTextureOffset = new Vector2(t * 0.06f, 0f);

            if (_cargoShip != null)
            {
                var p = _cargoShip.localPosition;
                p.y = -0.4f + Mathf.Sin(t * 1.0f) * 0.22f;
                _cargoShip.localPosition = p;
                _cargoShip.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 0.8f, 0f, Mathf.Cos(t * 0.55f) * 0.45f);
            }

            foreach (var cr in _cranes)
            {
                float cyc = (t * 0.55f + cr.PhaseOffset) % (Mathf.PI * 2f);
                float tz = Mathf.Lerp(5.5f, 15.5f, Mathf.Sin(cyc) * 0.5f + 0.5f);
                float drop = Mathf.Lerp(3.2f, 7.6f, Mathf.Cos(cyc * 2f) * 0.5f + 0.5f);
                cr.Trolley.localPosition = new Vector3(0f, 18.4f, tz);
                cr.CableL.localScale = new Vector3(0.18f, drop, 0.18f);
                cr.CableL.localPosition = new Vector3(-0.95f, -drop * 0.5f - 0.35f, 0f);
                cr.CableR.localScale = new Vector3(0.18f, drop, 0.18f);
                cr.CableR.localPosition = new Vector3(0.95f, -drop * 0.5f - 0.35f, 0f);
                cr.Spreader.localPosition = new Vector3(0f, -drop - 0.58f, 0f);
                cr.SpreaderRail.localPosition = new Vector3(0f, -drop - 0.28f, 0f);
                cr.PayloadBox.localPosition = new Vector3(0f, -drop - 2.08f, 0f);
            }

            foreach (var wk in _workers)
            {
                if (wk.RightArm == null) continue;
                bool active = (_activeTarget == wk.Station) || (_delivered && (wk.Station == MapLandmark.SeaportA || wk.Station == MapLandmark.LandBorderB));
                wk.RightArm.localRotation = Quaternion.Euler(active ? (-125f + Mathf.Sin(t * 9f) * 35f) : -12f, 0f, 0f);
            }

            if (_packingArm != null)
            {
                float a = Mathf.MoveTowardsAngle(_packingArm.localEulerAngles.z, _packingOpen ? 82f : 0f, dt * 120f);
                _packingArm.localRotation = Quaternion.Euler(0f, 0f, a);
            }
            if (_borderArm != null)
            {
                float a = Mathf.MoveTowardsAngle(_borderArm.localEulerAngles.x, _borderOpen ? -82f : 0f, dt * 120f);
                _borderArm.localRotation = Quaternion.Euler(a, 0f, 0f);
            }

            if (_beaconRoot != null && _beaconRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 3.8f) * 1.1f;
                var shaft = _beaconRoot.Find("BeaconShaft");
                var tip = _beaconRoot.Find("BeaconTip");
                if (shaft != null) shaft.localPosition = new Vector3(0f, 18.0f + bob, 0f);
                if (tip != null) tip.localPosition = new Vector3(0f, 15.0f + bob, 0f);
                if (_beaconRing != null)
                {
                    float s = 15.5f + Mathf.Sin(t * 3.2f) * 2.0f;
                    _beaconRing.localScale = new Vector3(s, s, 1f);
                }
            }
        }

        static Mesh CreateFacetedPeakMesh(int sides)
        {
            var mesh = new Mesh { name = "LowPolyPeak" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 apex = new Vector3(0f, 1.0f, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                float r0 = (i % 2 == 0) ? 1.05f : 0.82f;
                float r1 = ((i + 1) % 2 == 0) ? 1.05f : 0.82f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r0, 0f, Mathf.Sin(a0) * r0);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r1, 0f, Mathf.Sin(a1) * r1);
                int idx = verts.Count;
                verts.Add(apex);
                verts.Add(p1);
                verts.Add(p0);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        void PopulateFieldScenery(Transform root, Vector3 center, int cols, int rows)
        {
            var rowSoil = MakeStd(new Color(0.46f, 0.56f, 0.30f), 0.08f);
            var houseWall = MakeStd(new Color(0.93f, 0.89f, 0.80f), 0.18f);
            var roofA = MakeStd(new Color(0.76f, 0.34f, 0.18f), 0.24f);
            var roofB = MakeStd(new Color(0.14f, 0.48f, 0.36f), 0.24f);
            var winMat = MakeStd(new Color(0.28f, 0.52f, 0.68f), 0.6f);

            // Crop strips across the block
            for (int r = 0; r < rows; r++)
            {
                float zOff = (r - (rows - 1) * 0.5f) * 16f;
                Box(root, $"CropRow_{center.x}_{r}", center + new Vector3(0f, 0.12f, zOff), new Vector3(cols * 14f, 0.24f, 5.2f), rowSoil, false);
            }
            // Small village cottages + orchard trees inside the fenced farm block
            if (cols >= 2)
            {
                Vector3 hp = center + new Vector3(-cols * 4.5f, 0f, -14f);
                Box(root, $"Cottage_{center.x}", hp + Vector3.up * 2.1f, new Vector3(7.5f, 4.2f, 6.2f), houseWall, false);
                Box(root, $"CottageRoof_{center.x}", hp + Vector3.up * 4.6f, new Vector3(8.5f, 0.9f, 7.2f), cols == 4 ? roofA : roofB, false);
                Box(root, $"CottageWin_{center.x}", hp + new Vector3(0f, 2.2f, 3.15f), new Vector3(3.2f, 1.3f, 0.12f), winMat, false);
            }
            for (int i = 0; i < Mathf.Min(4, cols); i++)
            {
                float xOff = (i - (Mathf.Min(4, cols) - 1) * 0.5f) * 14f;
                BuildDurianTree(root, center + new Vector3(xOff, 0f, 16f), 0.72f);
            }
        }

        void OnDestroy()
        {
            foreach (var m in _matPool) if (m != null) Destroy(m);
            _matPool.Clear();
        }
    }

    public sealed class PortTripRegionTrigger : MonoBehaviour
    {
        public MapLandmark Landmark;
        public System.Action<MapLandmark> OnTruckEntered;
        public System.Action<MapLandmark> OnTruckExited;

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<PortTripTruckController>() != null)
                OnTruckEntered?.Invoke(Landmark);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<PortTripTruckController>() != null)
                OnTruckExited?.Invoke(Landmark);
        }
    }
}

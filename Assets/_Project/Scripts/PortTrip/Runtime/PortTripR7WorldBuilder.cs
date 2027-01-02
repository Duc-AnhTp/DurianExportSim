using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// 7-Hub 3D international export regional world (500m x 340m, river + 3 bridges).
    /// Distinct architecture, supported 3D ZH/EN signboards, layered low-poly hills,
    /// road continuations beyond gates, animated gantry cranes, cargo ship, barrier arms,
    /// Red/Green customs lights, Reefer cold-vapor mist, workers & ambient outer-loop trucks.
    /// ALL animations use Time.deltaTime so they freeze 100% accurately when Time.timeScale == 0.
    /// </summary>
    public sealed class PortTripR7WorldBuilder : MonoBehaviour
    {
        public Material StandardMaterialTemplate;
        public Material TransparentMaterialTemplate;
        public GameObject ReeferCraneObjPrefab;

        public PortTripR7RoadGraph Graph { get; } = new PortTripR7RoadGraph();
        public PortTripR7HarborTown Town { get; } = new PortTripR7HarborTown();
        public Vector3 TruckSpawnPos { get; private set; }
        public Quaternion TruckSpawnRot { get; private set; }
        public Vector3[] RoadRecoveryPoints { get; private set; }

        public System.Action<R7HubId> OnHubEntered;
        public System.Action<R7HubId> OnHubExited;

        // QA inspection metrics
        public float AnimTime { get; private set; }
        public int TotalBuildingCount { get; private set; }
        public int TotalSolidBuildingColliders { get; private set; }
        public Vector3 PrimaryCraneTrolleyPos => _primaryTrolley != null ? _primaryTrolley.position : Vector3.zero;
        public Vector3 AmbientTruck0Pos => Town.FirstVehiclePos;

        struct CraneRig
        {
            public Transform Trolley, CableL, CableR, Spreader, Payload;
            public float Phase;
        }

        struct WorkerRig
        {
            public Transform RightArm;
            public R7HubId Hub;
        }

        struct ColdMistPuff
        {
            public Transform Tf;
            public Vector3 Origin;
            public float Phase;
        }

        struct AmbientTruck
        {
            public Transform Tf;
            public float Dist;
            public float Speed;
            public bool Clockwise;
        }

        struct ForkliftRig
        {
            public Transform Tf;
            public Vector3 Origin;
            public Vector3 Axis;
            public float Amplitude;
            public float Speed;
            public float Phase;
        }

        Material _stdBase, _transBase, _waterMat, _riverMat;
        Material _chevGold, _chevTeal, _chevGreen;
        Material _custLightGreen, _custLightRed, _borderLightGreen, _borderLightRed;
        Renderer _custLampR, _custLampG, _borderLampR, _borderLampG;
        Transform _cargoShip, _tugBoat, _primaryTrolley, _packArm, _custArm, _borderArm;
        Transform _beaconRoot, _beaconRing;
        bool _packOpen, _custOpen, _borderOpen, _custRedMode, _delivered;
        R7HubId _activeTarget = R7HubId.Bank;

        readonly List<CraneRig> _cranes = new List<CraneRig>();
        readonly List<WorkerRig> _workers = new List<WorkerRig>();
        readonly List<ForkliftRig> _forklifts = new List<ForkliftRig>();
        readonly List<ColdMistPuff> _mistPuffs = new List<ColdMistPuff>();
        readonly List<AmbientTruck> _ambientTrucks = new List<AmbientTruck>();
        readonly List<GameObject> _chevPool = new List<GameObject>();
        readonly Dictionary<string, TextMeshPro> _signs = new Dictionary<string, TextMeshPro>();
        readonly List<Material> _mats = new List<Material>();

        Vector3[] _outerLoop;
        float _outerLoopLen;

        public void BuildWorld(TMP_FontAsset uiFont)
        {
            var sp = PortTripR7RoadGraph.GetDefaultSpawnPose();
            TruckSpawnPos = new Vector3(sp.x, 0f, sp.z);
            TruckSpawnRot = Quaternion.Euler(0f, sp.yawDeg, 0f);
            TotalSolidBuildingColliders = 0;

            _stdBase = StandardMaterialTemplate != null ? StandardMaterialTemplate : new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
            _transBase = TransparentMaterialTemplate != null ? TransparentMaterialTemplate : new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default"));

            SetupLighting();
            Town.InitMaterials(MakeStd, MakeEmissive);

            var root = new GameObject("RegionWorld_r7").transform;
            root.SetParent(transform, false);

            var sidewalkMat = MakeStd(Color.white, 0.12f, 0f, PortTripTextures.CreateSidewalkTex(), new Vector2(8f, 2f));
            var curbMat = MakeStd(new Color(0.68f, 0.66f, 0.60f), 0.14f);
            var paintMat = MakeStd(new Color(0.96f, 0.96f, 0.93f), 0.10f);
            var poleMat = MakeStd(new Color(0.28f, 0.31f, 0.36f), 0.42f, 0.35f);
            var housingMat = MakeStd(new Color(0.16f, 0.18f, 0.22f), 0.30f, 0.15f);
            var woodMat = MakeStd(new Color(0.56f, 0.38f, 0.22f), 0.16f);
            var creamMat = MakeStd(new Color(0.95f, 0.93f, 0.87f), 0.18f);
            var durianMat = MakeStd(new Color(0.94f, 0.78f, 0.14f), 0.26f);
            var crateMat = MakeStd(Color.white, 0.20f, 0f, PortTripTextures.CreateCrateTex());
            var skinMat = MakeStd(new Color(0.92f, 0.76f, 0.60f));
            var awnEmerald = MakeStd(Color.white, 0.20f, 0f, PortTripTextures.CreateAwningTex(new Color(0.08f, 0.56f, 0.40f), new Color(0.96f, 0.94f, 0.86f)), new Vector2(2f, 1f));
            var awnAmber = MakeStd(Color.white, 0.20f, 0f, PortTripTextures.CreateAwningTex(new Color(0.94f, 0.68f, 0.12f), new Color(0.98f, 0.95f, 0.86f)), new Vector2(2f, 1f));
            var awnCoral = MakeStd(Color.white, 0.20f, 0f, PortTripTextures.CreateAwningTex(new Color(0.86f, 0.34f, 0.20f), new Color(0.98f, 0.94f, 0.88f)), new Vector2(2f, 1f));

            BuildGroundWaterAndHills(root);
            BuildRiverAndBridges(root);
            BuildRoads(root);
            Town.BuildSidewalksAndCrossings(root, sidewalkMat, curbMat, paintMat);
            Town.BuildTrafficSignals(root, poleMat, housingMat);
            BuildHQ(root, uiFont);
            BuildColdChainBankHub(root, uiFont);
            BuildAgroZoneA(root, uiFont);
            BuildAgroZoneB(root, uiFont);
            BuildPackingQcHub(root, uiFont);
            BuildCustomsCoHall(root, uiFont);
            BuildSeaportA(root, uiFont);
            BuildLandPortB(root, uiFont);
            Town.BuildDurianMarketStreet(
                root, woodMat, creamMat, durianMat, crateMat, poleMat,
                awnEmerald, awnAmber, awnCoral, paintMat, skinMat,
                MakeStd, (p, pos, rot, col) => BuildMiniTruck(p, pos, rot, col, solidParked: true),
                CreateSupportedSign, uiFont);
            BuildTreesAndJunctionSigns(root, uiFont);
            BuildRichPortDecor(root);
            BuildCityAndIndustrialDistricts(root);
            Town.BuildSmartAmbientTraffic(root, (p, pos, rot, col) => BuildMiniTruck(p, pos, rot, col, solidParked: false));
            BuildHubTriggers(root);
            BuildBeacon(root);
            BuildGpsChevrons(root);
            BuildRecoveryPoints();

            SetActiveTarget(R7HubId.Bank);
            SetCustomsSignal(isRed: true, gateOpen: false);
            SetBorderOpen(false);
            RefreshSignLabels();
        }

        void SetupLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.87f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.89f, 0.85f, 0.74f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.45f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.90f, 0.96f);
            RenderSettings.fogStartDistance = 190f;
            RenderSettings.fogEndDistance = 520f;

            var sun = FindObjectOfType<Light>();
            if (sun == null) sun = new GameObject("SunLight", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.84f);
            sun.intensity = 1.08f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.56f;
            sun.transform.rotation = Quaternion.Euler(44f, -38f, 0f);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.78f, 0.90f, 0.96f);
                cam.farClipPlane = 950f;
                cam.nearClipPlane = 0.6f;
                cam.fieldOfView = 45f;
            }
        }

        Material MakeStd(Color c, float gloss = 0.22f, float metallic = 0.02f, Texture2D tex = null, Vector2? tiling = null)
        {
            var m = new Material(_stdBase) { color = c };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (tiling.HasValue) m.mainTextureScale = tiling.Value;
            }
            _mats.Add(m);
            return m;
        }

        Material MakeEmissive(Color c, float intensity = 0.55f)
        {
            var m = MakeStd(c, 0.45f, 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            return m;
        }

        Material MakeTrans(Texture2D tex, Color tint)
        {
            var m = new Material(_transBase) { mainTexture = tex, color = tint };
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
            _mats.Add(m);
            return m;
        }

        static GameObject Box(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool col = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            if (!col) { var c = go.GetComponent<Collider>(); if (c != null) Destroy(c); }
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = sc;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = col || sc.y > 0.35f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 sc, Material m, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = n;
            var c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = sc;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Sphere(Transform p, string n, Vector3 pos, Vector3 sc, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = n;
            var c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = sc;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        void BuildGroundWaterAndHills(Transform root)
        {
            var waterTex = PortTripTextures.CreateWaterTex();
            _waterMat = MakeStd(Color.white, 0.62f, 0.04f, waterTex, new Vector2(64f, 64f));
            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "NorthernOcean";
            Destroy(ocean.GetComponent<Collider>());
            ocean.transform.SetParent(root, false);
            ocean.transform.localPosition = new Vector3(0f, -2.2f, 145f);
            ocean.transform.localScale = new Vector3(260f, 1f, 260f);
            ocean.GetComponent<Renderer>().sharedMaterial = _waterMat;
            ocean.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var southGround = MakeStd(new Color(0.45f, 0.58f, 0.35f), 0.06f);
            var northQuay = MakeStd(Color.white, 0.14f, 0f, PortTripTextures.CreateConcreteTex(), new Vector2(40f, 14f));
            var curb = MakeStd(Color.white, 0.2f, 0f, PortTripTextures.CreateStripeBannerTex(new Color(0.94f, 0.72f, 0.14f), new Color(0.24f, 0.26f, 0.28f)), new Vector2(36f, 1f));

            // South landmass (z: -170 .. +11)
            Box(root, "LandSouth", new Vector3(0f, -1.0f, -79.5f), new Vector3(500f, 2.0f, 181f), southGround, true);
            // North landmass (z: +33 .. +132)
            Box(root, "LandNorth", new Vector3(0f, -1.0f, 82.5f), new Vector3(500f, 2.0f, 99f), northQuay, true);
            // Scenic NE hill land behind Land Port B
            Box(root, "LandHillsNE", new Vector3(205f, -1.0f, 152f), new Vector3(160f, 2.0f, 52f), MakeStd(new Color(0.42f, 0.56f, 0.36f), 0.08f), true);

            // Outer guard walls matching PortTripR7RoadGraph bounds [-250..250, -170..170]
            // Single continuous North sea wall (v8: closes former gap x=123..160 at z=131 with NO duplicate segment!)
            Box(root, "Wall_S", new Vector3(0f, 0.8f, -162f), new Vector3(490f, 1.6f, 1.8f), curb, true);
            Box(root, "Wall_W", new Vector3(-242f, 0.8f, -15f), new Vector3(1.8f, 1.6f, 296f), curb, true);
            Box(root, "Wall_E", new Vector3(242f, 0.8f, -15f), new Vector3(1.8f, 1.6f, 296f), curb, true);
            Box(root, "Wall_N", new Vector3(0f, 0.8f, 131f), new Vector3(486f, 1.6f, 1.6f), curb, true);

            // Layered low-poly hills framing every horizon (no empty grass voids!)
            var rockDark = MakeStd(new Color(0.40f, 0.48f, 0.44f), 0.08f);
            var rockLight = MakeStd(new Color(0.52f, 0.57f, 0.52f), 0.08f);
            var capGreen = MakeStd(new Color(0.24f, 0.50f, 0.28f), 0.10f);
            var peakMesh = CreatePeakMesh(7);
            var peaks = new[]
            {
                (new Vector3(222f, 0f, 166f), 34f, 48f),
                (new Vector3(182f, 0f, 172f), 38f, 58f),
                (new Vector3(142f, 0f, 168f), 30f, 42f),
                (new Vector3(256f, 0f, 108f), 34f, 44f),
                (new Vector3(258f, 0f, 38f), 30f, 36f),
                (new Vector3(256f, 0f, -45f), 34f, 34f),
                (new Vector3(248f, 0f, -125f), 34f, 30f),
                (new Vector3(-258f, 0f, -110f), 32f, 30f),
                (new Vector3(-256f, 0f, -20f), 28f, 26f),
                (new Vector3(-130f, 0f, -172f), 42f, 28f),
                (new Vector3(0f, 0f, -178f), 46f, 32f),
                (new Vector3(120f, 0f, -174f), 42f, 26f),
            };
            for (int i = 0; i < peaks.Length; i++)
            {
                var (pos, rad, h) = peaks[i];
                var mGo = new GameObject($"HillPeak_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                mGo.transform.SetParent(root, false);
                mGo.transform.localPosition = pos;
                mGo.transform.localRotation = Quaternion.Euler(0f, i * 33f, 0f);
                mGo.transform.localScale = new Vector3(rad, h, rad * 0.9f);
                mGo.GetComponent<MeshFilter>().sharedMesh = peakMesh;
                mGo.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? rockDark : rockLight;

                var cGo = new GameObject($"HillCap_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                cGo.transform.SetParent(root, false);
                cGo.transform.localPosition = pos + Vector3.up * (h * 0.44f);
                cGo.transform.localRotation = Quaternion.Euler(0f, i * 33f + 16f, 0f);
                cGo.transform.localScale = new Vector3(rad * 0.60f, h * 0.56f, rad * 0.56f);
                cGo.GetComponent<MeshFilter>().sharedMesh = peakMesh;
                cGo.GetComponent<MeshRenderer>().sharedMaterial = capGreen;
            }

            // Road continuation BEYOND Land Port B into cross-border mountain tunnel
            var roadMat = MakeStd(Color.white, 0.12f, 0f, PortTripTextures.CreateAsphaltTex(), new Vector2(4f, 2f));
            Box(root, "BorderRoadExt", new Vector3(220f, 0.02f, 115f), new Vector3(60f, 0.04f, PortTripR7RoadGraph.RoadWidth), roadMat);
            var tunnelDark = MakeStd(new Color(0.06f, 0.07f, 0.08f), 0.02f);
            var concrete = MakeStd(new Color(0.68f, 0.68f, 0.64f), 0.16f);
            Box(root, "TunnelL", new Vector3(244f, 4.4f, 107.2f), new Vector3(3.4f, 8.8f, 2.4f), concrete, true);
            Box(root, "TunnelR", new Vector3(244f, 4.4f, 122.8f), new Vector3(3.4f, 8.8f, 2.4f), concrete, true);
            Box(root, "TunnelTop", new Vector3(244f, 9.2f, 115f), new Vector3(3.8f, 2.4f, 18.2f), concrete);
            Box(root, "TunnelHole", new Vector3(245.5f, 4.1f, 115f), new Vector3(1.6f, 8.2f, 13.8f), tunnelDark);

            // Road continuation West BEYOND Seaport A along the quay
            Box(root, "PortRoadExt", new Vector3(-214f, 0.02f, 115f), new Vector3(48f, 0.04f, PortTripR7RoadGraph.RoadWidth), roadMat);

            // Lush farm & warehouse blocks inside inner rings
            PopulateFarmBlock(root, new Vector3(-47.5f, 0f, -55f), 4, 3);
            PopulateFarmBlock(root, new Vector3(52.5f, 0f, -55f), 4, 3);
            PopulateFarmBlock(root, new Vector3(-137.5f, 0f, -55f), 3, 2);
            PopulateFarmBlock(root, new Vector3(140f, 0f, -55f), 2, 2);
            // North bank logistics yards between bridges (z = 85)
            PopulateLogisticsYard(root, new Vector3(-47.5f, 0f, 85f));
            PopulateLogisticsYard(root, new Vector3(52.5f, 0f, 85f));
        }

        void BuildRiverAndBridges(Transform root)
        {
            _riverMat = MakeStd(Color.white, 0.70f, 0.05f, PortTripTextures.CreateWaterTex(), new Vector2(32f, 4f));
            Box(root, "River", new Vector3(0f, -1.6f, PortTripR7RoadGraph.RiverCenterZ), new Vector3(500f, 0.4f, PortTripR7RoadGraph.RiverWidth), _riverMat);

            var bank = MakeStd(new Color(0.68f, 0.62f, 0.50f), 0.14f);
            var yellow = MakeStd(new Color(0.95f, 0.74f, 0.14f), 0.35f, 0.15f);
            var steel = MakeStd(new Color(0.90f, 0.92f, 0.94f), 0.4f, 0.25f);

            (float x0, float x1)[] spans = { (-244f, -103f), (-87f, -8f), (8f, 97f), (113f, 244f) };
            foreach (float zb in new[] { 10.6f, 33.4f })
            for (int i = 0; i < spans.Length; i++)
            {
                float len = spans[i].x1 - spans[i].x0;
                float cx = (spans[i].x0 + spans[i].x1) * 0.5f;
                Box(root, $"Bank_{zb}_{i}", new Vector3(cx, 0.65f, zb), new Vector3(len, 1.3f, 1.4f), bank, true);
                Box(root, $"BankRail_{zb}_{i}", new Vector3(cx, 1.45f, zb), new Vector3(len, 0.2f, 0.35f), yellow);
            }

            float[] bxs = { -95f, 0f, 105f };
            for (int i = 0; i < bxs.Length; i++)
            {
                float bx = bxs[i];
                var b = new GameObject($"Bridge_{i}").transform;
                b.SetParent(root, false);
                Box(b, "Deck", new Vector3(bx, -0.5f, 22f), new Vector3(15.2f, 1.0f, 24.4f), bank, true);
                Box(b, "ParW", new Vector3(bx - 7.8f, 0.8f, 22f), new Vector3(0.8f, 1.6f, 24.4f), bank, true);
                Box(b, "ParE", new Vector3(bx + 7.8f, 0.8f, 22f), new Vector3(0.8f, 1.6f, 24.4f), bank, true);
                Box(b, "RailW", new Vector3(bx - 7.8f, 1.75f, 22f), new Vector3(0.32f, 0.25f, 24.6f), yellow);
                Box(b, "RailE", new Vector3(bx + 7.8f, 1.75f, 22f), new Vector3(0.32f, 0.25f, 24.6f), yellow);

                if (i == 1)
                {
                    Box(b, "PylonW", new Vector3(bx - 8.2f, 9.0f, 22f), new Vector3(1.2f, 18.0f, 1.4f), steel, true);
                    Box(b, "PylonE", new Vector3(bx + 8.2f, 9.0f, 22f), new Vector3(1.2f, 18.0f, 1.4f), steel, true);
                    Box(b, "PylonTop", new Vector3(bx, 16.5f, 22f), new Vector3(17.8f, 1.2f, 1.2f), steel);
                    foreach (float sx in new[] { -7.9f, 7.9f })
                    foreach (float dz in new[] { -1f, 1f })
                    {
                        Vector3 top = new Vector3(bx + sx, 16.5f, 22f);
                        Vector3 bot = new Vector3(bx + sx, 1.5f, 22f + dz * 11.2f);
                        Vector3 diff = bot - top;
                        Box(b, $"Stay_{sx}_{dz}", (top + bot) * 0.5f, new Vector3(0.18f, 0.18f, diff.magnitude), steel, false, Quaternion.LookRotation(diff));
                    }
                }
            }
        }

        void BuildRoads(Transform root)
        {
            var roadMat = MakeStd(Color.white, 0.12f, 0f, PortTripTextures.CreateAsphaltTex(), new Vector2(8f, 2f));
            var dash = MakeStd(new Color(0.96f, 0.94f, 0.85f), 0.15f);
            float w = PortTripR7RoadGraph.RoadWidth;

            foreach (var e in Graph.Edges)
            {
                var a = Graph.Nodes[e.A];
                var b = Graph.Nodes[e.B];
                float dx = b.X - a.X, dz = b.Z - a.Z;
                bool horiz = Mathf.Abs(dx) > Mathf.Abs(dz);
                float cx = (a.X + b.X) * 0.5f, cz = (a.Z + b.Z) * 0.5f;
                float len = Mathf.Sqrt(dx * dx + dz * dz) + w;

                if (horiz)
                {
                    Box(root, $"Road_{a.Id}_{b.Id}", new Vector3(cx, 0.02f, cz), new Vector3(len, 0.04f, w), roadMat);
                    Box(root, $"EdgeN_{a.Id}_{b.Id}", new Vector3(cx, 0.045f, cz + w * 0.44f), new Vector3(len - 2f, 0.02f, 0.28f), dash);
                    Box(root, $"EdgeS_{a.Id}_{b.Id}", new Vector3(cx, 0.045f, cz - w * 0.44f), new Vector3(len - 2f, 0.02f, 0.28f), dash);
                    for (float x = Mathf.Min(a.X, b.X) + 8f; x < Mathf.Max(a.X, b.X) - 6f; x += 10f)
                        Box(root, $"DashH", new Vector3(x, 0.048f, cz), new Vector3(3.8f, 0.02f, 0.26f), dash);
                }
                else
                {
                    Box(root, $"Road_{a.Id}_{b.Id}", new Vector3(cx, 0.02f, cz), new Vector3(w, 0.04f, len), roadMat);
                    Box(root, $"EdgeE_{a.Id}_{b.Id}", new Vector3(cx + w * 0.44f, 0.045f, cz), new Vector3(0.28f, 0.02f, len - 2f), dash);
                    Box(root, $"EdgeW_{a.Id}_{b.Id}", new Vector3(cx - w * 0.44f, 0.045f, cz), new Vector3(0.28f, 0.02f, len - 2f), dash);
                    for (float z = Mathf.Min(a.Z, b.Z) + 8f; z < Mathf.Max(a.Z, b.Z) - 6f; z += 10f)
                        Box(root, $"DashV", new Vector3(cx, 0.048f, z), new Vector3(0.26f, 0.02f, 3.8f), dash);
                }
            }

            // Broad paved apron on the open customs approach for slow articulated U-turns.
            Box(root, "AutoDriveUTurnApron", new Vector3(0f, 0.045f, 80f), new Vector3(30f, 0.04f, 30f), roadMat);
        }

        void BuildHQ(Transform root, TMP_FontAsset uiFont)
        {
            var wall = MakeStd(new Color(0.95f, 0.93f, 0.87f), 0.22f);
            var blue = MakeStd(new Color(0.10f, 0.42f, 0.68f), 0.35f);
            var darkGlass = MakeStd(new Color(0.20f, 0.44f, 0.66f), 0.88f, 0.25f);
            var glass = MakeStd(new Color(0.55f, 0.82f, 0.96f), 0.85f, 0.18f);
            var gold = MakeStd(new Color(0.95f, 0.74f, 0.14f), 0.3f);
            var stone = MakeStd(Color.white, 0.12f, 0f, PortTripTextures.CreateSidewalkTex(), new Vector2(10f, 5f));

            // Plaza & setback podium behind separated south-side departure bay
            Box(root, "HQ_Plaza", new Vector3(0f, 0.03f, -126f), new Vector3(76f, 0.06f, 32f), stone);
            Box(root, "HQ_Podium", new Vector3(0f, 3.2f, -129f), new Vector3(36f, 6.4f, 14f), wall, true);
            Box(root, "HQ_LobbyGlass", new Vector3(0f, 2.7f, -121.9f), new Vector3(24f, 4.8f, 0.25f), glass);
            Box(root, "HQ_Canopy", new Vector3(0f, 5.6f, -119.5f), new Vector3(22f, 0.55f, 5.2f), gold);

            // Glass mid-rise landmark tower set back behind the podium
            Box(root, "HQ_Tower", new Vector3(0f, 15.0f, -133f), new Vector3(22f, 19f, 11f), darkGlass, true);
            for (int fy = 8; fy <= 22; fy += 4)
                Box(root, $"HQ_Band_{fy}", new Vector3(0f, fy, -133f), new Vector3(22.6f, 0.55f, 11.6f), wall);
            Box(root, "HQ_Roof", new Vector3(0f, 25.0f, -133f), new Vector3(24f, 1.2f, 12.6f), blue);
            Box(root, "HQ_Spire", new Vector3(0f, 30.2f, -133f), new Vector3(0.9f, 9.5f, 0.9f), gold);

            // Flanking glass financial tower (west wing) set back
            Box(root, "HQ_WestTower", new Vector3(-25f, 11.0f, -134f), new Vector3(13f, 22f, 10f), darkGlass, true);
            Box(root, "HQ_WestCap", new Vector3(-25f, 22.4f, -134f), new Vector3(14f, 1.0f, 11f), blue);
            // Plaza planter fountain in front of lobby (clear of bay!)
            Box(root, "HQ_PlanterRim", new Vector3(15f, 0.35f, -120f), new Vector3(5.6f, 0.7f, 3.6f), wall, true);
            Box(root, "HQ_PlanterWater", new Vector3(15f, 0.62f, -120f), new Vector3(4.6f, 0.2f, 2.6f), glass);

            // Separated HQ departure bay along South curb (clear of HQ intersection!)
            var hqBay = PortTripR7RoadGraph.GetHubBay(R7HubId.HQ);
            Box(root, "HQ_Pad", new Vector3(hqBay.CenterX, 0.06f, hqBay.CenterZ), new Vector3(hqBay.SizeX, 0.02f, hqBay.SizeZ), MakeEmissive(new Color(0.18f, 0.62f, 0.90f), 0.24f));

            CreateSupportedSign(root, "hub_s_hq", new Vector3(0f, 28.5f, -130f), new Vector3(0f, 24.8f, -130f), uiFont, Color.white, 7.6f, new Color(0.08f, 0.34f, 0.56f));
        }

        void BuildColdChainBankHub(Transform root, TMP_FontAsset uiFont)
        {
            var violet = MakeStd(new Color(0.36f, 0.26f, 0.70f), 0.32f);
            var frost = MakeStd(new Color(0.84f, 0.94f, 0.99f), 0.35f, 0.1f);
            var glass = MakeStd(new Color(0.34f, 0.68f, 0.92f), 0.88f, 0.22f);
            var pad = MakeEmissive(new Color(0.48f, 0.36f, 0.86f), 0.26f);

            // Separated pull-in bay along South side of South Highway (clear of intersection & signals!)
            var bay = PortTripR7RoadGraph.GetHubBay(R7HubId.Bank);
            Box(root, "Bank_Pad", new Vector3(bay.CenterX, 0.055f, bay.CenterZ), new Vector3(bay.SizeX, 0.02f, bay.SizeZ), pad);
            Box(root, "Bank_Plaza", new Vector3(-95f, 0.03f, -126f), new Vector3(54f, 0.06f, 26f), MakeStd(Color.white, 0.12f, 0f, PortTripTextures.CreateSidewalkTex(), new Vector2(8f, 4f)));
            // Trade Bank Glass Tower set back behind lobby podium
            Box(root, "Bank_Podium", new Vector3(-106f, 2.8f, -125f), new Vector3(20f, 5.6f, 12f), frost, true);
            Box(root, "Bank_Building", new Vector3(-106f, 10.2f, -128f), new Vector3(15f, 14f, 10f), glass, true);
            Box(root, "Bank_Crown", new Vector3(-106f, 17.6f, -128f), new Vector3(16.6f, 1.3f, 11.4f), violet);
            Box(root, "Bank_Glass", new Vector3(-106f, 2.7f, -118.9f), new Vector3(14f, 4.4f, 0.25f), glass);
            // Adjacent Cold-Chain Storage Warehouse with animated frost mist puffs!
            Box(root, "Cold_Store", new Vector3(-84f, 4.2f, -125f), new Vector3(18f, 8.4f, 12f), frost, true);
            Box(root, "Cold_Roof", new Vector3(-84f, 8.8f, -125f), new Vector3(19f, 1.0f, 13f), MakeStd(new Color(0.18f, 0.62f, 0.84f), 0.35f));
            Box(root, "Cold_Door", new Vector3(-84f, 2.2f, -118.9f), new Vector3(5.6f, 4.4f, 0.3f), MakeStd(new Color(0.22f, 0.34f, 0.46f)));

            // Animated cold-vapor mist puffs drifting gently out of cold-storage vents
            var mistMat = MakeStd(new Color(0.92f, 0.98f, 1.0f, 0.72f), 0.1f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 origin = new Vector3(-86.5f + (i % 3) * 2.5f, 1.2f, -117.5f);
                var puff = Sphere(root, $"ColdMist_{i}", origin, Vector3.one * 1.4f, mistMat);
                _mistPuffs.Add(new ColdMistPuff { Tf = puff.transform, Origin = origin, Phase = i * 1.05f });
            }

            BuildWorker(root, new Vector3(-95f, 0f, -116.5f), Quaternion.Euler(0f, 0f, 0f), new Color(0.38f, 0.62f, 0.98f), R7HubId.Bank);
            CreateSupportedSign(root, "hub_s_bank", new Vector3(-95f, 21.0f, -124f), new Vector3(-95f, 8.6f, -124f), uiFont, Color.white, 7.2f, new Color(0.32f, 0.22f, 0.62f));
        }

        void BuildAgroZoneA(Transform root, TMP_FontAsset uiFont)
        {
            var wood = MakeStd(new Color(0.56f, 0.38f, 0.22f), 0.15f);
            var roof = MakeStd(new Color(0.76f, 0.42f, 0.16f), 0.22f);
            var gold = MakeStd(new Color(0.95f, 0.74f, 0.16f), 0.26f);
            var crate = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());

            var bay = PortTripR7RoadGraph.GetHubBay(R7HubId.AgroA);
            Box(root, "AgroA_Pad", new Vector3(bay.CenterX, 0.055f, bay.CenterZ), new Vector3(bay.SizeX, 0.02f, bay.SizeZ), MakeEmissive(new Color(0.95f, 0.74f, 0.16f), 0.26f));
            // Orchard Gateway Arch framing entrance to Agro-Zone A (widened for 20ft articulated rig)
            Box(root, "AgroA_GateN", new Vector3(-186.5f, 4.0f, -24.5f), new Vector3(1.1f, 8.0f, 1.1f), wood, true);
            Box(root, "AgroA_GateS", new Vector3(-186.5f, 4.0f, -45.5f), new Vector3(1.1f, 8.0f, 1.1f), wood, true);
            Box(root, "AgroA_GateTop", new Vector3(-186.5f, 8.2f, -35f), new Vector3(1.6f, 1.4f, 22.6f), gold);

            Box(root, "AgroA_Shed", new Vector3(-203f, 3.2f, -35f), new Vector3(10f, 6.4f, 15f), wood, true);
            Box(root, "AgroA_Roof", new Vector3(-203f, 6.8f, -35f), new Vector3(11.6f, 1.0f, 16.6f), roof);
            Box(root, "AgroA_Awning", new Vector3(-196.5f, 4.2f, -35f), new Vector3(4.5f, 0.4f, 12f), gold);
            for (int i = 0; i < 4; i++)
                Box(root, $"AgroA_Crate_{i}", new Vector3(-196.5f, 0.7f, -41f + i * 2.5f), new Vector3(1.8f, 1.4f, 1.8f), crate, true);

            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 6; c++)
            {
                Vector3 tp = new Vector3(-232f + r * 12f, 0f, -72f + c * 15f);
                if (Mathf.Abs(tp.z + 35f) < 12f && tp.x > -214f) continue;
                BuildDurianTree(root, tp, 1.0f);
            }

            BuildWorker(root, new Vector3(-196f, 0f, -29.5f), Quaternion.Euler(0f, 90f, 0f), new Color(0.98f, 0.44f, 0.12f), R7HubId.AgroA);
            CreateSupportedSign(root, "hub_s_agro_a", new Vector3(-186.5f, 11.4f, -35f), new Vector3(-186.5f, 8.8f, -35f), uiFont, Color.white, 7.2f, new Color(0.58f, 0.36f, 0.06f));
        }

        void BuildAgroZoneB(Transform root, TMP_FontAsset uiFont)
        {
            var wall = MakeStd(new Color(0.86f, 0.80f, 0.66f), 0.18f);
            var roof = MakeStd(new Color(0.62f, 0.24f, 0.16f), 0.24f);
            var orange = MakeStd(new Color(0.90f, 0.46f, 0.14f), 0.24f);
            var crate = MakeStd(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());

            var bay = PortTripR7RoadGraph.GetHubBay(R7HubId.AgroB);
            Box(root, "AgroB_Pad", new Vector3(bay.CenterX, 0.055f, bay.CenterZ), new Vector3(bay.SizeX, 0.02f, bay.SizeZ), MakeEmissive(new Color(0.90f, 0.48f, 0.14f), 0.26f));
            // Orchard Gateway Arch framing entrance to Agro-Zone B (widened for 20ft articulated rig)
            Box(root, "AgroB_GateN", new Vector3(181.5f, 4.0f, -10.5f), new Vector3(1.1f, 8.0f, 1.1f), roof, true);
            Box(root, "AgroB_GateS", new Vector3(181.5f, 4.0f, -31.5f), new Vector3(1.1f, 8.0f, 1.1f), roof, true);
            Box(root, "AgroB_GateTop", new Vector3(181.5f, 8.2f, -21f), new Vector3(1.6f, 1.4f, 22.6f), orange);

            Box(root, "AgroB_Terrace", new Vector3(212f, 1.4f, -35f), new Vector3(44f, 2.8f, 70f), MakeStd(new Color(0.32f, 0.52f, 0.30f)));
            Box(root, "AgroB_Barn", new Vector3(199f, 3.8f, -35f), new Vector3(10f, 7.6f, 16f), wall, true);
            Box(root, "AgroB_Roof", new Vector3(199f, 8.0f, -35f), new Vector3(11.6f, 1.0f, 17.6f), roof);
            Box(root, "AgroB_Awning", new Vector3(192.5f, 4.2f, -35f), new Vector3(4.5f, 0.4f, 12f), orange);
            for (int i = 0; i < 4; i++)
                Box(root, $"AgroB_Crate_{i}", new Vector3(207f, 0.7f, -41f + i * 2.5f), new Vector3(1.8f, 1.4f, 1.8f), crate, true);

            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 5; c++)
                BuildDurianTree(root, new Vector3(214f + r * 12f, 2.8f, -64f + c * 15f), 1.08f);

            BuildWorker(root, new Vector3(191.5f, 0f, -29.5f), Quaternion.Euler(0f, -90f, 0f), new Color(0.95f, 0.78f, 0.14f), R7HubId.AgroB);
            CreateSupportedSign(root, "hub_s_agro_b", new Vector3(181.5f, 11.4f, -35f), new Vector3(181.5f, 8.8f, -35f), uiFont, Color.white, 7.2f, new Color(0.56f, 0.22f, 0.08f));
        }

        void BuildPackingQcHub(Transform root, TMP_FontAsset uiFont)
        {
            var white = MakeStd(new Color(0.94f, 0.95f, 0.92f), 0.24f);
            var teal = MakeStd(new Color(0.08f, 0.54f, 0.48f), 0.32f);
            var red = MakeStd(new Color(0.86f, 0.24f, 0.20f), 0.3f);

            // Packing Hall shifted slightly south so the separated loading bay (-24.5, -20.5) sits cleanly in front of the docks!
            Box(root, "Pack_Hall", new Vector3(-32f, 4.2f, -30.0f), new Vector3(24f, 8.4f, 9.2f), white, true);
            Box(root, "Pack_Roof", new Vector3(-32f, 8.8f, -30.0f), new Vector3(25.6f, 1.1f, 10.6f), teal);
            // 4-corner open intersection canopy widened outside 14m lanes + 20ft rig swing!
            Box(root, "Pack_ColSW", new Vector3(-15.0f, 4.4f, -26.0f), new Vector3(1.1f, 8.8f, 1.1f), teal, true);
            Box(root, "Pack_ColSE", new Vector3(15.0f, 4.4f, -26.0f), new Vector3(1.1f, 8.8f, 1.1f), teal, true);
            Box(root, "Pack_ColNW", new Vector3(-15.0f, 4.4f, 6.0f), new Vector3(1.1f, 8.8f, 1.1f), teal, true);
            Box(root, "Pack_ColNE", new Vector3(15.0f, 4.4f, 6.0f), new Vector3(1.1f, 8.8f, 1.1f), teal, true);
            Box(root, "Pack_BeamS", new Vector3(0f, 8.8f, -26.0f), new Vector3(31.6f, 1.2f, 1.5f), teal);
            Box(root, "Pack_BeamN", new Vector3(0f, 8.8f, 6.0f), new Vector3(31.6f, 1.2f, 1.5f), teal);
            Box(root, "Pack_BeamW", new Vector3(-15.0f, 8.8f, -10f), new Vector3(1.5f, 1.2f, 33.6f), teal);
            Box(root, "Pack_BeamE", new Vector3(15.0f, 8.8f, -10f), new Vector3(1.5f, 1.2f, 33.6f), teal);

            var bay = PortTripR7RoadGraph.GetHubBay(R7HubId.Packing);
            Box(root, "Pack_Pad", new Vector3(bay.CenterX, 0.055f, bay.CenterZ), new Vector3(bay.SizeX, 0.02f, bay.SizeZ), MakeEmissive(new Color(0.14f, 0.78f, 0.70f), 0.26f));

            var arm = new GameObject("PackBarrierPivot").transform;
            arm.SetParent(root, false);
            arm.localPosition = new Vector3(-16.5f, 1.35f, -20.5f);
            _packArm = arm;
            Box(arm, "PackArm", new Vector3(0f, 0f, -3.5f), new Vector3(0.32f, 0.32f, 7.0f), red);

            BuildWorker(root, new Vector3(-24f, 0f, -25.8f), Quaternion.Euler(0f, 0f, 0f), new Color(0.76f, 0.92f, 0.18f), R7HubId.Packing);
            CreateSupportedSign(root, "hub_s_pack", new Vector3(-24.5f, 12.2f, -26f), new Vector3(-24.5f, 8.8f, -26f), uiFont, Color.white, 7.2f, new Color(0.06f, 0.42f, 0.38f));
        }

        void BuildCustomsCoHall(Transform root, TMP_FontAsset uiFont)
        {
            var slate = MakeStd(new Color(0.24f, 0.29f, 0.38f), 0.30f);
            var gold = MakeStd(new Color(0.95f, 0.74f, 0.14f), 0.36f);
            var cream = MakeStd(new Color(0.95f, 0.93f, 0.86f), 0.2f);
            var red = MakeStd(new Color(0.86f, 0.22f, 0.20f), 0.3f);

            _custLightRed = MakeEmissive(new Color(1.0f, 0.18f, 0.16f), 1.4f);
            _custLightGreen = MakeEmissive(new Color(0.16f, 0.95f, 0.42f), 1.4f);

            // Separated pull-in inspection bay in front of Customs Office (east of intersection!)
            var bay = PortTripR7RoadGraph.GetHubBay(R7HubId.Customs);
            Box(root, "Cust_Pad", new Vector3(bay.CenterX, 0.055f, bay.CenterZ), new Vector3(bay.SizeX, 0.02f, bay.SizeZ), MakeEmissive(new Color(0.42f, 0.50f, 0.72f), 0.26f));
            Box(root, "Cust_Office", new Vector3(24f, 4.0f, 80.5f), new Vector3(18f, 8f, 12f), cream, true);
            Box(root, "Cust_Roof", new Vector3(24f, 8.4f, 80.5f), new Vector3(19.4f, 1.0f, 13.4f), slate);
            Box(root, "Cust_Trim", new Vector3(24f, 9.1f, 80.5f), new Vector3(20f, 0.4f, 14f), gold);

            // 4-corner open intersection customs canopy outside all 14m road lanes + wide 20ft rig swing!
            Box(root, "Cust_ColSW", new Vector3(-20.0f, 4.4f, 35f), new Vector3(1.3f, 8.8f, 1.3f), slate, true);
            Box(root, "Cust_ColSE", new Vector3(20.0f, 4.4f, 35f), new Vector3(1.3f, 8.8f, 1.3f), slate, true);
            Box(root, "Cust_ColNW", new Vector3(-20.0f, 4.4f, 78f), new Vector3(1.3f, 8.8f, 1.3f), slate, true);
            Box(root, "Cust_ColNE", new Vector3(20.0f, 4.4f, 78f), new Vector3(1.3f, 8.8f, 1.3f), slate, true);
            Box(root, "Cust_BeamS", new Vector3(0f, 8.8f, 35f), new Vector3(42.6f, 1.3f, 1.8f), slate);
            Box(root, "Cust_BeamN", new Vector3(0f, 8.8f, 78f), new Vector3(42.6f, 1.3f, 1.8f), slate);
            Box(root, "Cust_BeamW", new Vector3(-20.0f, 8.8f, 56.5f), new Vector3(1.8f, 1.3f, 44.6f), slate);
            Box(root, "Cust_BeamE", new Vector3(20.0f, 8.8f, 56.5f), new Vector3(1.8f, 1.3f, 44.6f), slate);
            Box(root, "Cust_ArchBand", new Vector3(0f, 9.7f, 43.8f), new Vector3(24.4f, 0.45f, 2.2f), gold);

            // Red/Green inspection signal lamps on Customs office face
            Box(root, "Cust_LampBox", new Vector3(14.5f, 5.2f, 69.5f), new Vector3(1.8f, 3.2f, 0.8f), slate);
            _custLampR = Sphere(root, "Cust_RedLamp", new Vector3(14.5f, 6.0f, 69.0f), Vector3.one * 1.1f, _custLightRed).GetComponent<Renderer>();
            _custLampG = Sphere(root, "Cust_GreenLamp", new Vector3(14.5f, 4.4f, 69.0f), Vector3.one * 1.1f, MakeStd(new Color(0.15f, 0.25f, 0.18f))).GetComponent<Renderer>();

            var arm = new GameObject("CustBarrierPivot").transform;
            arm.SetParent(root, false);
            arm.localPosition = new Vector3(14.5f, 1.35f, 65.5f);
            _custArm = arm;
            Box(arm, "CustArm", new Vector3(0f, 0f, -3.5f), new Vector3(0.32f, 0.32f, 7.0f), red);

            BuildWorker(root, new Vector3(22.5f, 0f, 71.2f), Quaternion.Euler(0f, 180f, 0f), new Color(0.28f, 0.78f, 0.98f), R7HubId.Customs);
            CreateSupportedSign(root, "hub_s_customs", new Vector3(23f, 12.6f, 74f), new Vector3(23f, 9.2f, 74f), uiFont, Color.white, 7.4f, new Color(0.18f, 0.24f, 0.34f));
        }

        void BuildSeaportA(Transform root, TMP_FontAsset uiFont)
        {
            var yellow = MakeStd(new Color(0.94f, 0.72f, 0.14f), 0.35f, 0.15f);
            var steel = MakeStd(new Color(0.24f, 0.28f, 0.32f), 0.4f, 0.3f);
            var glass = MakeStd(new Color(0.55f, 0.82f, 0.96f), 0.85f, 0.15f);
            var green = MakeEmissive(new Color(0.12f, 0.72f, 0.46f), 0.24f);

            Box(root, "PortA_Pad", new Vector3(-185f, 0.055f, 115f), new Vector3(13f, 0.02f, 12f), green);
            Box(root, "PortA_ArchN", new Vector3(-185f, 4.4f, 122.6f), new Vector3(1.2f, 8.8f, 1.2f), yellow, true);
            Box(root, "PortA_ArchS", new Vector3(-185f, 4.4f, 107.4f), new Vector3(1.2f, 8.8f, 1.2f), yellow, true);
            Box(root, "PortA_ArchTop", new Vector3(-185f, 8.6f, 115f), new Vector3(2.8f, 1.6f, 16.6f), green);

            var cTeal = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.12f, 0.56f, 0.44f)));
            var cCoral = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.86f, 0.34f, 0.22f)));
            var cGold = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.92f, 0.70f, 0.16f)));

            var r1 = BuildGantryCrane(root, new Vector3(-198f, 0f, 127f), yellow, steel, glass, cCoral, 0f);
            _primaryTrolley = r1.Trolley;
            _cranes.Add(r1);
            _cranes.Add(BuildGantryCrane(root, new Vector3(-170f, 0f, 127f), yellow, steel, glass, cTeal, 3.1f));

            _cargoShip = BuildCargoShip(root, new Vector3(-184f, -0.4f, 145f));

            // Stacks
            for (int iz = 0; iz < 2; iz++)
            for (int ih = 0; ih < 2; ih++)
                Box(root, $"Stack_{iz}_{ih}", new Vector3(-214f, 1.3f + ih * 2.6f, 94f + iz * 3.4f), new Vector3(7f, 2.5f, 2.9f), (iz + ih) % 2 == 0 ? cCoral : cGold, true);

            BuildWorker(root, new Vector3(-178f, 0f, 123.5f), Quaternion.Euler(0f, 180f, 0f), new Color(0.98f, 0.44f, 0.12f), R7HubId.SeaportA);
            // Distinct maritime harbor lighthouse / control tower landmark for Seaport A
            var lhBlue = MakeStd(new Color(0.10f, 0.44f, 0.72f), 0.35f);
            var lhWhite = MakeStd(new Color(0.96f, 0.97f, 0.98f), 0.25f);
            Box(root, "PortA_ControlBase", new Vector3(-154f, 5.5f, 137f), new Vector3(5.4f, 11f, 5.4f), lhWhite, true);
            Box(root, "PortA_ControlStripe", new Vector3(-154f, 9.2f, 137f), new Vector3(5.8f, 2.0f, 5.8f), lhBlue);
            Box(root, "PortA_ControlDeck", new Vector3(-154f, 13.0f, 137f), new Vector3(7.4f, 3.2f, 7.4f), glass);
            Box(root, "PortA_ControlCap", new Vector3(-154f, 15.2f, 137f), new Vector3(8.0f, 1.2f, 8.0f), lhBlue);
            Sphere(root, "PortA_BeaconLight", new Vector3(-154f, 16.8f, 137f), Vector3.one * 1.4f, MakeEmissive(new Color(0.24f, 0.92f, 1.0f), 1.4f));

            CreateSupportedSign(root, "hub_s_port_a", new Vector3(-185f, 12.2f, 115f), new Vector3(-185f, 8.6f, 115f), uiFont, Color.white, 7.6f, new Color(0.08f, 0.46f, 0.30f));

            // Real original .obj/.mtl 3D Reefer Terminal Crane Hub model displayed prominently in the port harbor scene
            if (ReeferCraneObjPrefab != null)
            {
                var objInst = Instantiate(ReeferCraneObjPrefab, root);
                objInst.name = "OriginalObj_ReeferCraneHub";
                objInst.transform.position = new Vector3(-142f, 0.05f, 127f);
                objInst.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                objInst.transform.localScale = Vector3.one * 1.25f;
                // Ensure shadows cast cleanly without missing URP/Standard shader warnings
                foreach (var r in objInst.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
            }
        }

        void BuildLandPortB(Transform root, TMP_FontAsset uiFont)
        {
            var red = MakeStd(new Color(0.80f, 0.20f, 0.18f), 0.3f);
            var gold = MakeStd(new Color(0.96f, 0.76f, 0.16f), 0.42f, 0.15f);
            var cream = MakeStd(new Color(0.95f, 0.92f, 0.84f), 0.2f);
            var glass = MakeStd(new Color(0.55f, 0.82f, 0.96f), 0.85f, 0.15f);

            _borderLightRed = MakeEmissive(new Color(1.0f, 0.20f, 0.18f), 1.4f);
            _borderLightGreen = MakeEmissive(new Color(0.18f, 0.96f, 0.44f), 1.4f);

            Box(root, "BorderB_Pad", new Vector3(190f, 0.055f, 115f), new Vector3(13f, 0.02f, 12f), MakeEmissive(new Color(0.86f, 0.24f, 0.20f), 0.22f));
            Box(root, "BorderB_PN", new Vector3(190f, 5.2f, 123f), new Vector3(2.2f, 10.4f, 2.2f), cream, true);
            Box(root, "BorderB_PS", new Vector3(190f, 5.2f, 107f), new Vector3(2.2f, 10.4f, 2.2f), cream, true);
            Box(root, "BorderB_Beam", new Vector3(190f, 9.8f, 115f), new Vector3(4.2f, 2.6f, 19.6f), red);
            Box(root, "BorderB_Trim", new Vector3(190f, 11.4f, 115f), new Vector3(5.6f, 0.7f, 22f), gold);

            Box(root, "BorderB_Booth", new Vector3(180f, 2.4f, 125.5f), new Vector3(10f, 4.8f, 4.8f), cream, true);
            Box(root, "BorderB_Win", new Vector3(180f, 2.8f, 123f), new Vector3(7.5f, 1.8f, 0.14f), glass);

            // Red/Green signal lamps on Border Gate B!
            _borderLampR = Sphere(root, "Border_RedLamp", new Vector3(187.8f, 7.2f, 107.6f), Vector3.one * 1.1f, _borderLightRed).GetComponent<Renderer>();
            _borderLampG = Sphere(root, "Border_GreenLamp", new Vector3(187.8f, 5.6f, 107.6f), Vector3.one * 1.1f, MakeStd(new Color(0.15f, 0.25f, 0.18f))).GetComponent<Renderer>();

            var arm = new GameObject("BorderBarrierPivot").transform;
            arm.SetParent(root, false);
            arm.localPosition = new Vector3(190f, 1.35f, 121.5f);
            _borderArm = arm;
            Box(arm, "BorderArm", new Vector3(0f, 0f, -6.2f), new Vector3(0.32f, 0.32f, 12.2f), red);

            // Queued trucks past customs gate
            BuildMiniTruck(root, new Vector3(210f, 0f, 115f), Quaternion.Euler(0f, 90f, 0f), new Color(0.86f, 0.88f, 0.90f));
            BuildMiniTruck(root, new Vector3(222f, 0f, 115f), Quaternion.Euler(0f, 90f, 0f), new Color(0.22f, 0.48f, 0.72f));

            BuildWorker(root, new Vector3(186f, 0f, 122.5f), Quaternion.Euler(0f, 180f, 0f), new Color(0.98f, 0.44f, 0.12f), R7HubId.LandPortB);
            // Distinct terracotta/gold border watchtower landmark for Land Port B
            Box(root, "BorderB_Tower", new Vector3(190f, 7.8f, 129f), new Vector3(6.2f, 15.6f, 6.2f), cream, true);
            Box(root, "BorderB_TowerRoof", new Vector3(190f, 16.4f, 129f), new Vector3(8.6f, 1.8f, 8.6f), red);
            Box(root, "BorderB_TowerFinial", new Vector3(190f, 18.2f, 129f), new Vector3(4.0f, 1.2f, 4.0f), gold);

            CreateSupportedSign(root, "hub_s_border_b", new Vector3(190f, 14.6f, 115f), new Vector3(190f, 11.4f, 115f), uiFont, Color.white, 7.6f, new Color(0.62f, 0.14f, 0.14f));
        }

        void BuildTreesAndJunctionSigns(Transform root, TMP_FontAsset uiFont)
        {
            var trunk = MakeStd(new Color(0.50f, 0.34f, 0.20f), 0.12f);
            var leaf = MakeStd(new Color(0.20f, 0.54f, 0.24f), 0.2f);
            for (float x = -160f; x <= 160f; x += 36f)
            {
                if (Mathf.Abs(x) < 22f || Mathf.Abs(x + 95f) < 22f || Mathf.Abs(x - 105f) < 22f) continue;
                BuildPalmTree(root, new Vector3(x, 0f, -112f), trunk, leaf);
                BuildPalmTree(root, new Vector3(x, 0f, -88f), trunk, leaf);
                BuildPalmTree(root, new Vector3(x, 0f, 3f), trunk, leaf);
            }
            // Supported roadside junction signboards positioned on LEFT side (NEVER behind top-right minimap!)
            CreateSupportedSign(root, "jct_south", new Vector3(-28f, 7.8f, -86f), new Vector3(-28f, 0f, -86f), uiFont, new Color(1f, 0.96f, 0.78f), 4.6f, new Color(0.08f, 0.28f, 0.22f));
            CreateSupportedSign(root, "jct_north", new Vector3(-22f, 7.8f, 101f), new Vector3(-22f, 0f, 101f), uiFont, new Color(1f, 0.96f, 0.78f), 4.6f, new Color(0.08f, 0.28f, 0.22f));
        }

        void BuildAmbientOuterTraffic(Transform root)
        {
            // Scenic background road perimeter ring outside the player highway lanes (zero collision/blocking!)
            _outerLoop = new[]
            {
                new Vector3(-228f, 0f, -146f),
                new Vector3(228f, 0f, -146f),
                new Vector3(228f, 0f, -80f),
                new Vector3(-228f, 0f, -80f),
            };
            _outerLoopLen = 0f;
            for (int i = 0; i < _outerLoop.Length; i++)
                _outerLoopLen += Vector3.Distance(_outerLoop[i], _outerLoop[(i + 1) % _outerLoop.Length]);

            // Smart ambient traffic is now built by Town.BuildSmartAmbientTraffic(...)
            _outerLoop = new[] { Vector3.zero };
            _outerLoopLen = 1f;
        }

        void BuildHubTriggers(Transform root)
        {
            foreach (var n in Graph.Nodes)
            {
                if (n.Hub == R7HubId.None) continue;
                var bay = PortTripR7RoadGraph.GetHubBay(n.Hub);
                var go = new GameObject($"Trigger_{n.Hub}");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(bay.CenterX, 1.8f, bay.CenterZ);
                var bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                // Trigger matches painted bay footprint + gentle forgiving margin (never leaks into through-lane center!)
                bc.size = new Vector3(bay.SizeX + 0.8f, 4.0f, bay.SizeZ + 0.8f);
                var trig = go.AddComponent<PortTripR7Trigger>();
                trig.Hub = n.Hub;
                trig.OnTruckEntered = h => OnHubEntered?.Invoke(h);
                trig.OnTruckExited = h => OnHubExited?.Invoke(h);
            }
        }

        void BuildBeacon(Transform root)
        {
            _beaconRoot = new GameObject("ActiveBeaconR7").transform;
            _beaconRoot.SetParent(root, false);
            var mat = MakeEmissive(new Color(1.0f, 0.84f, 0.14f), 0.78f);
            Box(_beaconRoot, "Shaft", new Vector3(0f, 18f, 0f), new Vector3(1.6f, 4.8f, 1.6f), mat);
            Box(_beaconRoot, "Tip", new Vector3(0f, 15f, 0f), new Vector3(3.4f, 3.4f, 1.6f), mat, false, Quaternion.Euler(0f, 0f, 45f));

            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "Ring";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(_beaconRoot, false);
            ring.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(16f, 16f, 1f);
            ring.GetComponent<Renderer>().sharedMaterial = MakeTrans(PortTripTextures.CreateRingTex(new Color(1f, 0.88f, 0.18f, 0.94f)), Color.white);
            _beaconRing = ring.transform;
        }

        void BuildGpsChevrons(Transform root)
        {
            var tex = PortTripTextures.CreateChevronTex(new Color(1f, 0.86f, 0.16f, 0.96f));
            _chevGold = MakeTrans(tex, Color.white);
            _chevTeal = MakeTrans(tex, new Color(0.18f, 0.95f, 0.84f, 0.96f));
            _chevGreen = MakeTrans(tex, new Color(0.24f, 0.98f, 0.56f, 0.96f));

            for (int i = 0; i < 80; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"Chev_{i}";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.localScale = new Vector3(4.2f, 4.2f, 1f);
                q.GetComponent<Renderer>().sharedMaterial = _chevGold;
                q.SetActive(false);
                _chevPool.Add(q);
            }
        }

        public void UpdateGpsPathVisuals(R7GpsGuidance guidance)
        {
            int used = 0;
            if (guidance.Valid && guidance.NodePath != null && guidance.NodePath.Count > 0)
            {
                Material mat = guidance.TargetHub == R7HubId.Packing || guidance.TargetHub == R7HubId.Customs ? _chevTeal
                             : (guidance.TargetHub == R7HubId.SeaportA || guidance.TargetHub == R7HubId.LandPortB ? _chevGreen : _chevGold);

                Vector3 prev = new Vector3(guidance.NearestRoadX, 0.14f, guidance.NearestRoadZ);
                for (int ni = 0; ni < guidance.NodePath.Count && used < _chevPool.Count; ni++)
                {
                    var node = Graph.Nodes[guidance.NodePath[ni]];
                    Vector3 cur = new Vector3(node.X, 0.14f, node.Z);
                    Vector3 diff = cur - prev;
                    float dist = diff.magnitude;
                    if (dist >= 4f)
                    {
                        Vector3 dir = diff / dist;
                        Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
                        for (float d = 4f; d <= dist - 2f && used < _chevPool.Count; d += 12f)
                        {
                            var q = _chevPool[used++];
                            q.SetActive(true);
                            q.transform.position = prev + dir * d;
                            q.transform.rotation = rot;
                            q.GetComponent<Renderer>().sharedMaterial = mat;
                        }
                    }
                    prev = cur;
                }
                // Append final guidance step straight into the separated off-road loading bay
                Vector3 bayPos = new Vector3(guidance.TargetBayX, 0.14f, guidance.TargetBayZ);
                Vector3 bDiff = bayPos - prev;
                if (bDiff.magnitude >= 3f && used < _chevPool.Count)
                {
                    var q = _chevPool[used++];
                    q.SetActive(true);
                    q.transform.position = prev + bDiff * 0.55f;
                    q.transform.rotation = Quaternion.LookRotation(bDiff.normalized) * Quaternion.Euler(90f, 0f, 0f);
                    q.GetComponent<Renderer>().sharedMaterial = mat;
                }
            }
            for (int i = used; i < _chevPool.Count; i++)
                if (_chevPool[i].activeSelf) _chevPool[i].SetActive(false);
        }

        void BuildRecoveryPoints()
        {
            var pts = new List<Vector3>();
            foreach (var n in Graph.Nodes) pts.Add(new Vector3(n.X, 0f, n.Z));
            RoadRecoveryPoints = pts.ToArray();
        }

        void CreateSupportedSign(Transform root, string locKey, Vector3 boardPos, Vector3 basePos, TMP_FontAsset uiFont, Color fg, float fontSize, Color bgColor)
        {
            // Single sturdy central steel pylon anchored cleanly to the bottom edge of the signboard (never pokes through text!)
            float postTopY = boardPos.y - 1.45f;
            float postH = Mathf.Max(0.4f, postTopY - basePos.y);
            var postMat = MakeStd(new Color(0.28f, 0.30f, 0.34f), 0.45f, 0.4f);
            Box(root, $"Post_{locKey}", new Vector3(boardPos.x, basePos.y + postH * 0.5f, boardPos.z), new Vector3(0.58f, postH, 0.58f), postMat);

            var holder = new GameObject($"Sign_{locKey}");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = boardPos;
            Box(holder.transform, "Board", new Vector3(0f, 0f, 0.16f), new Vector3(15.2f, 2.8f, 0.24f), MakeStd(bgColor, 0.22f));
            Box(holder.transform, "Frame", new Vector3(0f, 0f, 0.24f), new Vector3(15.7f, 3.2f, 0.12f), MakeStd(new Color(0.96f, 0.76f, 0.18f), 0.38f));

            var go = new GameObject($"Txt_{locKey}", typeof(TextMeshPro));
            go.transform.SetParent(holder.transform, false);
            var tmp = go.GetComponent<TextMeshPro>();
            if (uiFont != null) tmp.font = uiFont;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = fg;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.rectTransform.sizeDelta = new Vector2(14.6f, 2.5f);
            _signs[locKey] = tmp;
        }

        public void SetActiveTarget(R7HubId hub)
        {
            _activeTarget = hub;
            _delivered = (hub == R7HubId.None);
            if (_beaconRoot == null) return;
            if (hub == R7HubId.None) _beaconRoot.gameObject.SetActive(false);
            else
            {
                var bay = PortTripR7RoadGraph.GetHubBay(hub);
                _beaconRoot.gameObject.SetActive(true);
                _beaconRoot.position = new Vector3(bay.CenterX, 0f, bay.CenterZ);
            }
        }

        public void SetPackingOpen(bool open) => _packOpen = open;
        public void SetCustomsSignal(bool isRed, bool gateOpen)
        {
            _custRedMode = isRed;
            _custOpen = gateOpen;
            if (_custLampR != null) _custLampR.sharedMaterial = isRed ? _custLightRed : MakeStd(new Color(0.28f, 0.16f, 0.16f));
            if (_custLampG != null) _custLampG.sharedMaterial = !isRed ? _custLightGreen : MakeStd(new Color(0.16f, 0.28f, 0.18f));
        }

        public void SetBorderOpen(bool open)
        {
            _borderOpen = open;
            if (_borderLampR != null) _borderLampR.sharedMaterial = open ? MakeStd(new Color(0.28f, 0.16f, 0.16f)) : _borderLightRed;
            if (_borderLampG != null) _borderLampG.sharedMaterial = open ? _borderLightGreen : MakeStd(new Color(0.16f, 0.28f, 0.18f));
        }

        public void RefreshSignLabels()
        {
            foreach (var kv in _signs)
                kv.Value.text = PortTripR7Loc.T(kv.Key);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Camera.main != null)
            {
                Vector3 fwd = Camera.main.transform.forward;
                foreach (var kv in _signs)
                    if (kv.Value != null && kv.Value.transform.parent != null)
                        kv.Value.transform.parent.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
            if (dt <= 0f) return; // Frozen 100% accurately on Pause / Map / Modals!

            AnimTime += dt;
            float t = AnimTime;

            Town.UpdateSystems(dt, t);

            if (_waterMat != null) _waterMat.mainTextureOffset = new Vector2(t * 0.02f, t * 0.01f);
            if (_riverMat != null) _riverMat.mainTextureOffset = new Vector2(t * 0.06f, 0f);

            if (_cargoShip != null)
            {
                var p = _cargoShip.localPosition;
                p.y = -0.4f + Mathf.Sin(t * 1.0f) * 0.24f;
                _cargoShip.localPosition = p;
                _cargoShip.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 0.8f, 0f, Mathf.Cos(t * 0.55f) * 0.45f);
            }

            foreach (var cr in _cranes)
            {
                float cyc = (t * 0.6f + cr.Phase) % (Mathf.PI * 2f);
                float tz = Mathf.Lerp(5.5f, 15.5f, Mathf.Sin(cyc) * 0.5f + 0.5f);
                float drop = Mathf.Lerp(3.2f, 7.6f, Mathf.Cos(cyc * 2f) * 0.5f + 0.5f);
                cr.Trolley.localPosition = new Vector3(0f, 18.4f, tz);
                cr.CableL.localScale = new Vector3(0.18f, drop, 0.18f);
                cr.CableL.localPosition = new Vector3(-0.95f, -drop * 0.5f - 0.35f, 0f);
                cr.CableR.localScale = new Vector3(0.18f, drop, 0.18f);
                cr.CableR.localPosition = new Vector3(0.95f, -drop * 0.5f - 0.35f, 0f);
                cr.Spreader.localPosition = new Vector3(0f, -drop - 0.58f, 0f);
                cr.Payload.localPosition = new Vector3(0f, -drop - 2.08f, 0f);
            }

            // Cold-vapor mist rising softly at Cold-Chain Bank Hub
            foreach (var mp in _mistPuffs)
            {
                float cyc = (t * 0.65f + mp.Phase) % 1f;
                mp.Tf.localPosition = mp.Origin + new Vector3(Mathf.Sin(t + mp.Phase) * 0.8f, cyc * 3.8f, cyc * 2.2f);
                float sc = Mathf.Lerp(0.8f, 2.3f, Mathf.Sin(cyc * Mathf.PI));
                mp.Tf.localScale = Vector3.one * sc;
            }

            // Workers wave when their hub is active
            foreach (var wk in _workers)
            {
                if (wk.RightArm == null) continue;
                bool active = (_activeTarget == wk.Hub) || (_delivered && (wk.Hub == R7HubId.SeaportA || wk.Hub == R7HubId.LandPortB));
                wk.RightArm.localRotation = Quaternion.Euler(active ? (-125f + Mathf.Sin(t * 9f) * 35f) : -12f, 0f, 0f);
            }

            // Gate barrier arms
            if (_packArm != null) _packArm.localRotation = Quaternion.Euler(0f, 0f, Mathf.MoveTowardsAngle(_packArm.localEulerAngles.z, _packOpen ? 82f : 0f, dt * 120f));
            if (_custArm != null) _custArm.localRotation = Quaternion.Euler(0f, 0f, Mathf.MoveTowardsAngle(_custArm.localEulerAngles.z, _custOpen ? 82f : 0f, dt * 120f));
            if (_borderArm != null) _borderArm.localRotation = Quaternion.Euler(Mathf.MoveTowardsAngle(_borderArm.localEulerAngles.x, _borderOpen ? -82f : 0f, dt * 120f), 0f, 0f);

            // Animated harbor tugboat cruising softly outside shipping lane
            if (_tugBoat != null)
            {
                float bx = -112f + Mathf.Sin(t * 0.24f) * 32f;
                float dir = Mathf.Cos(t * 0.24f) >= 0f ? 90f : -90f;
                _tugBoat.localPosition = new Vector3(bx, -0.32f + Mathf.Sin(t * 1.4f) * 0.14f, 152f);
                _tugBoat.localRotation = Quaternion.Euler(0f, dir, Mathf.Sin(t * 1.1f) * 1.2f);
            }

            // Moving yard forklifts shuttling gently off-road (Packing & Seaport aprons)
            for (int i = 0; i < _forklifts.Count; i++)
            {
                var fl = _forklifts[i];
                if (fl.Tf == null) continue;
                float s = Mathf.Sin(t * fl.Speed + fl.Phase);
                float ds = Mathf.Cos(t * fl.Speed + fl.Phase);
                fl.Tf.localPosition = fl.Origin + fl.Axis * (s * fl.Amplitude);
                Vector3 fwd = (ds >= 0f ? fl.Axis : -fl.Axis).normalized;
                if (fwd.sqrMagnitude > 0.01f) fl.Tf.localRotation = Quaternion.LookRotation(fwd, Vector3.up);
            }

            // Ambient outer loop trucks
            for (int i = 0; i < _ambientTrucks.Count; i++)
            {
                var tr = _ambientTrucks[i];
                tr.Dist = (tr.Dist + dt * tr.Speed) % _outerLoopLen;
                _ambientTrucks[i] = tr;
                SampleLoop(tr.Dist, out Vector3 p, out Vector3 dir);
                tr.Tf.localPosition = p;
                tr.Tf.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            }

            // Beacon bob
            if (_beaconRoot != null && _beaconRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 3.8f) * 1.1f;
                var shaft = _beaconRoot.Find("Shaft");
                var tip = _beaconRoot.Find("Tip");
                if (shaft != null) shaft.localPosition = new Vector3(0f, 18f + bob, 0f);
                if (tip != null) tip.localPosition = new Vector3(0f, 15f + bob, 0f);
                if (_beaconRing != null)
                {
                    float s = 15.5f + Mathf.Sin(t * 3.2f) * 2.0f;
                    _beaconRing.localScale = new Vector3(s, s, 1f);
                }
            }
        }

        void SampleLoop(float d, out Vector3 pos, out Vector3 dir)
        {
            float acc = 0f;
            for (int i = 0; i < _outerLoop.Length; i++)
            {
                Vector3 a = _outerLoop[i];
                Vector3 b = _outerLoop[(i + 1) % _outerLoop.Length];
                float len = Vector3.Distance(a, b);
                if (d <= acc + len)
                {
                    float frac = len > 0.01f ? (d - acc) / len : 0f;
                    pos = Vector3.Lerp(a, b, frac);
                    dir = (b - a).normalized;
                    return;
                }
                acc += len;
            }
            pos = _outerLoop[0];
            dir = Vector3.forward;
        }

        // Helpers
        CraneRig BuildGantryCrane(Transform root, Vector3 pos, Material yellow, Material steel, Material glass, Material payloadMat, float phase)
        {
            var g = new GameObject("GantryCrane").transform;
            g.SetParent(root, false); g.localPosition = pos;
            Box(g, "LegFL", new Vector3(-4.2f, 10.2f, 2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow);
            Box(g, "LegFR", new Vector3(4.2f, 10.2f, 2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow);
            Box(g, "LegBL", new Vector3(-4.2f, 10.2f, -2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow);
            Box(g, "LegBR", new Vector3(4.2f, 10.2f, -2.2f), new Vector3(1.05f, 19.2f, 1.05f), yellow);
            Box(g, "BeamTop", new Vector3(0f, 19.8f, 0f), new Vector3(9.6f, 1.3f, 5.4f), yellow);
            Box(g, "Boom", new Vector3(0f, 19.4f, 9.5f), new Vector3(2.2f, 1.2f, 26f), yellow);
            var tr = new GameObject("Trolley").transform;
            tr.SetParent(g, false); tr.localPosition = new Vector3(0f, 18.4f, 8f);
            Box(tr, "Car", Vector3.zero, new Vector3(2.8f, 0.9f, 3.2f), steel);
            Box(tr, "Cab", new Vector3(1.75f, -1.0f, 0.3f), new Vector3(1.5f, 1.6f, 2.1f), yellow);
            Box(tr, "Glass", new Vector3(1.75f, -0.9f, 1.4f), new Vector3(1.2f, 1.0f, 0.08f), glass);
            var cl = Box(tr, "CL", new Vector3(-0.95f, -3.5f, 0f), new Vector3(0.18f, 6.2f, 0.18f), steel).transform;
            var cr = Box(tr, "CR", new Vector3(0.95f, -3.5f, 0f), new Vector3(0.18f, 6.2f, 0.18f), steel).transform;
            var sp = Box(tr, "Spreader", new Vector3(0f, -6.7f, 0f), new Vector3(2.95f, 0.45f, 6.35f), yellow).transform;
            var pl = Box(tr, "Payload", new Vector3(0f, -8.2f, 0f), new Vector3(2.85f, 2.55f, 6.2f), payloadMat).transform;
            return new CraneRig { Trolley = tr, CableL = cl, CableR = cr, Spreader = sp, Payload = pl, Phase = phase };
        }

        Transform BuildCargoShip(Transform root, Vector3 pos)
        {
            var ship = new GameObject("CargoShip").transform;
            ship.SetParent(root, false); ship.localPosition = pos;
            var red = MakeStd(new Color(0.74f, 0.20f, 0.16f), 0.28f);
            var dark = MakeStd(new Color(0.14f, 0.22f, 0.30f), 0.35f);
            var white = MakeStd(new Color(0.92f, 0.92f, 0.90f), 0.25f);
            var cs = new[]
            {
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.12f, 0.56f, 0.44f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.86f, 0.34f, 0.22f))),
                MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.18f, 0.44f, 0.72f))),
            };
            Box(ship, "Hull", Vector3.zero, new Vector3(54f, 3.6f, 13.5f), red);
            Box(ship, "HullTop", new Vector3(0f, 3.0f, 0f), new Vector3(56f, 2.8f, 14.2f), dark);
            Box(ship, "Bridge", new Vector3(-20f, 8.2f, 0f), new Vector3(8.5f, 7.6f, 11.2f), white);
            Box(ship, "Funnel", new Vector3(-23f, 14.2f, 0f), new Vector3(2.8f, 4.4f, 3.2f), red);
            int ci = 0;
            for (int bx = 0; bx < 5; bx++)
            for (int bz = -1; bz <= 1; bz++)
            for (int by = 0; by < 2; by++)
                Box(ship, $"SC_{bx}_{bz}_{by}", new Vector3(-11f + bx * 7.4f, 5.8f + by * 2.5f, bz * 3.4f), new Vector3(6.6f, 2.35f, 2.9f), cs[ci++ % cs.Length]);
            return ship;
        }

        void BuildDurianTree(Transform root, Vector3 pos, float s)
        {
            var t = new GameObject("Tree").transform; t.SetParent(root, false); t.localPosition = pos;
            Cyl(t, "Tr", new Vector3(0f, 2.1f * s, 0f), new Vector3(0.62f * s, 2.1f * s, 0.62f * s), MakeStd(new Color(0.46f, 0.31f, 0.18f)));
            Sphere(t, "C1", new Vector3(0f, 4.9f * s, 0f), new Vector3(4.6f * s, 3.8f * s, 4.6f * s), MakeStd(new Color(0.18f, 0.48f, 0.22f)));
            Sphere(t, "F1", new Vector3(1.5f * s, 3.4f * s, 1.0f * s), Vector3.one * (0.72f * s), MakeStd(new Color(0.96f, 0.80f, 0.14f)));
        }

        void BuildPalmTree(Transform root, Vector3 pos, Material trunk, Material leaf)
        {
            var t = new GameObject("Palm").transform; t.SetParent(root, false); t.localPosition = pos;
            Cyl(t, "Tr", new Vector3(0f, 2.6f, 0f), new Vector3(0.48f, 2.6f, 0.48f), trunk, Quaternion.Euler(4f, 0f, 5f));
            for (int i = 0; i < 6; i++)
            {
                var r = Quaternion.Euler(22f, i * 60f, 0f);
                Box(t, $"Fr_{i}", new Vector3(0f, 5.2f, 0f) + r * new Vector3(0f, 0f, 1.8f), new Vector3(0.95f, 0.16f, 3.6f), leaf, false, r);
            }
        }

        GameObject BuildMiniTruck(Transform root, Vector3 pos, Quaternion rot, Color cabCol, bool solidParked = false)
        {
            var t = new GameObject("TrafficTruck");
            t.transform.SetParent(root, false); t.transform.localPosition = pos; t.transform.localRotation = rot;
            Box(t.transform, "Cab", new Vector3(0f, 1.1f, 1.25f), new Vector3(1.8f, 1.3f, 1.3f), MakeStd(cabCol, 0.35f));
            Box(t.transform, "Cargo", new Vector3(0f, 1.45f, -1.0f), new Vector3(2.0f, 1.9f, 3.2f), MakeStd(new Color(0.92f, 0.90f, 0.84f)));
            var dark = MakeStd(new Color(0.18f, 0.20f, 0.22f));
            Cyl(t.transform, "W1", new Vector3(-0.9f, 0.38f, 1.1f), new Vector3(0.76f, 0.18f, 0.76f), dark, Quaternion.Euler(0, 0, 90));
            Cyl(t.transform, "W2", new Vector3(0.9f, 0.38f, 1.1f), new Vector3(0.76f, 0.18f, 0.76f), dark, Quaternion.Euler(0, 0, 90));
            Cyl(t.transform, "W3", new Vector3(-0.9f, 0.38f, -1.3f), new Vector3(0.76f, 0.18f, 0.76f), dark, Quaternion.Euler(0, 0, 90));
            Cyl(t.transform, "W4", new Vector3(0.9f, 0.38f, -1.3f), new Vector3(0.76f, 0.18f, 0.76f), dark, Quaternion.Euler(0, 0, 90));
            if (solidParked)
            {
                var bc = t.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.15f, -0.35f);
                bc.size = new Vector3(2.05f, 2.2f, 4.6f);
            }
            return t;
        }

        void BuildWorker(Transform root, Vector3 pos, Quaternion rot, Color vest, R7HubId hub)
        {
            var w = new GameObject($"Worker_{hub}").transform;
            w.SetParent(root, false); w.localPosition = pos; w.localRotation = rot;
            var skin = MakeStd(new Color(0.92f, 0.76f, 0.60f));
            var vm = MakeStd(vest);
            Box(w, "Body", new Vector3(0f, 1.1f, 0f), new Vector3(0.68f, 1.0f, 0.4f), vm);
            Box(w, "Head", new Vector3(0f, 1.85f, 0f), new Vector3(0.42f, 0.4f, 0.4f), skin);
            Cyl(w, "Hat", new Vector3(0f, 2.12f, 0f), new Vector3(0.58f, 0.14f, 0.58f), MakeStd(new Color(0.98f, 0.82f, 0.14f)));
            var armP = new GameObject("ArmR").transform;
            armP.SetParent(w, false); armP.localPosition = new Vector3(0.48f, 1.48f, 0f);
            Box(armP, "Arm", new Vector3(0f, -0.32f, 0f), new Vector3(0.20f, 0.68f, 0.20f), vm);
            _workers.Add(new WorkerRig { RightArm = armP, Hub = hub });
        }

        // ============ RICH PORT SCENERY & LIVING CORRIDORS (ZERO ROAD BLOCKERS!) ============

        void BuildRichPortDecor(Transform root)
        {
            var decor = new GameObject("RichPortDecor").transform;
            decor.SetParent(root, false);

            var white = MakeStd(new Color(0.95f, 0.96f, 0.98f), 0.25f);
            var blue = MakeStd(new Color(0.145f, 0.388f, 0.922f), 0.35f);
            var orange = MakeStd(new Color(0.918f, 0.345f, 0.047f), 0.35f);
            var teal = MakeStd(new Color(0.06f, 0.55f, 0.47f), 0.32f);
            var yellow = MakeStd(new Color(0.95f, 0.76f, 0.12f), 0.35f);
            var slate = MakeStd(new Color(0.32f, 0.38f, 0.46f), 0.28f);
            var crateWood = MakeStd(new Color(0.76f, 0.56f, 0.32f), 0.18f);
            var trunk = MakeStd(new Color(0.44f, 0.30f, 0.18f), 0.15f);
            var leaf = MakeStd(new Color(0.16f, 0.54f, 0.28f), 0.18f);
            var glowLamp = MakeEmissive(new Color(1.0f, 0.94f, 0.72f), 0.8f);

            var cBlue = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.15f, 0.40f, 0.82f)));
            var cOrange = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.90f, 0.38f, 0.14f)));
            var cWhite = MakeStd(Color.white, 0.32f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.92f, 0.95f, 0.98f)));
            var cTeal = MakeStd(Color.white, 0.28f, 0.08f, PortTripTextures.CreateContainerTex(new Color(0.08f, 0.58f, 0.48f)));

            // 1. HQ Courtyard: modern annex, banner poles, parked service vans & palms (clear of departure bay!)
            Box(decor, "HQ_AnnexWing", new Vector3(30f, 3.2f, -128f), new Vector3(16f, 6.4f, 10f), white, true);
            Box(decor, "HQ_AnnexBand", new Vector3(30f, 6.6f, -128f), new Vector3(16.6f, 0.7f, 10.6f), blue);
            for (int i = 0; i < 3; i++)
            {
                float fx = -16f + i * 3.8f;
                Cyl(decor, $"HQ_Pole_{i}", new Vector3(fx, 4.5f, -118.5f), new Vector3(0.22f, 4.5f, 0.22f), slate);
                Box(decor, $"HQ_Flag_{i}", new Vector3(fx + 1.1f, 8.2f, -118.5f), new Vector3(2.0f, 1.1f, 0.12f), i == 1 ? orange : blue);
            }
            BuildMiniTruck(decor, new Vector3(26f, 0f, -115.5f), Quaternion.Euler(0f, 90f, 0f), new Color(0.15f, 0.42f, 0.88f), solidParked: true);
            Town.AddContactShadow(decor, new Vector3(26f, 0f, -115.5f), 2.8f, 5.4f);
            BuildMiniTruck(decor, new Vector3(-28f, 0f, -115.5f), Quaternion.Euler(0f, 90f, 0f), new Color(0.95f, 0.96f, 0.98f), solidParked: true);
            Town.AddContactShadow(decor, new Vector3(-28f, 0f, -115.5f), 2.8f, 5.4f);

            // 2. Cold-Chain & Trade Bank Yard: stacked white reefers & rooftop chillers (off-road!)
            for (int ix = 0; ix < 2; ix++)
            for (int ih = 0; ih < 2; ih++)
                Box(decor, $"Bank_Reefer_{ix}_{ih}", new Vector3(-130f + ix * 8.2f, 1.35f + ih * 2.7f, -72f), new Vector3(7.2f, 2.5f, 2.8f), (ix + ih) % 2 == 0 ? cWhite : cTeal, ih == 0);
            BuildMiniTruck(decor, new Vector3(-126f, 0f, -84f), Quaternion.Euler(0f, 0f, 0f), new Color(0.36f, 0.26f, 0.72f), solidParked: true);
            Town.AddContactShadow(decor, new Vector3(-126f, 0f, -84f), 2.8f, 5.4f);
            BuildWorker(decor, new Vector3(-118f, 0f, -78f), Quaternion.Euler(0f, 90f, 0f), new Color(0.28f, 0.80f, 0.92f), R7HubId.Bank);

            // 3. Agro-Zone A & B: orchard crate stacks, greenhouse sheds & tractor trailers
            for (int i = 0; i < 4; i++)
                Box(decor, $"AgroA_Crate_{i}", new Vector3(-196f + i * 2.8f, 0.9f, -64f), new Vector3(2.2f, 1.8f, 2.2f), crateWood, true);
            Box(decor, "AgroA_Shed", new Vector3(-214f, 2.4f, -52f), new Vector3(14f, 4.8f, 8f), white, true);
            Box(decor, "AgroA_ShedRoof", new Vector3(-214f, 5.1f, -52f), new Vector3(15f, 0.7f, 9f), yellow);
            BuildDurianTree(decor, new Vector3(-226f, 0f, -42f), 1.15f);
            BuildDurianTree(decor, new Vector3(-226f, 0f, -58f), 1.0f);

            // Agro-Zone B premium greenhouses (shifted south, clear of bay driveway)
            for (int i = 0; i < 2; i++)
            {
                Box(decor, $"AgroB_GH_{i}", new Vector3(198f, 2.2f, -66f - i * 15f), new Vector3(16f, 4.4f, 9f), MakeStd(new Color(0.84f, 0.95f, 0.98f), 0.7f), true);
                Box(decor, $"AgroB_GHRoof_{i}", new Vector3(198f, 4.6f, -66f - i * 15f), new Vector3(16.8f, 0.6f, 9.6f), orange);
            }
            for (int i = 0; i < 3; i++)
                Box(decor, $"AgroB_Crate_{i}", new Vector3(190f + i * 2.8f, 0.9f, -72f), new Vector3(2.2f, 1.8f, 2.2f), orange, true);

            // 4. Packing & QC Center: moving forklifts + pallet stacks + safety cones
            for (int ix = 0; ix < 3; ix++)
                Box(decor, $"Pack_Pallet_{ix}", new Vector3(26f + ix * 3.6f, 1.1f, -24f), new Vector3(2.8f, 2.2f, 2.6f), ix == 1 ? cWhite : crateWood, true);
            BuildForklift(decor, new Vector3(22f, 0f, -22f), Vector3.right, 5.5f, 0.75f, 0f, yellow, slate);
            BuildWorker(decor, new Vector3(18f, 0f, -15f), Quaternion.Euler(0f, 180f, 0f), new Color(0.96f, 0.74f, 0.14f), R7HubId.Packing);

            // 5. Customs & C/O Clearance Hall: inspection lane containers + waiting patrol van
            for (int ih = 0; ih < 2; ih++)
                Box(decor, $"Cust_Stack_{ih}", new Vector3(-30f, 1.35f + ih * 2.65f, 70f), new Vector3(7.2f, 2.45f, 2.8f), ih == 0 ? cBlue : cOrange, ih == 0);
            BuildMiniTruck(decor, new Vector3(-24f, 0f, 48f), Quaternion.Euler(0f, 0f, 0f), new Color(0.24f, 0.30f, 0.40f), solidParked: true);

            // 6. Seaport A extra bustling stacks + moving forklift + animated tugboat!
            for (int ix = 0; ix < 3; ix++)
            for (int ih = 0; ih < 2; ih++)
                Box(decor, $"PortA_EastStack_{ix}_{ih}", new Vector3(-130f + ix * 8.0f, 1.3f + ih * 2.55f, 92f), new Vector3(7.0f, 2.4f, 2.8f), (ix + ih) % 2 == 0 ? cBlue : cOrange, ih == 0);
            BuildForklift(decor, new Vector3(-156f, 0f, 94f), Vector3.forward, 8f, 0.65f, 1.8f, orange, slate);

            var tug = new GameObject("HarborTugBoat").transform;
            tug.SetParent(decor, false);
            Box(tug, "Hull", Vector3.zero, new Vector3(11f, 1.8f, 4.4f), orange);
            Box(tug, "Deck", new Vector3(-1f, 1.5f, 0f), new Vector3(4.5f, 1.8f, 3.0f), white);
            Box(tug, "Stack", new Vector3(-2f, 3.0f, 0f), new Vector3(1.2f, 1.4f, 1.2f), blue);
            _tugBoat = tug;

            // 7. Land Port B waiting cargo queue + border storage shed
            Box(decor, "BorderB_Warehouse", new Vector3(152f, 3.0f, 92f), new Vector3(18f, 6.0f, 11f), white, true);
            Box(decor, "BorderB_WhRoof", new Vector3(152f, 6.3f, 92f), new Vector3(19f, 0.8f, 12f), teal);
            BuildMiniTruck(decor, new Vector3(170f, 0f, 96f), Quaternion.Euler(0f, 90f, 0f), new Color(0.84f, 0.24f, 0.20f), solidParked: true);
            BuildMiniTruck(decor, new Vector3(156f, 0f, 102f), Quaternion.Euler(0f, 90f, 0f), new Color(0.14f, 0.44f, 0.78f), solidParked: true);

            // 8. Roadside Streetlights & Lush Greenery Belts filling sparse open quadrants
            float[] southLampsX = { -160f, -110f, -60f, -20f, 20f, 60f, 110f, 160f };
            foreach (float lx in southLampsX)
                BuildStreetLamp(decor, new Vector3(lx, 0f, -109f), slate, glowLamp);
            float[] northLampsX = { -140f, -90f, -40f, 40f, 90f, 140f };
            foreach (float lx in northLampsX)
                BuildStreetLamp(decor, new Vector3(lx, 0f, 124f), slate, glowLamp);

            // Lush groves safely outside all 14m road corridors
            Vector3[] groves =
            {
                new Vector3(-68f, 0f, -52f), new Vector3(-56f, 0f, -44f), new Vector3(-76f, 0f, -38f),
                new Vector3(68f, 0f, -52f),  new Vector3(82f, 0f, -40f),  new Vector3(58f, 0f, -36f),
                new Vector3(-64f, 0f, 74f),  new Vector3(-86f, 0f, 82f),  new Vector3(-110f, 0f, 70f),
                new Vector3(72f, 0f, 76f),   new Vector3(96f, 0f, 84f),   new Vector3(114f, 0f, 72f),
                new Vector3(-54f, 0f, -124f),new Vector3(58f, 0f, -124f), new Vector3(106f, 0f, -122f),
            };
            for (int i = 0; i < groves.Length; i++)
            {
                if (i % 3 == 0) BuildPalmTree(decor, groves[i], trunk, leaf);
                else BuildDurianTree(decor, groves[i], i % 2 == 0 ? 1.05f : 0.88f);
            }

            // 9. Crisp flat road direction chevrons painted right on asphalt near major junctions
            var paint = MakeStd(new Color(0.96f, 0.96f, 0.92f), 0.1f);
            BuildRoadArrow(decor, new Vector3(-28f, 0.06f, -100f), Quaternion.Euler(0f, -90f, 0f), paint);
            BuildRoadArrow(decor, new Vector3(0f, 0.06f, -72f), Quaternion.Euler(0f, 0f, 0f), paint);
            BuildRoadArrow(decor, new Vector3(0f, 0.06f, 20f), Quaternion.Euler(0f, 0f, 0f), paint);
            BuildRoadArrow(decor, new Vector3(0f, 0.06f, 88f), Quaternion.Euler(0f, 0f, 0f), paint);
            BuildRoadArrow(decor, new Vector3(-42f, 0.06f, 115f), Quaternion.Euler(0f, -90f, 0f), paint);
            BuildRoadArrow(decor, new Vector3(42f, 0.06f, 115f), Quaternion.Euler(0f, 90f, 0f), paint);
        }

        void BuildForklift(Transform root, Vector3 origin, Vector3 axis, float amp, float speed, float phase, Material bodyMat, Material darkMat)
        {
            var fl = new GameObject("Forklift").transform;
            fl.SetParent(root, false);
            fl.localPosition = origin;
            Box(fl, "Body", new Vector3(0f, 0.85f, -0.2f), new Vector3(1.5f, 1.1f, 2.2f), bodyMat);
            Box(fl, "Cage", new Vector3(0f, 1.85f, -0.35f), new Vector3(1.35f, 1.1f, 1.35f), darkMat);
            Box(fl, "Mast", new Vector3(0f, 1.7f, 1.0f), new Vector3(1.1f, 2.6f, 0.22f), darkMat);
            Box(fl, "Forks", new Vector3(0f, 0.45f, 1.65f), new Vector3(1.0f, 0.14f, 1.2f), darkMat);
            _forklifts.Add(new ForkliftRig { Tf = fl, Origin = origin, Axis = axis, Amplitude = amp, Speed = speed, Phase = phase });
        }

        void BuildStreetLamp(Transform root, Vector3 pos, Material poleMat, Material bulbMat)
        {
            var g = new GameObject("StreetLamp").transform;
            g.SetParent(root, false);
            g.localPosition = pos;
            Cyl(g, "Pole", new Vector3(0f, 3.8f, 0f), new Vector3(0.24f, 3.8f, 0.24f), poleMat);
            Box(g, "Arm", new Vector3(0f, 7.6f, 0.7f), new Vector3(0.22f, 0.22f, 1.6f), poleMat);
            Box(g, "Bulb", new Vector3(0f, 7.35f, 1.3f), new Vector3(0.6f, 0.24f, 0.6f), bulbMat);
        }

        void BuildRoadArrow(Transform root, Vector3 pos, Quaternion rot, Material mat)
        {
            var g = new GameObject("LaneArrow").transform;
            g.SetParent(root, false);
            g.localPosition = pos;
            g.localRotation = rot;
            Box(g, "Shaft", new Vector3(0f, 0f, -0.8f), new Vector3(0.75f, 0.02f, 2.8f), mat);
            Box(g, "HeadL", new Vector3(-0.65f, 0f, 1.0f), new Vector3(0.55f, 0.02f, 1.8f), mat, false, Quaternion.Euler(0f, 38f, 0f));
            Box(g, "HeadR", new Vector3(0.65f, 0f, 1.0f), new Vector3(0.55f, 0.02f, 1.8f), mat, false, Quaternion.Euler(0f, -38f, 0f));
        }

        // ============ DENSE ARCHITECTURAL DISTRICTS (SHARED MATERIALS, ZERO COLLIDERS, SAFE SETBACKS) ============

        void BuildCityAndIndustrialDistricts(Transform root)
        {
            var city = new GameObject("CityAndIndustrialDistricts").transform;
            city.SetParent(root, false);
            int count = 0;

            // Tight shared material palette for minimal WebGL draw-call / memory cost
            var mCream = MakeStd(new Color(0.95f, 0.93f, 0.87f), 0.18f);
            var mWhite = MakeStd(new Color(0.94f, 0.96f, 0.99f), 0.22f);
            var mSand = MakeStd(new Color(0.91f, 0.82f, 0.66f), 0.16f);
            var mCoral = MakeStd(new Color(0.88f, 0.48f, 0.36f), 0.20f);
            var mSage = MakeStd(new Color(0.68f, 0.80f, 0.72f), 0.18f);
            var mSky = MakeStd(new Color(0.66f, 0.80f, 0.92f), 0.26f);
            var mSlate = MakeStd(new Color(0.30f, 0.37f, 0.46f), 0.28f);
            var mRoofRed = MakeStd(new Color(0.74f, 0.28f, 0.22f), 0.20f);
            var mRoofBlue = MakeStd(new Color(0.18f, 0.38f, 0.64f), 0.28f);
            var mRoofTeal = MakeStd(new Color(0.10f, 0.48f, 0.44f), 0.28f);
            var mRoofGold = MakeStd(new Color(0.86f, 0.64f, 0.18f), 0.25f);
            var mGlass = MakeStd(new Color(0.32f, 0.62f, 0.86f), 0.82f, 0.18f);
            var mDoor = MakeStd(new Color(0.24f, 0.28f, 0.34f), 0.25f);
            var mAwningOrange = MakeStd(new Color(0.92f, 0.38f, 0.12f), 0.22f);
            var mAwningBlue = MakeStd(new Color(0.15f, 0.42f, 0.86f), 0.22f);

            var walls = new[] { mCream, mWhite, mSand, mCoral, mSage, mSky };
            var roofs = new[] { mRoofRed, mRoofBlue, mRoofTeal, mRoofGold, mSlate };

            int solidCount = 0;

            // Helper local builders (each building gets ONE clean static footprint BoxCollider, ZERO Rigidbodies!)
            void Office(float x, float z, float w, float d, int floors, float yaw, Material wall, Material roof, Material awning)
            {
                float h = floors * 3.8f + 1.2f;
                var g = new GameObject($"Office_{count++}").transform;
                g.SetParent(city, false);
                g.localPosition = new Vector3(x, 0f, z);
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Box(g, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wall, true); solidCount++;
                Box(g, "Cornice", new Vector3(0f, h + 0.45f, 0f), new Vector3(w + 0.9f, 0.9f, d + 0.9f), roof);
                Box(g, "Pent", new Vector3(-w * 0.18f, h + 1.8f, 0f), new Vector3(w * 0.42f, 1.9f, d * 0.45f), mSlate);
                // Ground-floor podium band for realistic setback streetwall
                Box(g, "Podium", new Vector3(0f, 1.7f, 0f), new Vector3(w + 0.6f, 3.4f, d + 0.6f), mCream);
                // Recessed tinted glass window bands per floor (front & back facades)
                for (int f = 1; f < floors; f++)
                {
                    float wy = f * 3.8f + 0.4f;
                    Box(g, $"WinF_{f}", new Vector3(0f, wy, d * 0.5f + 0.08f), new Vector3(w * 0.82f, 1.45f, 0.16f), mGlass);
                    Box(g, $"WinB_{f}", new Vector3(0f, wy, -d * 0.5f - 0.08f), new Vector3(w * 0.82f, 1.45f, 0.16f), mGlass);
                    Box(g, $"WinL_{f}", new Vector3(-w * 0.5f - 0.08f, wy, 0f), new Vector3(0.16f, 1.45f, d * 0.72f), mGlass);
                    Box(g, $"WinR_{f}", new Vector3(w * 0.5f + 0.08f, wy, 0f), new Vector3(0.16f, 1.45f, d * 0.72f), mGlass);
                }
                Box(g, "Awning", new Vector3(0f, 3.0f, d * 0.5f + 0.85f), new Vector3(w * 0.72f, 0.45f, 1.7f), awning);
                Box(g, "Door", new Vector3(0f, 1.35f, d * 0.5f + 0.36f), new Vector3(w * 0.28f, 2.7f, 0.16f), mDoor);
            }

            void Townhouse(float x, float z, float w, float d, int floors, float yaw, Material wall, Material roof, Material awning)
            {
                float h = floors * 3.4f + 0.8f;
                var g = new GameObject($"Townhouse_{count++}").transform;
                g.SetParent(city, false);
                g.localPosition = new Vector3(x, 0f, z);
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Box(g, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wall, true); solidCount++;
                // Sloped dual-pitch gable roof look using angled panels
                Box(g, "RoofL", new Vector3(0f, h + 1.15f, -d * 0.26f), new Vector3(w + 0.8f, 0.42f, d * 0.62f), roof, false, Quaternion.Euler(26f, 0f, 0f));
                Box(g, "RoofR", new Vector3(0f, h + 1.15f, d * 0.26f), new Vector3(w + 0.8f, 0.42f, d * 0.62f), roof, false, Quaternion.Euler(-26f, 0f, 0f));
                Box(g, "StoreAwning", new Vector3(0f, 2.8f, d * 0.5f + 0.75f), new Vector3(w * 0.84f, 0.35f, 1.5f), awning);
                for (int f = 1; f < floors; f++)
                {
                    float wy = f * 3.4f + 0.2f;
                    Box(g, $"WF1_{f}", new Vector3(-w * 0.24f, wy, d * 0.5f + 0.07f), new Vector3(w * 0.26f, 1.3f, 0.14f), mGlass);
                    Box(g, $"WF2_{f}", new Vector3(w * 0.24f, wy, d * 0.5f + 0.07f), new Vector3(w * 0.26f, 1.3f, 0.14f), mGlass);
                }
                Box(g, "Door", new Vector3(0f, 1.25f, d * 0.5f + 0.07f), new Vector3(w * 0.26f, 2.5f, 0.14f), mDoor);
            }

            void Warehouse(float x, float z, float w, float d, float h, float yaw, Material wall, Material roof)
            {
                var g = new GameObject($"Warehouse_{count++}").transform;
                g.SetParent(city, false);
                g.localPosition = new Vector3(x, 0f, z);
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Box(g, "Hall", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wall, true); solidCount++;
                Box(g, "Trim", new Vector3(0f, h - 0.5f, 0f), new Vector3(w + 0.3f, 0.85f, d + 0.3f), roof);
                Box(g, "RoofCap", new Vector3(0f, h + 0.65f, 0f), new Vector3(w * 0.88f, 0.8f, d * 0.88f), roof);
                // Loading dock roll-up doors
                int doors = Mathf.Max(2, Mathf.FloorToInt(w / 6.5f));
                for (int i = 0; i < doors; i++)
                {
                    float dx = Mathf.Lerp(-w * 0.34f, w * 0.34f, doors == 1 ? 0.5f : (float)i / (doors - 1));
                    Box(g, $"Dock_{i}", new Vector3(dx, 1.9f, d * 0.5f + 0.08f), new Vector3(3.2f, 3.8f, 0.16f), mDoor);
                }
                // Rooftop chiller units
                Cyl(g, "Chiller1", new Vector3(-w * 0.2f, h + 1.5f, 0f), new Vector3(1.8f, 1.0f, 1.8f), mSlate);
                Cyl(g, "Chiller2", new Vector3(w * 0.2f, h + 1.5f, 0f), new Vector3(1.8f, 1.0f, 1.8f), mSlate);
            }

            void SawtoothFactory(float x, float z, float w, float d, float h, float yaw, Material wall, Material roof)
            {
                var g = new GameObject($"Factory_{count++}").transform;
                g.SetParent(city, false);
                g.localPosition = new Vector3(x, 0f, z);
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Box(g, "Hall", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wall, true); solidCount++;
                for (int i = -1; i <= 1; i++)
                    Box(g, $"Saw_{i}", new Vector3(i * (w * 0.30f), h + 1.2f, 0f), new Vector3(w * 0.28f, 1.6f, d * 0.94f), roof, false, Quaternion.Euler(0f, 0f, -18f));
                Cyl(g, "Stack", new Vector3(w * 0.38f, h + 4.0f, -d * 0.30f), new Vector3(1.2f, 4.2f, 1.2f), mSlate);
                Box(g, "Dock", new Vector3(-w * 0.15f, 1.8f, d * 0.5f + 0.08f), new Vector3(4.2f, 3.6f, 0.16f), mDoor);
                Box(g, "Win", new Vector3(w * 0.24f, h * 0.55f, d * 0.5f + 0.08f), new Vector3(w * 0.36f, 1.8f, 0.16f), mGlass);
            }

            void AgroBarn(float x, float z, float w, float d, float h, float yaw, Material wall, Material roof, bool addSilo)
            {
                var g = new GameObject($"AgroBarn_{count++}").transform;
                g.SetParent(city, false);
                g.localPosition = new Vector3(x, 0f, z);
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Box(g, "Base", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wall, true); solidCount++;
                Box(g, "RoofL", new Vector3(0f, h + 1.35f, -d * 0.26f), new Vector3(w + 1.0f, 0.45f, d * 0.64f), roof, false, Quaternion.Euler(28f, 0f, 0f));
                Box(g, "RoofR", new Vector3(0f, h + 1.35f, d * 0.26f), new Vector3(w + 1.0f, 0.45f, d * 0.64f), roof, false, Quaternion.Euler(-28f, 0f, 0f));
                Box(g, "Gate", new Vector3(0f, 1.7f, d * 0.5f + 0.08f), new Vector3(3.4f, 3.4f, 0.16f), mDoor);
                if (addSilo)
                    Cyl(g, "Silo", new Vector3(w * 0.65f, h * 0.72f, -d * 0.1f), new Vector3(3.2f, h * 0.72f, 3.2f), mWhite);
            }

            // 1. CENTRAL DOWNTOWN WEST (x=-76..-22, z=-78..-32) — 12 varied offices & townhouses
            Office(-32f, -72f, 14f, 11f, 5, 0f, mWhite, mRoofBlue, mAwningBlue);
            Office(-54f, -72f, 15f, 12f, 4, 0f, mSky, mSlate, mAwningOrange);
            Office(-74f, -72f, 13f, 10f, 3, 90f, mCream, mRoofTeal, mAwningBlue);
            Townhouse(-30f, -52f, 11f, 9f, 3, 90f, mCoral, mRoofRed, mAwningOrange);
            Townhouse(-30f, -40.5f, 10f, 9f, 2, 90f, mSand, mRoofGold, mAwningBlue);
            Townhouse(-48f, -52f, 12f, 9f, 3, 0f, mSage, mRoofTeal, mAwningOrange);
            Townhouse(-48f, -36f, 12f, 9f, 2, 180f, mCream, mRoofRed, mAwningBlue);
            Townhouse(-68f, -52f, 12f, 9f, 3, 0f, mWhite, mRoofBlue, mAwningOrange);
            Townhouse(-68f, -36f, 11f, 9f, 2, 180f, mCoral, mSlate, mAwningBlue);

            // 2. CENTRAL DOWNTOWN EAST (x=+26..+82, z=-78..-32) — 12 varied offices & townhouses
            Office(34f, -72f, 14f, 11f, 5, 0f, mSky, mRoofBlue, mAwningOrange);
            Office(56f, -72f, 15f, 11f, 4, 0f, mCream, mRoofTeal, mAwningBlue);
            Office(78f, -72f, 13f, 11f, 3, -90f, mWhite, mSlate, mAwningOrange);
            Townhouse(32f, -52f, 11f, 9f, 3, -90f, mSand, mRoofRed, mAwningBlue);
            Townhouse(32f, -36f, 11f, 9f, 2, -90f, mSage, mRoofGold, mAwningOrange);
            Townhouse(52f, -52f, 12f, 9f, 3, 0f, mCoral, mRoofTeal, mAwningBlue);
            Townhouse(52f, -36f, 12f, 9f, 2, 180f, mWhite, mRoofBlue, mAwningOrange);
            Townhouse(74f, -52f, 12f, 9f, 3, 0f, mCream, mSlate, mAwningBlue);
            Townhouse(74f, -36f, 11f, 9f, 2, 180f, mSky, mRoofRed, mAwningOrange);

            // 3. SOUTH TRADE BOULEVARD SKYLINE (z=-136..-128, flanking HQ & Bank & East) — 14 buildings
            float[] southX = { -196f, -172f, -148f, -124f, -74f, -50f, -26f, 54f, 78f, 102f, 132f, 156f, 182f, 206f };
            for (int i = 0; i < southX.Length; i++)
            {
                float sx = southX[i];
                if (i % 3 == 0) Office(sx, -134f, 15f, 12f, 3 + (i % 4), 0f, walls[i % walls.Length], roofs[i % roofs.Length], i % 2 == 0 ? mAwningBlue : mAwningOrange);
                else Townhouse(sx, -132f, 13f, 10f, 2 + (i % 2), 0f, walls[(i + 2) % walls.Length], roofs[(i + 1) % roofs.Length], i % 2 == 0 ? mAwningOrange : mAwningBlue);
            }

            // 4. WEST COLD-CHAIN & LOGISTICS DISTRICT (x=-160..-116, z=-78..-32) — 6 warehouses/factories
            Warehouse(-148f, -74f, 18f, 12f, 6.2f, 0f, mWhite, mRoofTeal);
            Warehouse(-124f, -56f, 16f, 11f, 5.8f, 90f, mSky, mRoofBlue);
            SawtoothFactory(-150f, -44f, 19f, 13f, 5.5f, 0f, mCream, mSlate);
            Townhouse(-126f, -34f, 12f, 9f, 2, 180f, mSage, mRoofGold, mAwningBlue);
            Warehouse(-152f, -24f, 15f, 9f, 4.8f, 0f, mWhite, mRoofTeal);

            // 5. AGRO-ZONE A & B VILLAGES (outer flanks of both agro highways) — 10 barns & cottages
            AgroBarn(-216f, -78f, 14f, 10f, 4.8f, 90f, mCream, mRoofRed, true);
            AgroBarn(-218f, -56f, 13f, 9f, 4.4f, 90f, mSand, mRoofGold, false);
            Townhouse(-216f, -32f, 11f, 9f, 2, 90f, mSage, mRoofRed, mAwningOrange);
            AgroBarn(-218f, -14f, 14f, 9f, 4.6f, 90f, mWhite, mRoofTeal, true);

            AgroBarn(212f, -80f, 14f, 10f, 4.8f, -90f, mCream, mRoofRed, true);
            AgroBarn(214f, -58f, 13f, 9f, 4.5f, -90f, mWhite, mRoofGold, false);
            Townhouse(214f, -34f, 11f, 9f, 2, -90f, mCoral, mRoofBlue, mAwningBlue);
            AgroBarn(214f, -14f, 14f, 9f, 4.6f, -90f, mSand, mRoofTeal, true);

            // 6. EAST AGRO-TRADE STRIP (x=+124..+156, z=-78..-32) — 5 buildings
            Warehouse(142f, -74f, 17f, 11f, 5.6f, 0f, mWhite, mRoofGold);
            SawtoothFactory(142f, -52f, 18f, 12f, 5.2f, 180f, mCream, mRoofTeal);
            Townhouse(140f, -34f, 12f, 9f, 2, 180f, mCoral, mRoofRed, mAwningOrange);

            // 7. NORTHERN INDUSTRIAL CUSTOMS & PORT BELTS (z=+74..+96, flanking both ports!) — 14 buildings
            // NW Industrial belt (toward Seaport A)
            Warehouse(-52f, 84f, 20f, 13f, 6.6f, 0f, mWhite, mRoofBlue);
            SawtoothFactory(-76f, 84f, 16f, 12f, 5.8f, 0f, mCream, mSlate);
            Warehouse(-124f, 74f, 18f, 11f, 5.8f, 0f, mSky, mRoofTeal);
            Office(-154f, 74f, 14f, 10f, 4, 0f, mWhite, mRoofBlue, mAwningOrange);
            Townhouse(-34f, 92f, 12f, 9f, 3, 180f, mSand, mRoofRed, mAwningBlue);
            Warehouse(-64f, 98f, 16f, 9f, 5.2f, 180f, mCream, mRoofTeal);

            // NE Logistics & Border Trade belt (toward Land Port B)
            Warehouse(56f, 84f, 20f, 13f, 6.4f, 0f, mWhite, mRoofTeal);
            SawtoothFactory(80f, 84f, 16f, 12f, 5.8f, 0f, mSand, mRoofBlue);
            Office(130f, 76f, 15f, 11f, 4, 0f, mSky, mRoofBlue, mAwningOrange);
            Townhouse(158f, 76f, 12f, 9f, 3, 0f, mCoral, mRoofRed, mAwningBlue);
            Townhouse(38f, 94f, 12f, 9f, 3, 180f, mSage, mRoofGold, mAwningBlue);
            Warehouse(70f, 98f, 16f, 9f, 5.0f, 180f, mWhite, mRoofBlue);

            TotalBuildingCount = count;
            TotalSolidBuildingColliders = solidCount;
            Debug.Log($"R7_BUILDINGS_PLACED: {count} SOLID_COLLIDERS: {solidCount} SIGNALS: {Town.SignalMastCount} STALLS: {Town.MarketStallCount} PEDS: {Town.PedestrianCount}");
        }

        void PopulateFarmBlock(Transform root, Vector3 center, int cols, int rows)
        {
            var soil = MakeStd(new Color(0.46f, 0.56f, 0.30f));
            var house = MakeStd(new Color(0.93f, 0.89f, 0.80f));
            var roof = MakeStd(new Color(0.76f, 0.34f, 0.18f));
            for (int r = 0; r < rows; r++)
                Box(root, "Crop", center + new Vector3(0f, 0.12f, (r - (rows - 1) * 0.5f) * 16f), new Vector3(cols * 14f, 0.24f, 5.2f), soil);
            Box(root, "Cottage", center + new Vector3(-12f, 2.1f, -14f), new Vector3(7.5f, 4.2f, 6.2f), house, true);
            Box(root, "CRoof", center + new Vector3(-12f, 4.6f, -14f), new Vector3(8.5f, 0.9f, 7.2f), roof);
            BuildDurianTree(root, center + new Vector3(10f, 0f, 14f), 0.78f);
        }

        void PopulateLogisticsYard(Transform root, Vector3 center)
        {
            var wh = MakeStd(new Color(0.86f, 0.88f, 0.90f));
            var roof = MakeStd(new Color(0.24f, 0.38f, 0.50f));
            Box(root, "Wh", center + new Vector3(0f, 3.5f, 0f), new Vector3(32f, 7f, 16f), wh, true);
            Box(root, "WhRoof", center + new Vector3(0f, 7.4f, 0f), new Vector3(33.4f, 0.9f, 17.4f), roof);
            BuildMiniTruck(root, center + new Vector3(22f, 0f, -4f), Quaternion.Euler(0f, 90f, 0f), new Color(0.92f, 0.68f, 0.14f));
        }

        static Mesh CreatePeakMesh(int sides)
        {
            var m = new Mesh { name = "PeakR7" };
            var v = new List<Vector3>(); var tr = new List<int>();
            Vector3 apex = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                float r0 = (i % 2 == 0) ? 1.05f : 0.82f, r1 = ((i + 1) % 2 == 0) ? 1.05f : 0.82f;
                int ix = v.Count;
                v.Add(apex);
                v.Add(new Vector3(Mathf.Cos(a1) * r1, 0f, Mathf.Sin(a1) * r1));
                v.Add(new Vector3(Mathf.Cos(a0) * r0, 0f, Mathf.Sin(a0) * r0));
                tr.Add(ix); tr.Add(ix + 1); tr.Add(ix + 2);
            }
            m.SetVertices(v); m.SetTriangles(tr, 0); m.RecalculateNormals();
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in _mats) if (m != null) Destroy(m);
            _mats.Clear();
        }
    }

    public sealed class PortTripR7Trigger : MonoBehaviour
    {
        public R7HubId Hub;
        public System.Action<R7HubId> OnTruckEntered;
        public System.Action<R7HubId> OnTruckExited;
        readonly HashSet<Collider> _inside = new HashSet<Collider>();

        static bool IsRigCollider(Collider other)
        {
            return other != null && other.enabled && other.gameObject.activeInHierarchy && (other.GetComponentInParent<PortTripTruckController>() != null || other.GetComponentInParent<PortTripTrailerMarker>() != null);
        }

        void OnEnable() { ReconcileOverlaps(); }
        void FixedUpdate() { if (_inside.Count > 0) ReconcileOverlaps(); }

        public void ResetOverlaps()
        {
            bool wasOccupied = _inside.Count > 0;
            _inside.Clear();
            if (wasOccupied) OnTruckExited?.Invoke(Hub);
        }

        public void ReconcileOverlaps()
        {
            var trigger = GetComponent<Collider>();
            if (trigger == null || !trigger.enabled || !gameObject.activeInHierarchy) { ResetOverlaps(); return; }
            Bounds bounds = trigger.bounds;
            Collider[] hits = Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
            var next = new HashSet<Collider>();
            foreach (var hit in hits)
                if (hit != trigger && IsRigCollider(hit) && bounds.Intersects(hit.bounds)) next.Add(hit);
            bool wasEmpty = _inside.Count == 0;
            bool nowEmpty = next.Count == 0;
            _inside.Clear();
            foreach (var hit in next) _inside.Add(hit);
            if (wasEmpty && !nowEmpty) OnTruckEntered?.Invoke(Hub);
            else if (!wasEmpty && nowEmpty) OnTruckExited?.Invoke(Hub);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!IsRigCollider(other)) return;
            bool wasEmpty = _inside.Count == 0;
            _inside.Add(other);
            if (wasEmpty) OnTruckEntered?.Invoke(Hub);
        }

        void OnTriggerExit(Collider other)
        {
            if (!IsRigCollider(other)) return;
            _inside.Remove(other);
            if (_inside.Count == 0) OnTruckExited?.Invoke(Hub);
        }
    }
}

using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Modular Harbor Town urban systems attached by PortTripR7WorldBuilder:
    /// - Continuous sidewalks with flush lowered curbs at loading bays
    /// - Zebra crosswalks & thick stop bars at signalized intersections
    /// - Real 3-phase Red/Yellow/Green traffic light gantries driven by PortTripSignalController
    /// - Durian/fresh-fruit market street lining Central Avenue toward Packing & QC
    /// - Smart right-hand lane ambient vehicles obeying signals & headway spacing (no deadlock!)
    /// - Safe sidewalk pedestrians & idle waving market vendors
    /// - Orchard gateways, harbor lighthouse & border tower landmarks
    /// </summary>
    public sealed class PortTripR7HarborTown
    {
        public PortTripSignalController Signals { get; } = new PortTripSignalController();
        public int SignalMastCount { get; private set; }
        public int MarketStallCount { get; private set; }
        public int PedestrianCount { get; private set; }
        public int AmbientVehicleCount => _vehicles.Count;
        public int AmbientStoppedAtRedCount { get; private set; }
        public Vector3 FirstVehiclePos => _vehicles.Count > 0 && _vehicles[0].Tf != null ? _vehicles[0].Tf.position : Vector3.zero;

        struct SignalLampGroup
        {
            public int IntersectionIdx;
            public bool IsNorthSouth;
            public Renderer Red, Yellow, Green;
        }

        struct SmartVehicle
        {
            public Transform Tf;
            public Vector3[] Waypoints;
            public int SegIdx;
            public float SegDist;
            public float Speed;
            public float MaxSpeed;
            public float WaitTimer;
            public bool StoppedAtRed;
        }

        struct SidewalkWalker
        {
            public Transform Tf;
            public Vector3 A, B;
            public float Speed;
            public float Phase;
            public bool IsStaticVendor;
            public Transform RightArm;
        }

        readonly List<SignalLampGroup> _signalLamps = new List<SignalLampGroup>();
        readonly List<SmartVehicle> _vehicles = new List<SmartVehicle>();
        readonly List<SidewalkWalker> _walkers = new List<SidewalkWalker>();

        Material _lampOffR, _lampOffY, _lampOffG;
        Material _lampOnR, _lampOnY, _lampOnG;
        Material _contactShadowMat;

        public Material ContactShadowMat => _contactShadowMat;

        public void InitMaterials(
            System.Func<Color, float, float, Texture2D, Vector2?, Material> makeStd,
            System.Func<Color, float, Material> makeEmissive)
        {
            _lampOffR = makeStd(new Color(0.26f, 0.12f, 0.12f), 0.25f, 0f, null, null);
            _lampOffY = makeStd(new Color(0.28f, 0.24f, 0.10f), 0.25f, 0f, null, null);
            _lampOffG = makeStd(new Color(0.10f, 0.24f, 0.14f), 0.25f, 0f, null, null);

            _lampOnR = makeEmissive(new Color(1.0f, 0.18f, 0.14f), 1.65f);
            _lampOnY = makeEmissive(new Color(1.0f, 0.80f, 0.12f), 1.55f);
            _lampOnG = makeEmissive(new Color(0.14f, 0.96f, 0.42f), 1.60f);

            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            _contactShadowMat = new Material(sh)
            {
                mainTexture = PortTripTextures.CreateContactShadowTex(),
                color = new Color(0f, 0f, 0f, 0.36f)
            };
        }

        public void AddContactShadow(Transform parent, Vector3 localPos, float sx, float sz)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "ContactShadow";
            var c = q.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(localPos.x, 0.055f, localPos.z);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(sx, sz, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = _contactShadowMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void BuildSidewalksAndCrossings(
            Transform root,
            Material sidewalkMat,
            Material curbMat,
            Material paintMat)
        {
            var swRoot = new GameObject("SidewalksAndCrossings").transform;
            swRoot.SetParent(root, false);

            // Helper: raised sidewalk strip (visual only, flush edges avoid snagging wheels)
            void Sidewalk(float cx, float cz, float sx, float sz)
            {
                MakeBox(swRoot, "SW", new Vector3(cx, 0.09f, cz), new Vector3(sx, 0.18f, sz), sidewalkMat, false);
                MakeBox(swRoot, "Curb", new Vector3(cx, 0.045f, cz), new Vector3(sx + 0.18f, 0.09f, sz + 0.18f), curbMat, false);
            }

            // 1. South Trade Highway (z = -100, road edges at -107 and -93)
            // Clipped cleanly around intersections x = -95 (Bank), 0 (HQ), 105 (E_S)
            (float x0, float x1)[] southSegs = { (-172f, -104f), (-86f, -9f), (9f, 96f), (114f, 166f) };
            foreach (var (x0, x1) in southSegs)
            {
                float len = x1 - x0;
                float cx = (x0 + x1) * 0.5f;
                Sidewalk(cx, -91.4f, len, 3.2f);
                // Keep HQ / Bank south curb lowered across loading bays (-106..-84 and -10..10)
                Sidewalk(cx, -108.6f, len, 3.2f);
            }

            // 2. Central Avenue Market Corridor (x = 0, z = -100 .. -10, road edges ±7)
            Sidewalk(-8.6f, -55f, 3.2f, 70f);
            Sidewalk(8.6f, -55f, 3.2f, 70f);

            // 3. Mid-South Processing Highway (z = -10, road edges -17 and -3)
            (float x0, float x1)[] midSegs = { (-172f, -104f), (-86f, -34f), (9f, 96f), (114f, 166f) };
            foreach (var (x0, x1) in midSegs)
            {
                float len = x1 - x0;
                float cx = (x0 + x1) * 0.5f;
                Sidewalk(cx, -1.4f, len, 3.2f);
                Sidewalk(cx, -18.6f, len, 3.2f);
            }

            // 4. North Bank Customs Highway (z = 55, road edges 48 and 62)
            Sidewalk(-51f, 63.6f, 70f, 3.2f);
            Sidewalk(69f, 63.6f, 54f, 3.2f); // starts east of Customs bay (+14..+32 -> lowered curb!)
            Sidewalk(-51f, 46.4f, 70f, 3.2f);
            Sidewalk(52f, 46.4f, 84f, 3.2f);

            // 5. Far North Port / Border Corridor (z = 115, road edges 108 and 122)
            (float x0, float x1)[] northSegs = { (-172f, -104f), (-86f, -9f), (9f, 96f), (114f, 174f) };
            foreach (var (x0, x1) in northSegs)
            {
                float len = x1 - x0;
                float cx = (x0 + x1) * 0.5f;
                Sidewalk(cx, 123.6f, len, 3.2f);
                Sidewalk(cx, 106.4f, len, 3.2f);
            }

            // 6. Bank-to-North Spine (x = -95) & East Spine (x = 105)
            Sidewalk(-103.6f, -55f, 3.2f, 70f);
            Sidewalk(-86.4f, -55f, 3.2f, 70f);
            Sidewalk(96.4f, -55f, 3.2f, 70f);
            Sidewalk(113.6f, -55f, 3.2f, 70f);

            // 7. Lowered concrete driveway aprons bridging every off-road hub bay flush to road edge
            R7HubId[] bayHubs = { R7HubId.HQ, R7HubId.Bank, R7HubId.AgroA, R7HubId.AgroB, R7HubId.Packing, R7HubId.Customs };
            foreach (var h in bayHubs)
            {
                var bay = PortTripR7RoadGraph.GetHubBay(h);
                MakeBox(swRoot, $"BayApron_{h}", new Vector3(bay.CenterX, 0.032f, bay.CenterZ), new Vector3(bay.SizeX + 2.2f, 0.04f, bay.SizeZ + 2.2f), curbMat, false);
            }

            // 8. Zebra crosswalks + thick white stop bars at all 4 signalized intersections
            float stopOff = PortTripSignalController.StopLineOffsetFromCenter;
            for (int i = 0; i < Signals.Intersections.Count; i++)
            {
                var d = Signals.Intersections[i];
                bool hasSouth = d.Id != "HQ" && d.Id != "BANK";
                // East & West approaches
                DrawCrosswalk(swRoot, d.X - 7.8f, d.Z, northSouthStripes: false, paintMat);
                DrawCrosswalk(swRoot, d.X + 7.8f, d.Z, northSouthStripes: false, paintMat);
                MakeBox(swRoot, $"StopW_{d.Id}", new Vector3(d.X - stopOff, 0.052f, d.Z - 3.2f), new Vector3(0.7f, 0.02f, 6.2f), paintMat, false);
                MakeBox(swRoot, $"StopE_{d.Id}", new Vector3(d.X + stopOff, 0.052f, d.Z + 3.2f), new Vector3(0.7f, 0.02f, 6.2f), paintMat, false);

                // North approach
                DrawCrosswalk(swRoot, d.X, d.Z + 7.8f, northSouthStripes: true, paintMat);
                MakeBox(swRoot, $"StopN_{d.Id}", new Vector3(d.X - 3.2f, 0.052f, d.Z + stopOff), new Vector3(6.2f, 0.02f, 0.7f), paintMat, false);

                // South approach (skip where HQ/Bank bay sits directly south)
                if (hasSouth)
                {
                    DrawCrosswalk(swRoot, d.X, d.Z - 7.8f, northSouthStripes: true, paintMat);
                    MakeBox(swRoot, $"StopS_{d.Id}", new Vector3(d.X + 3.2f, 0.052f, d.Z - stopOff), new Vector3(6.2f, 0.02f, 0.7f), paintMat, false);
                }
            }
        }

        static void DrawCrosswalk(Transform p, float cx, float cz, bool northSouthStripes, Material paintMat)
        {
            for (int k = -2; k <= 2; k++)
            {
                if (northSouthStripes)
                    MakeBox(p, "Zebra", new Vector3(cx + k * 2.4f, 0.050f, cz), new Vector3(1.15f, 0.02f, 3.0f), paintMat, false);
                else
                    MakeBox(p, "Zebra", new Vector3(cx, 0.050f, cz + k * 2.4f), new Vector3(3.0f, 0.02f, 1.15f), paintMat, false);
            }
        }

        public void BuildTrafficSignals(Transform root, Material poleMat, Material housingMat)
        {
            var sigRoot = new GameObject("TrafficSignals").transform;
            sigRoot.SetParent(root, false);
            int masts = 0;

            for (int i = 0; i < Signals.Intersections.Count; i++)
            {
                var d = Signals.Intersections[i];
                // Far-right corner poles strictly outside 14m driving lanes (±8.8m)
                // NE corner faces Southbound (NS) and Westbound (EW); SW corner faces Northbound (NS) and Eastbound (EW)
                BuildCornerSignalMast(sigRoot, i, new Vector3(d.X + 8.8f, 0f, d.Z + 8.8f), true, -1f, poleMat, housingMat);
                BuildCornerSignalMast(sigRoot, i, new Vector3(d.X - 8.8f, 0f, d.Z - 8.8f), true, 1f, poleMat, housingMat);
                BuildCornerSignalMast(sigRoot, i, new Vector3(d.X + 8.8f, 0f, d.Z - 8.8f), false, -1f, poleMat, housingMat);
                BuildCornerSignalMast(sigRoot, i, new Vector3(d.X - 8.8f, 0f, d.Z + 8.8f), false, 1f, poleMat, housingMat);
                masts += 4;
            }
            SignalMastCount = masts;
            ApplySignalVisuals();
        }

        void BuildCornerSignalMast(Transform parent, int intIdx, Vector3 pos, bool isNs, float armDir, Material poleMat, Material housingMat)
        {
            var m = new GameObject($"SigMast_{intIdx}_{(isNs ? "NS" : "EW")}").transform;
            m.SetParent(parent, false);
            m.localPosition = pos;
            MakeCyl(m, "Pole", new Vector3(0f, 3.2f, 0f), new Vector3(0.30f, 3.2f, 0.30f), poleMat);

            // Short cantilever arm pointing toward the lane (high enough = 6.1m so truck & camera clear easily!)
            Vector3 armOffset = isNs ? new Vector3(armDir * 1.4f, 6.1f, 0f) : new Vector3(0f, 6.1f, armDir * 1.4f);
            Vector3 armScale = isNs ? new Vector3(2.8f, 0.24f, 0.24f) : new Vector3(0.24f, 0.24f, 2.8f);
            MakeBox(m, "Arm", armOffset, armScale, poleMat, false);

            Vector3 headPos = isNs ? new Vector3(armDir * 2.4f, 5.8f, 0f) : new Vector3(0f, 5.8f, armDir * 2.4f);
            var head = new GameObject("Head").transform;
            head.SetParent(m, false);
            head.localPosition = headPos;
            head.localRotation = isNs ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            MakeBox(head, "Box", Vector3.zero, new Vector3(0.82f, 2.35f, 0.65f), housingMat, false);
            // Double-sided lenses so approaching drivers see clearly from either end of the axis!
            var rF = MakeSphere(head, "RF", new Vector3(0f, 0.68f, 0.34f), Vector3.one * 0.50f, _lampOffR).GetComponent<Renderer>();
            var yF = MakeSphere(head, "YF", new Vector3(0f, 0.0f, 0.34f), Vector3.one * 0.50f, _lampOffY).GetComponent<Renderer>();
            var gF = MakeSphere(head, "GF", new Vector3(0f, -0.68f, 0.34f), Vector3.one * 0.50f, _lampOffG).GetComponent<Renderer>();
            var rB = MakeSphere(head, "RB", new Vector3(0f, 0.68f, -0.34f), Vector3.one * 0.50f, _lampOffR).GetComponent<Renderer>();
            var yB = MakeSphere(head, "YB", new Vector3(0f, 0.0f, -0.34f), Vector3.one * 0.50f, _lampOffY).GetComponent<Renderer>();
            var gB = MakeSphere(head, "GB", new Vector3(0f, -0.68f, -0.34f), Vector3.one * 0.50f, _lampOffG).GetComponent<Renderer>();

            _signalLamps.Add(new SignalLampGroup { IntersectionIdx = intIdx, IsNorthSouth = isNs, Red = rF, Yellow = yF, Green = gF });
            _signalLamps.Add(new SignalLampGroup { IntersectionIdx = intIdx, IsNorthSouth = isNs, Red = rB, Yellow = yB, Green = gB });
        }

        public void BuildDurianMarketStreet(
            Transform root,
            Material woodMat,
            Material creamMat,
            Material durianMat,
            Material crateMat,
            Material slateMat,
            Material awningEmerald,
            Material awningAmber,
            Material awningCoral,
            Material parkLineMat,
            Material skinMat,
            System.Func<Color, float, float, Texture2D, Vector2?, Material> makeStd,
            System.Action<Transform, Vector3, Quaternion, Color> buildMiniVan,
            System.Action<Transform, string, Vector3, Vector3, TMP_FontAsset, Color, float, Color> createSign,
            TMP_FontAsset uiFont)
        {
            var mRoot = new GameObject("DurianMarketStreet").transform;
            mRoot.SetParent(root, false);

            Material[] awnings = { awningEmerald, awningAmber, awningCoral };
            Color[] vestColors =
            {
                new Color(0.95f, 0.44f, 0.16f),
                new Color(0.14f, 0.66f, 0.46f),
                new Color(0.92f, 0.72f, 0.12f),
                new Color(0.22f, 0.52f, 0.86f)
            };

            int stalls = 0;
            // Two lush rows of market stalls lining Central Avenue sidewalks (z = -80 .. -28, clear of HQ & Pack corners!)
            float[] zs = { -78f, -68f, -58f, -48f, -38f };
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 13.6f; // Behind sidewalk (road edge ±7, sidewalk ±7..±10.2, stalls at ±13.6!)
                float yaw = side < 0 ? 90f : -90f;
                for (int i = 0; i < zs.Length; i++)
                {
                    var st = new GameObject($"MarketStall_{side}_{i}").transform;
                    st.SetParent(mRoot, false);
                    st.localPosition = new Vector3(sx, 0f, zs[i]);
                    st.localRotation = Quaternion.Euler(0f, yaw, 0f);

                    var awn = awnings[(i + (side > 0 ? 1 : 0)) % awnings.Length];
                    // Counter table + back wall frame (v8: static solid colliders cover full booth + counter + fruit crates!)
                    MakeBox(st, "Booth", new Vector3(0f, 1.35f, -0.6f), new Vector3(6.2f, 2.7f, 2.8f), creamMat, true);
                    MakeBox(st, "Counter", new Vector3(0f, 0.58f, 1.15f), new Vector3(5.8f, 1.16f, 1.0f), woodMat, true);
                    var crateGuard = MakeBox(st, "CrateGuard", new Vector3(0f, 0.65f, 1.95f), new Vector3(5.4f, 1.3f, 1.15f), woodMat, true);
                    crateGuard.GetComponent<Renderer>().enabled = false;
                    // Tilted striped canopy awning overhanging vendor front
                    MakeBox(st, "Canopy", new Vector3(0f, 3.05f, 0.4f), new Vector3(6.8f, 0.24f, 4.2f), awn, false, Quaternion.Euler(14f, 0f, 0f));
                    MakeCyl(st, "PostL", new Vector3(-2.85f, 1.45f, 1.85f), new Vector3(0.14f, 1.45f, 0.14f), slateMat);
                    MakeCyl(st, "PostR", new Vector3(2.85f, 1.45f, 1.85f), new Vector3(0.14f, 1.45f, 0.14f), slateMat);

                    // Fruit crates & golden durian mounds on display!
                    for (int k = -1; k <= 1; k++)
                    {
                        MakeBox(st, $"Crate_{k}", new Vector3(k * 1.75f, 0.55f, 1.95f), new Vector3(1.15f, 0.90f, 0.95f), crateMat, false);
                        MakeSphere(st, $"Fruit_{k}", new Vector3(k * 1.75f, 1.12f, 1.95f), new Vector3(0.58f, 0.48f, 0.58f), durianMat);
                    }
                    AddContactShadow(st, new Vector3(0f, 0f, 0.3f), 7.2f, 4.6f);

                    // Vendor standing safely behind sidewalk edge inside stall
                    var vendor = BuildWalkerTransform(mRoot, new Vector3(sx - side * 2.8f, 0f, zs[i]), Quaternion.Euler(0f, yaw, 0f), skinMat, makeStd(vestColors[(i + (side > 0 ? 2 : 0)) % vestColors.Length], 0.2f, 0f, null, null), out Transform armR);
                    _walkers.Add(new SidewalkWalker { Tf = vendor, A = vendor.position, B = vendor.position, Speed = 0f, Phase = i * 1.1f + side, IsStaticVendor = true, RightArm = armR });
                    PedestrianCount++;
                    stalls++;
                }
            }
            MarketStallCount = stalls;

            // Marked off-road delivery parking bays at South end of Market Street (no random lawn parking!)
            MakeBox(mRoot, "MarketParkPad", new Vector3(17.5f, 0.035f, -84f), new Vector3(11.0f, 0.05f, 7.2f), slateMat, false);
            MakeBox(mRoot, "ParkLineL", new Vector3(14.0f, 0.065f, -84f), new Vector3(0.18f, 0.02f, 6.2f), parkLineMat, false);
            MakeBox(mRoot, "ParkLineR", new Vector3(21.0f, 0.065f, -84f), new Vector3(0.18f, 0.02f, 6.2f), parkLineMat, false);
            buildMiniVan(mRoot, new Vector3(17.5f, 0f, -84f), Quaternion.Euler(0f, -90f, 0f), new Color(0.95f, 0.96f, 0.98f));
            AddContactShadow(mRoot, new Vector3(17.5f, 0f, -84f), 3.0f, 5.8f);

            // Overhead market gateway arch on Central Avenue (clearance height 8.6m — zero camera block!)
            MakeBox(mRoot, "MarketArchL", new Vector3(-9.2f, 4.3f, -83.5f), new Vector3(0.9f, 8.6f, 0.9f), awningEmerald, true);
            MakeBox(mRoot, "MarketArchR", new Vector3(9.2f, 4.3f, -83.5f), new Vector3(0.9f, 8.6f, 0.9f), awningEmerald, true);
            MakeBox(mRoot, "MarketArchTop", new Vector3(0f, 8.4f, -83.5f), new Vector3(19.4f, 1.3f, 1.1f), awningAmber, false);
            createSign(mRoot, "market_sign", new Vector3(0f, 10.6f, -83.5f), new Vector3(0f, 8.4f, -83.5f), uiFont, Color.white, 5.8f, new Color(0.08f, 0.44f, 0.30f));

            // Strolling sidewalk pedestrians strictly on raised sidewalks (NEVER on driving lanes!)
            (Vector3 a, Vector3 b, float spd)[] routes =
            {
                (new Vector3(-8.6f, 0.18f, -82f), new Vector3(-8.6f, 0.18f, -30f), 1.45f),
                (new Vector3( 8.6f, 0.18f, -30f), new Vector3( 8.6f, 0.18f, -82f), 1.35f),
                (new Vector3(-78f, 0.18f, -91.4f), new Vector3(-18f, 0.18f, -91.4f), 1.55f),
                (new Vector3( 18f, 0.18f, -91.4f), new Vector3( 82f, 0.18f, -91.4f), 1.40f),
                (new Vector3(-80f, 0.18f, -108.6f), new Vector3(-22f, 0.18f, -108.6f), 1.30f),
                (new Vector3(-80f, 0.18f,  63.6f), new Vector3(-18f, 0.18f,  63.6f), 1.35f),
                (new Vector3( 40f, 0.18f,  63.6f), new Vector3( 90f, 0.18f,  63.6f), 1.45f),
                (new Vector3(-80f, 0.18f, 123.6f), new Vector3(-18f, 0.18f, 123.6f), 1.30f),
            };
            for (int i = 0; i < routes.Length; i++)
            {
                var (a, b, spd) = routes[i];
                var wk = BuildWalkerTransform(mRoot, a, Quaternion.LookRotation((b - a).normalized, Vector3.up), skinMat, makeStd(vestColors[i % vestColors.Length], 0.2f, 0f, null, null), out Transform armR);
                _walkers.Add(new SidewalkWalker { Tf = wk, A = a, B = b, Speed = spd, Phase = i * 0.7f, IsStaticVendor = false, RightArm = armR });
                PedestrianCount++;
            }
        }

        public void BuildSmartAmbientTraffic(
            Transform root,
            System.Func<Transform, Vector3, Quaternion, Color, GameObject> buildMiniTruck)
        {
            var tfRoot = new GameObject("SmartAmbientTraffic").transform;
            tfRoot.SetParent(root, false);

            // Strict RIGHT-HAND lane offset (+3.2m right of travel direction!)
            // Loop 1 (Clockwise inner west trade loop: HQ -> BANK -> W_M -> PACK -> HQ)
            Vector3[] loopWest =
            {
                new Vector3(-91.8f, 0f, -96.8f), // BANK heading West along South Hwy (right lane = -96.8) -> wait heading East is z=-103.2!
                // Let's trace CCW for clean right-hand turns staying on outer lane:
                // South Hwy going East: z = -103.2 | Central Ave going North: x = +3.2 | Mid Hwy going West: z = -6.8 | Bank Spine going South: x = -98.2
                new Vector3(-98.2f, 0f, -103.2f),
                new Vector3(  3.2f, 0f, -103.2f),
                new Vector3(  3.2f, 0f,   -6.8f),
                new Vector3(-98.2f, 0f,   -6.8f),
            };
            // Loop 2 (v8 CCW East trade loop): South Eastbound z=-103.2 | East Northbound x=+108.2 | Mid Westbound z=-6.8 | Central Southbound x=-3.2
            Vector3[] loopEast =
            {
                new Vector3( -3.2f, 0f, -103.2f),
                new Vector3(108.2f, 0f, -103.2f),
                new Vector3(108.2f, 0f,   -6.8f),
                new Vector3( -3.2f, 0f,   -6.8f),
            };
            // Loop 3 (Outer harbor express loop CCW: Bank -> E_S -> E_N -> W_N -> Bank)
            Vector3[] loopHarbor =
            {
                new Vector3(-98.2f, 0f, -103.2f),
                new Vector3(108.2f, 0f, -103.2f),
                new Vector3(108.2f, 0f,  118.2f),
                new Vector3(-98.2f, 0f,  118.2f),
            };

            Color[] colors =
            {
                new Color(0.92f, 0.68f, 0.14f),
                new Color(0.16f, 0.54f, 0.74f),
                new Color(0.86f, 0.36f, 0.24f),
                new Color(0.18f, 0.64f, 0.44f),
                new Color(0.94f, 0.95f, 0.98f)
            };

            // 5 spread-out ambient trucks on separate loops/segments (zero initial collision!)
            AddVehicle(tfRoot, buildMiniTruck, loopWest, 0, 18f, 10.5f, colors[0]);
            AddVehicle(tfRoot, buildMiniTruck, loopWest, 2, 20f, 10.0f, colors[1]);
            AddVehicle(tfRoot, buildMiniTruck, loopEast, 1, 22f, 11.0f, colors[2]);
            AddVehicle(tfRoot, buildMiniTruck, loopHarbor, 0, 45f, 12.0f, colors[3]);
            AddVehicle(tfRoot, buildMiniTruck, loopHarbor, 2, 48f, 11.5f, colors[4]);
        }

        void AddVehicle(
            Transform parent,
            System.Func<Transform, Vector3, Quaternion, Color, GameObject> buildMiniTruck,
            Vector3[] wps, int startSeg, float startDist, float maxSpd, Color col)
        {
            Vector3 a = wps[startSeg];
            Vector3 b = wps[(startSeg + 1) % wps.Length];
            Vector3 dir = (b - a).normalized;
            Vector3 pos = a + dir * Mathf.Min(startDist, Vector3.Distance(a, b) * 0.8f);
            var go = buildMiniTruck(parent, pos, Quaternion.LookRotation(dir, Vector3.up), col);
            go.name = $"AmbientTruck_{_vehicles.Count}";
            AddContactShadow(go.transform, Vector3.zero, 2.8f, 5.4f);
            _vehicles.Add(new SmartVehicle
            {
                Tf = go.transform,
                Waypoints = wps,
                SegIdx = startSeg,
                SegDist = startDist,
                Speed = maxSpd * 0.8f,
                MaxSpeed = maxSpd
            });
        }

        public void UpdateSystems(float dt, float animTime)
        {
            if (dt <= 0f) return;

            Signals.Update(dt);
            ApplySignalVisuals();

            int stoppedRed = 0;
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var v = _vehicles[i];
                if (v.Tf == null) continue;

                Vector3 a = v.Waypoints[v.SegIdx];
                Vector3 b = v.Waypoints[(v.SegIdx + 1) % v.Waypoints.Length];
                float segLen = Mathf.Max(0.1f, Vector3.Distance(a, b));
                Vector3 dir = (b - a) / segLen;
                Vector3 pos = v.Tf.localPosition;

                bool stopForSignal = Signals.ShouldAmbientVehicleStop(pos.x, pos.z, dir.x, dir.z, v.Speed, 18.0f);
                bool stopForVehicle = false;

                // Headway spacing check against other ambient vehicles ahead in same lane
                for (int j = 0; j < _vehicles.Count; j++)
                {
                    if (i == j || _vehicles[j].Tf == null) continue;
                    Vector3 delta = _vehicles[j].Tf.localPosition - pos;
                    float fwdDist = Vector3.Dot(delta, dir);
                    if (fwdDist > 0.5f && fwdDist < 10.5f)
                    {
                        float lat = Mathf.Abs(delta.x * dir.z - delta.z * dir.x);
                        if (lat < 3.0f) { stopForVehicle = true; break; }
                    }
                }

                // Deadlock safety valve: after 18s stuck waiting for another vehicle, creep slowly clear
                if (stopForSignal)
                {
                    v.WaitTimer = 0f;
                    v.StoppedAtRed = true;
                    stoppedRed++;
                }
                else if (stopForVehicle)
                {
                    v.WaitTimer += dt;
                    v.StoppedAtRed = false;
                    if (v.WaitTimer > 18f) stopForVehicle = false;
                }
                else
                {
                    v.WaitTimer = 0f;
                    v.StoppedAtRed = false;
                }

                float targetSpd = (stopForSignal || stopForVehicle) ? 0f : v.MaxSpeed;
                float accel = targetSpd < v.Speed ? 9.5f : 5.5f;
                v.Speed = Mathf.MoveTowards(v.Speed, targetSpd, accel * dt);

                v.SegDist += v.Speed * dt;
                while (v.SegDist >= segLen)
                {
                    v.SegDist -= segLen;
                    v.SegIdx = (v.SegIdx + 1) % v.Waypoints.Length;
                    a = v.Waypoints[v.SegIdx];
                    b = v.Waypoints[(v.SegIdx + 1) % v.Waypoints.Length];
                    segLen = Mathf.Max(0.1f, Vector3.Distance(a, b));
                    dir = (b - a) / segLen;
                }

                Vector3 nextPos = a + dir * v.SegDist;
                v.Tf.localPosition = nextPos;
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                v.Tf.localRotation = Quaternion.Slerp(v.Tf.localRotation, targetRot, Mathf.Clamp01(dt * 6f));
                _vehicles[i] = v;
            }
            AmbientStoppedAtRedCount = stoppedRed;

            // Animate sidewalk pedestrians & vendors gently (100% frozen when dt==0)
            for (int i = 0; i < _walkers.Count; i++)
            {
                var w = _walkers[i];
                if (w.Tf == null) continue;
                if (w.IsStaticVendor)
                {
                    float bob = Mathf.Sin(animTime * 2.2f + w.Phase) * 0.04f;
                    w.Tf.localPosition = w.A + Vector3.up * bob;
                    if (w.RightArm != null)
                        w.RightArm.localRotation = Quaternion.Euler(-22f + Mathf.Sin(animTime * 3.1f + w.Phase) * 18f, 0f, 0f);
                }
                else
                {
                    float len = Mathf.Max(1f, Vector3.Distance(w.A, w.B));
                    float cycle = (animTime * w.Speed + w.Phase * 4f) % (len * 2f);
                    bool fwd = cycle <= len;
                    float frac = fwd ? (cycle / len) : (2f - cycle / len);
                    Vector3 p = Vector3.Lerp(w.A, w.B, frac);
                    float bob = Mathf.Abs(Mathf.Sin(animTime * 6.5f + w.Phase)) * 0.07f;
                    w.Tf.localPosition = p + Vector3.up * bob;
                    Vector3 dir = fwd ? (w.B - w.A) : (w.A - w.B);
                    if (dir.sqrMagnitude > 0.01f) w.Tf.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    if (w.RightArm != null)
                        w.RightArm.localRotation = Quaternion.Euler(Mathf.Sin(animTime * 6.5f + w.Phase) * 24f, 0f, 0f);
                }
            }
        }

        void ApplySignalVisuals()
        {
            for (int i = 0; i < _signalLamps.Count; i++)
            {
                var grp = _signalLamps[i];
                var light = Signals.GetLightForDirection(grp.IntersectionIdx, grp.IsNorthSouth);
                grp.Red.sharedMaterial = light == SignalLight.Red ? _lampOnR : _lampOffR;
                grp.Yellow.sharedMaterial = light == SignalLight.Yellow ? _lampOnY : _lampOffY;
                grp.Green.sharedMaterial = light == SignalLight.Green ? _lampOnG : _lampOffG;
            }
        }

        static Transform BuildWalkerTransform(Transform parent, Vector3 pos, Quaternion rot, Material skin, Material vest, out Transform rightArm)
        {
            var w = new GameObject("Pedestrian").transform;
            w.SetParent(parent, false);
            w.localPosition = pos;
            w.localRotation = rot;
            MakeBox(w, "Body", new Vector3(0f, 0.95f, 0f), new Vector3(0.56f, 0.88f, 0.34f), vest, false);
            MakeBox(w, "Legs", new Vector3(0f, 0.30f, 0f), new Vector3(0.46f, 0.56f, 0.30f), skin, false);
            MakeBox(w, "Head", new Vector3(0f, 1.62f, 0f), new Vector3(0.38f, 0.38f, 0.38f), skin, false);
            var armP = new GameObject("ArmR").transform;
            armP.SetParent(w, false);
            armP.localPosition = new Vector3(0.38f, 1.28f, 0f);
            MakeBox(armP, "Arm", new Vector3(0f, -0.26f, 0f), new Vector3(0.16f, 0.54f, 0.16f), vest, false);
            rightArm = armP;
            return w;
        }

        static GameObject MakeBox(Transform p, string n, Vector3 pos, Vector3 sc, Material m, bool col, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            if (!col) { var c = go.GetComponent<Collider>(); if (c != null) Object.Destroy(c); }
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

        static GameObject MakeCyl(Transform p, string n, Vector3 pos, Vector3 sc, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = n;
            var c = go.GetComponent<Collider>(); if (c != null) Object.Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = sc;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static GameObject MakeSphere(Transform p, string n, Vector3 pos, Vector3 sc, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = n;
            var c = go.GetComponent<Collider>(); if (c != null) Object.Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = sc;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }
    }
}

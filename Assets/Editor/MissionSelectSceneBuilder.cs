#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Builds the Orbital Star Map UI inside the open MissionSelect scene (and only that scene).
// - Reuses existing fonts / button / panel / lock sprites from the Main Menu + Space Academy art.
// - Generates temporary PLACEHOLDER sprites (planets, rings, glow, rocket, star, arrows, streak) into
//   Assets/UI/images/MissionPlaceholders/ because the final mission art is not in the project yet.
//   Swap them by assigning the real sprites on the same Image components.
// - Safe to re-run: it only deletes and recreates its own root objects (MissionSelectCanvas, EventSystem it made).
public static class MissionSelectSceneBuilder
{
    private const string PhDir = "Assets/UI/images/MissionPlaceholders";
    private delegate Color PixelFn(float u, float v);

    private static readonly Color Accent = new Color(0.36f, 0.78f, 1f, 1f);
    private static readonly Color DimBlue = new Color(0.60f, 0.68f, 0.80f, 1f);   // #99ADCC
    private static readonly Color BodyText = new Color(0.85f, 0.90f, 0.97f, 1f);  // #D9E6F7
    private static readonly Color Gold = new Color(1f, 0.82f, 0.30f, 1f);
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    private static Dictionary<string, Sprite> sheet;
    private static TMP_FontAsset titleFont;
    private static TMP_FontAsset bodyFont;

    [MenuItem("Tools/Space Game/Build Mission Select Scene")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MissionSelect") return "ABORT: active scene is '" + scene.name + "', expected MissionSelect.";

        var log = new System.Text.StringBuilder();

        // ---------- inputs ----------
        var missions = LoadMissions();
        if (missions.Count == 0) return "ABORT: no OrbitMissionData assets found.";

        IndexSheets();
        titleFont = FindFont("Orbitron Bold SDF");
        bodyFont = FindFont("LiberationSans SDF");
        log.AppendLine("Fonts: title=" + (titleFont ? titleFont.name : "NONE") + " body=" + (bodyFont ? bodyFont.name : "NONE"));

        Sprite panel = Sheet("UI_Panel_Large");
        Sprite backSprite = Sheet("Gl_Blue_Slim_Normal");
        Sprite squareSprite = Sheet("Gl_Blue_Square_Normal");
        Sprite lockSprite = Sheet("Neon Game Icon Set_2");
        Sprite bgSprite = null;
        bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/images/main menu/MenuBackground_Stylized.png"); // logo-free Main Menu backdrop
        log.AppendLine("Reused sprites: panel=" + Has(panel) + " back=" + Has(backSprite) + " square=" + Has(squareSprite) +
                       " lock=" + Has(lockSprite) + " background=" + Has(bgSprite));

        // ---------- placeholder sprites ----------
        Directory.CreateDirectory(PhDir);
        Sprite disc = MakeSprite("ph_disc", 512, 512, DiscFn);
        Sprite ring = MakeSprite("ph_orbit_ring", 1024, 1024, RingFn(1024, 7f, false));
        Sprite ringDashed = MakeSprite("ph_orbit_ring_dashed", 1024, 1024, RingFn(1024, 7f, true));
        Sprite ringFill = MakeSprite("ph_fill_ring", 256, 256, RingFn(256, 14f, false));
        Sprite glow = MakeSprite("ph_glow", 256, 256, GlowFn);
        Sprite star = MakeSprite("ph_star5", 128, 128, PolyFn(new[] { StarPoly() }));
        Sprite rocket = MakeSprite("ph_rocket", 128, 128, PolyFn(RocketPolys()));
        Sprite arrow = MakeSprite("ph_arrow", 96, 96, PolyFn(new[] { new[] { new Vector2(0.7f, 0.2f), new Vector2(0.7f, 0.8f), new Vector2(0.28f, 0.5f) } }));
        Sprite streak = MakeSprite("ph_warp_streak", 512, 64, delegate (float u, float v) { return new Color(1f, 1f, 1f, u * u * Mathf.Pow(1f - Mathf.Abs(v * 2f - 1f), 1.5f)); });
        if (squareSprite == null) squareSprite = disc;
        if (lockSprite == null) lockSprite = disc;

        // ---------- clean previous build ----------
        var old = GameObject.Find("MissionSelectCanvas");
        if (old != null) Object.DestroyImmediate(old);

        // ---------- camera ----------
        var cam = Camera.main;
        if (cam == null) return "ABORT: no Main Camera in scene.";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.06f, 0.15f, 1f);   // #050F26

        // ---------- canvas ----------
        var canvasGo = new GameObject("MissionSelectCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 100f;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var canvasRt = (RectTransform)canvasGo.transform;

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var t = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null) es.AddComponent(t); else es.AddComponent<StandaloneInputModule>();
        }

        // ---------- background ----------
        var bg = NewImage("Background", canvasRt, bgSprite, bgSprite != null ? new Color(0.55f, 0.62f, 0.78f, 1f) : new Color(0.02f, 0.06f, 0.15f, 1f), Vector2.zero, Vector2.zero);
        Stretch(bg.rectTransform);
        var bgShade = NewImage("BackgroundShade", canvasRt, null, new Color(0.02f, 0.05f, 0.13f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(bgShade.rectTransform);

        // ---------- parallax starfield ----------
        var starRoot = NewRect("Starfield", canvasRt);
        Stretch(starRoot);
        var starfield = starRoot.gameObject.AddComponent<StarfieldParallax>();
        var layerRoots = new RectTransform[3];
        for (int i = 0; i < 3; i++)
        {
            layerRoots[i] = NewRect("Layer" + i, starRoot);
            Place(layerRoots[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));
        }
        {
            var so = new SerializedObject(starfield);
            var layers = so.FindProperty("layers");
            layers.arraySize = 3;
            int[] counts = { 80, 50, 30 };
            Vector2[] sizes = { new Vector2(3f, 6f), new Vector2(4f, 9f), new Vector2(7f, 14f) };
            float[] factors = { 0.08f, 0.20f, 0.40f };
            float[] drift = { 3f, 6f, 10f };
            float[] alpha = { 0.55f, 0.7f, 0.85f };
            for (int i = 0; i < 3; i++)
            {
                var e = layers.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = layerRoots[i];
                e.FindPropertyRelative("count").intValue = counts[i];
                e.FindPropertyRelative("sizeRange").vector2Value = sizes[i];
                e.FindPropertyRelative("panFactor").floatValue = factors[i];
                e.FindPropertyRelative("driftSpeed").floatValue = drift[i];
                e.FindPropertyRelative("maxAlpha").floatValue = alpha[i];
                e.FindPropertyRelative("starSprite").objectReferenceValue = glow;
                e.FindPropertyRelative("tint").colorValue = new Color(0.86f, 0.92f, 1f, 1f);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- dim overlay (focus "blur" substitute) ----------
        var dim = NewImage("FocusDim", canvasRt, null, new Color(0.012f, 0.03f, 0.10f, 0f), Vector2.zero, Vector2.zero);
        Stretch(dim.rectTransform);

        // ---------- map surface + root ----------
        var surface = NewImage("MapSurface", canvasRt, null, new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.zero);
        surface.raycastTarget = true;
        Stretch(surface.rectTransform);
        var controller = surface.gameObject.AddComponent<MissionSelectController>();

        var mapRoot = NewRect("MapRoot", surface.rectTransform);
        Place(mapRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));

        var ringsRoot = NewRect("OrbitRings", mapRoot);
        Place(ringsRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));

        // central star
        NewImage("StarGlow", mapRoot, glow, new Color(1f, 0.70f, 0.30f, 0.55f), new Vector2(820f, 820f * 0.62f), Vector2.zero);
        NewImage("CentralStar", mapRoot, disc, new Color(1f, 0.82f, 0.40f, 1f), new Vector2(210f, 210f), Vector2.zero);

        var driftImg = NewImage("DriftingRocket", mapRoot, rocket, new Color(0.7f, 0.82f, 1f, 0f), new Vector2(52f, 52f), Vector2.zero);

        var nodesRoot = NewRect("Nodes", mapRoot);
        Place(nodesRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));

        float[] radii = { 300f, 500f, 700f };
        float[] angles = { 200f, 20f, 130f };
        float[] speeds = { 6f, -4f, 3f };
        float[] bodySizes = { 130f, 150f, 175f };
        Color[] tints = { new Color(0.45f, 0.80f, 1f, 1f), new Color(1f, 0.65f, 0.35f, 1f), new Color(0.95f, 0.42f, 0.32f, 1f) };

        var nodeList = new List<MissionNode>();
        var ringList = new List<Image>();
        for (int i = 0; i < missions.Count; i++)
        {
            float r = i < radii.Length ? radii[i] : 300f + 200f * i;
            float bs = i < bodySizes.Length ? bodySizes[i] : 150f;
            Color tint = tints[i % tints.Length];

            // orbit ring (ellipse to match MissionNode.verticalSquash)
            const float squash = 0.55f;
            var ringImg = NewImage("Orbit_" + (i + 1), ringsRoot, ring, new Color(Accent.r, Accent.g, Accent.b, 0.5f), new Vector2(r * 2f, r * 2f * squash), Vector2.zero);
            ringList.Add(ringImg);

            // node
            var nodeRt = NewRect("Node_" + missions[i].name, nodesRoot);
            Place(nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(bs + 50f, bs + 50f));
            var hit = nodeRt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            var node = nodeRt.gameObject.AddComponent<MissionNode>();
            node.orbitRadius = r;
            node.angleDeg = angles[i % angles.Length];
            node.degreesPerSecond = speeds[i % speeds.Length];

            var nGlow = NewImage("Glow", nodeRt, glow, new Color(Accent.r, Accent.g, Accent.b, 0.6f), Vector2.one * bs * 2.1f, Vector2.zero);
            var nSel = NewImage("SelectionRing", nodeRt, ringDashed, new Color(1f, 1f, 1f, 0.9f), Vector2.one * bs * 1.4f, Vector2.zero);
            var nBody = NewImage("Body", nodeRt, disc, tint, Vector2.one * bs, Vector2.zero);
            var nBadge = NewImage("CompletedBadge", nodeRt, star, Gold, Vector2.one * 54f, new Vector2(bs * 0.42f, bs * 0.42f));
            var nLock = NewImage("LockIcon", nodeRt, lockSprite, new Color(1f, 1f, 1f, 0.9f), Vector2.one * 56f, Vector2.zero);

            var beacon = NewRect("Beacon", nodeRt);
            Place(beacon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * bs * 1.25f);
            var bRing = beacon.gameObject.AddComponent<Image>();
            bRing.sprite = ring; bRing.color = Gold; bRing.raycastTarget = false;
            var newTxt = NewText("NewLabel", beacon, "NEW", titleFont, 22f, Gold, TextAlignmentOptions.Center, 3f,
                                 new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, bs * 0.62f + 22f), new Vector2(120f, 32f));
            newTxt.textWrappingMode = TextWrappingModes.NoWrap;

            NewText("Title", nodeRt, missions[i].title.ToUpper(), titleFont, 20f, Color.white, TextAlignmentOptions.Center, 2f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -(bs * 0.5f + 34f)), new Vector2(320f, 30f)).textWrappingMode = TextWrappingModes.NoWrap;

            var nso = new SerializedObject(node);
            nso.FindProperty("body").objectReferenceValue = nBody;
            nso.FindProperty("glow").objectReferenceValue = nGlow;
            nso.FindProperty("lockIcon").objectReferenceValue = nLock;
            nso.FindProperty("completedBadge").objectReferenceValue = nBadge;
            nso.FindProperty("beacon").objectReferenceValue = beacon;
            nso.FindProperty("selectionRing").objectReferenceValue = nSel;
            nso.ApplyModifiedPropertiesWithoutUndo();

            nBadge.gameObject.SetActive(false);
            nLock.gameObject.SetActive(false);
            beacon.gameObject.SetActive(false);
            nSel.gameObject.SetActive(false);
            nodeRt.gameObject.AddComponent<CanvasGroup>();

            float rad = node.angleDeg * Mathf.Deg2Rad;
            nodeRt.anchoredPosition = new Vector2(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r * squash);
            nodeList.Add(node);
        }

        // ---------- top bar ----------
        NewText("ScreenTitle", canvasRt, "MISSION SELECT", titleFont, 44f, Color.white, TextAlignmentOptions.Center, 6f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 60f)).textWrappingMode = TextWrappingModes.NoWrap;
        NewText("ScreenSubtitle", canvasRt, "ORBITAL STAR MAP", bodyFont, 18f, DimBlue, TextAlignmentOptions.Center, 5f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(900f, 26f)).textWrappingMode = TextWrappingModes.NoWrap;

        var back = NewImage("BackButton", canvasRt, backSprite, backSprite != null ? Color.white : new Color(0.15f, 0.24f, 0.40f, 1f), new Vector2(230f, 72f), Vector2.zero);
        Place(back.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -36f), new Vector2(230f, 72f));
        back.raycastTarget = true;
        var backBtn = back.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = back;
        NewText("Label", back.rectTransform, "BACK", titleFont, 28f, Color.white, TextAlignmentOptions.Center, 3f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 50f)).textWrappingMode = TextWrappingModes.NoWrap;

        // ---------- mission card ----------
        var cardRt = NewRect("MissionCard", canvasRt);
        Place(cardRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(700f, -10f), new Vector2(560f, 900f));
        var cardImg = cardRt.gameObject.AddComponent<Image>();
        cardImg.sprite = panel;
        cardImg.type = (panel != null && panel.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
        cardImg.color = panel != null ? new Color(1f, 1f, 1f, 0.96f) : new Color(0.10f, 0.17f, 0.30f, 0.94f);
        cardImg.raycastTarget = true;
        var cardGroup = cardRt.gameObject.AddComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;

        Vector2 TL = new Vector2(0.5f, 1f);
        NewText("Briefing", cardRt, "MISSION BRIEFING", titleFont, 16f, DimBlue, TextAlignmentOptions.Left, 4f, TL, TL, new Vector2(0f, -30f), new Vector2(480f, 24f)).textWrappingMode = TextWrappingModes.NoWrap;
        var cTitle = NewText("Title", cardRt, "MISSION", titleFont, 38f, Color.white, TextAlignmentOptions.TopLeft, 2f, TL, TL, new Vector2(0f, -62f), new Vector2(480f, 100f));
        cTitle.enableAutoSizing = true; cTitle.fontSizeMin = 24f; cTitle.fontSizeMax = 38f;
        NewImage("Divider", cardRt, null, new Color(Accent.r, Accent.g, Accent.b, 0.6f), new Vector2(480f, 2f), Vector2.zero);
        Place(cardRt.Find("Divider") as RectTransform, TL, TL, new Vector2(0f, -172f), new Vector2(480f, 2f));
        NewText("ObjectiveLabel", cardRt, "OBJECTIVE", titleFont, 16f, DimBlue, TextAlignmentOptions.Left, 4f, TL, TL, new Vector2(0f, -188f), new Vector2(480f, 22f)).textWrappingMode = TextWrappingModes.NoWrap;
        var cObj = NewText("Objective", cardRt, "", bodyFont, 22f, BodyText, TextAlignmentOptions.TopLeft, 0f, TL, TL, new Vector2(0f, -214f), new Vector2(480f, 170f));
        NewText("DifficultyLabel", cardRt, "DIFFICULTY", titleFont, 16f, DimBlue, TextAlignmentOptions.Left, 4f, TL, TL, new Vector2(0f, -392f), new Vector2(480f, 22f)).textWrappingMode = TextWrappingModes.NoWrap;
        var diffIcons = new Image[3];
        for (int k = 0; k < 3; k++)
        {
            diffIcons[k] = NewImage("Difficulty" + (k + 1), cardRt, rocket, Accent, Vector2.one * 44f, Vector2.zero);
            Place(diffIcons[k].rectTransform, TL, TL, new Vector2(-216f + k * 54f, -420f), Vector2.one * 44f);
        }
        NewText("RewardLabel", cardRt, "REWARD", titleFont, 16f, DimBlue, TextAlignmentOptions.Left, 4f, TL, TL, new Vector2(0f, -482f), new Vector2(480f, 22f)).textWrappingMode = TextWrappingModes.NoWrap;
        var cReward = NewText("Reward", cardRt, "", titleFont, 24f, Accent, TextAlignmentOptions.Left, 2f, TL, TL, new Vector2(0f, -508f), new Vector2(480f, 36f));
        cReward.textWrappingMode = TextWrappingModes.NoWrap;
        NewText("BestLabel", cardRt, "BEST SCORE", titleFont, 16f, DimBlue, TextAlignmentOptions.Left, 4f, TL, TL, new Vector2(0f, -566f), new Vector2(480f, 22f)).textWrappingMode = TextWrappingModes.NoWrap;
        var starIcons = new Image[3];
        for (int k = 0; k < 3; k++)
        {
            starIcons[k] = NewImage("BestStar" + (k + 1), cardRt, star, Gold, Vector2.one * 44f, Vector2.zero);
            Place(starIcons[k].rectTransform, TL, TL, new Vector2(-216f + k * 54f, -594f), Vector2.one * 44f);
        }
        var cStatus = NewText("Status", cardRt, "", titleFont, 15f, DimBlue, TextAlignmentOptions.Center, 2f, TL, TL, new Vector2(0f, -650f), new Vector2(500f, 30f));
        cStatus.textWrappingMode = TextWrappingModes.NoWrap;

        // hold-to-launch button
        var holdRt = NewRect("HoldToLaunch", cardRt);
        Place(holdRt, TL, new Vector2(0.5f, 0.5f), new Vector2(0f, -755f), new Vector2(170f, 170f));
        var holdBase = holdRt.gameObject.AddComponent<Image>();
        holdBase.sprite = disc; holdBase.color = new Color(0.15f, 0.24f, 0.40f, 1f); holdBase.raycastTarget = true;
        var holdTrack = NewImage("Track", holdRt, ringFill, new Color(1f, 1f, 1f, 0.15f), Vector2.zero, Vector2.zero);
        Stretch(holdTrack.rectTransform);
        var holdFill = NewImage("FillRing", holdRt, ringFill, Accent, Vector2.zero, Vector2.zero);
        Stretch(holdFill.rectTransform);
        holdFill.type = Image.Type.Filled;
        holdFill.fillMethod = Image.FillMethod.Radial360;
        holdFill.fillOrigin = (int)Image.Origin360.Top;
        holdFill.fillClockwise = true;
        holdFill.fillAmount = 0f;
        var holdRocket = NewImage("Rocket", holdRt, rocket, Color.white, Vector2.one * 72f, new Vector2(0f, 14f));
        var holdCount = NewText("Countdown", holdRt, "", titleFont, 34f, Gold, TextAlignmentOptions.Center, 0f,
                                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f), new Vector2(90f, 44f));
        holdCount.textWrappingMode = TextWrappingModes.NoWrap;
        var holdLabel = NewText("HoldLabel", cardRt, "HOLD TO LAUNCH", titleFont, 18f, Color.white, TextAlignmentOptions.Center, 3f, TL, TL, new Vector2(0f, -852f), new Vector2(500f, 26f));
        holdLabel.textWrappingMode = TextWrappingModes.NoWrap;

        var hold = holdRt.gameObject.AddComponent<HoldToLaunchButton>();
        {
            var hso = new SerializedObject(hold);
            hso.FindProperty("baseImage").objectReferenceValue = holdBase;
            hso.FindProperty("fillRing").objectReferenceValue = holdFill;
            hso.FindProperty("rocketIcon").objectReferenceValue = holdRocket;
            hso.FindProperty("countdownText").objectReferenceValue = holdCount;
            hso.FindProperty("labelText").objectReferenceValue = holdLabel;
            hso.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- bottom dock ----------
        int n = missions.Count;
        var dockRt = NewRect("MissionDock", canvasRt);
        Place(dockRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(900f, 110f));
        var slots = new Image[n];
        for (int k = 0; k < n; k++)
        {
            float x = (k - (n - 1) * 0.5f) * 112f;
            slots[k] = NewImage("Slot" + (k + 1), dockRt, squareSprite, new Color(0.75f, 0.85f, 1f, 1f), Vector2.one * 92f, new Vector2(x, 0f));
            slots[k].raycastTarget = true;
            var sb = slots[k].gameObject.AddComponent<Button>();
            sb.targetGraphic = slots[k];
            NewText("Num", slots[k].rectTransform, (k + 1).ToString(), titleFont, 34f, Color.white, TextAlignmentOptions.Center, 0f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 50f)).textWrappingMode = TextWrappingModes.NoWrap;
            NewImage("Lock", slots[k].rectTransform, lockSprite, new Color(1f, 1f, 1f, 0.9f), Vector2.one * 44f, Vector2.zero).gameObject.SetActive(false);
        }
        float arrowX = ((n - 1) * 0.5f) * 112f + 112f;
        var leftArrow = NewImage("ArrowLeft", dockRt, arrow, Accent, Vector2.one * 72f, new Vector2(-arrowX, 0f));
        leftArrow.raycastTarget = true;
        var lb = leftArrow.gameObject.AddComponent<Button>(); lb.targetGraphic = leftArrow;
        var rightArrow = NewImage("ArrowRight", dockRt, arrow, Accent, Vector2.one * 72f, new Vector2(arrowX, 0f));
        rightArrow.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        rightArrow.raycastTarget = true;
        var rb = rightArrow.gameObject.AddComponent<Button>(); rb.targetGraphic = rightArrow;

        NewText("Hint", canvasRt, "DRAG TO PAN   -   TAP A PLANET TO SELECT", bodyFont, 16f, DimBlue, TextAlignmentOptions.Center, 3f,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 160f), new Vector2(800f, 24f)).textWrappingMode = TextWrappingModes.NoWrap;

        // ---------- warp transition ----------
        var warpRt = NewRect("WarpTransition", canvasRt);
        Stretch(warpRt);
        var warpGroup = warpRt.gameObject.AddComponent<CanvasGroup>();
        warpGroup.alpha = 0f; warpGroup.blocksRaycasts = false; warpGroup.interactable = false;
        var warpBg = NewImage("WarpBackdrop", warpRt, null, new Color(0.02f, 0.04f, 0.12f, 0.9f), Vector2.zero, Vector2.zero);
        Stretch(warpBg.rectTransform);
        var streaksRt = NewRect("Streaks", warpRt);
        Place(streaksRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        var streakTpl = NewImage("StreakTemplate", streaksRt, streak, new Color(0.75f, 0.9f, 1f, 0f), new Vector2(100f, 9f), Vector2.zero);
        streakTpl.rectTransform.pivot = new Vector2(0f, 0.5f);
        streakTpl.gameObject.SetActive(false);
        var flash = NewImage("WarpFlash", warpRt, null, new Color(1f, 1f, 1f, 0f), Vector2.zero, Vector2.zero);
        Stretch(flash.rectTransform);

        // ---------- audio ----------
        var audioRt = NewRect("Audio", surface.rectTransform);
        var sfx = audioRt.gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false; sfx.spatialBlend = 0f;
        var loopGo = NewRect("ChargeLoop", audioRt);
        var loop = loopGo.gameObject.AddComponent<AudioSource>();
        loop.playOnAwake = false; loop.loop = true; loop.spatialBlend = 0f;

        // ---------- wire controller ----------
        controller.missions = missions.ToArray();
        controller.canvas = canvas;
        controller.mapRoot = mapRoot;
        controller.nodes = nodeList.ToArray();
        controller.orbitRings = ringList.ToArray();
        controller.ringSolid = ring;
        controller.ringDashed = ringDashed;
        controller.starfield = starfield;
        controller.dimOverlay = dim;
        controller.driftRocket = driftImg.rectTransform;
        controller.card = cardRt;
        controller.cardGroup = cardGroup;
        controller.cardTitle = cTitle;
        controller.cardObjective = cObj;
        controller.cardReward = cReward;
        controller.cardStatus = cStatus;
        controller.difficultyIcons = diffIcons;
        controller.bestStarIcons = starIcons;
        controller.holdButton = hold;
        controller.dockSlots = slots;
        controller.dockLeft = lb;
        controller.dockRight = rb;
        controller.warpGroup = warpGroup;
        controller.warpStreakRoot = streaksRt;
        controller.warpStreakTemplate = streakTpl;
        controller.warpFlash = flash;
        controller.backButton = backBtn;
        controller.sfxSource = sfx;
        controller.loopSource = loop;
        EditorUtility.SetDirty(controller);

        // main menu scene name (as it appears in Build Settings)
        foreach (var s in EditorBuildSettings.scenes)
        {
            string nm = Path.GetFileNameWithoutExtension(s.path);
            if (nm.ToLower().Contains("main") && nm.ToLower().Contains("menu")) { controller.mainMenuScene = nm; break; }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("Built " + n + " mission nodes. mainMenuScene='" + controller.mainMenuScene + "'. Scene saved.");
        return log.ToString();
    }

    // ================= helpers =================

    private static string Has(Object o) { return o != null ? "ok" : "MISSING"; }

    private static List<OrbitMissionData> LoadMissions()
    {
        var list = new List<OrbitMissionData>();
        foreach (var g in AssetDatabase.FindAssets("t:OrbitMissionData"))
        {
            var m = AssetDatabase.LoadAssetAtPath<OrbitMissionData>(AssetDatabase.GUIDToAssetPath(g));
            if (m != null) list.Add(m);
        }
        list.Sort(delegate (OrbitMissionData a, OrbitMissionData b)
        {
            if (a.difficulty != b.difficulty) return a.difficulty.CompareTo(b.difficulty);
            return string.CompareOrdinal(a.name, b.name);
        });
        return list;
    }

    private static void IndexSheets()
    {
        sheet = new Dictionary<string, Sprite>();
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.StartsWith(PhDir)) continue;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
            {
                var s = o as Sprite;
                if (s != null && !sheet.ContainsKey(s.name)) sheet.Add(s.name, s);
            }
        }
    }

    private static Sprite Sheet(string name)
    {
        Sprite s;
        return sheet.TryGetValue(name, out s) ? s : null;
    }

    private static TMP_FontAsset FindFont(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:TMP_FontAsset"))
        {
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(g));
            if (f != null) return f;
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        r.anchorMin = anchor; r.anchorMax = anchor; r.pivot = pivot;
        r.anchoredPosition = pos; r.sizeDelta = size;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 pos)
    {
        var rt = NewRect(name, parent);
        Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
                                           TextAlignmentOptions align, float spacing, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz)
    {
        var rt = NewRect(name, parent);
        Place(rt, anchor, pivot, pos, sz);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.characterSpacing = spacing;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    // ================= placeholder sprite generation =================

    private static Sprite MakeSprite(string file, int w, int h, PixelFn fn)
    {
        string path = PhDir + "/" + file + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = fn((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Color DiscFn(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
        float r = Mathf.Sqrt(x * x + y * y);
        float a = Mathf.Clamp01((0.985f - r) / 0.015f);
        if (a <= 0f) return Clear;
        float z = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y));
        float lit = Mathf.Clamp01(Vector3.Dot(new Vector3(x, y, z), new Vector3(-0.5f, 0.6f, 0.7f).normalized));
        float c = Mathf.Lerp(0.30f, 1f, Mathf.Pow(lit, 0.8f));
        c *= 0.94f + 0.06f * Mathf.Sin(y * 16f + x * 3f);
        c = Mathf.Clamp01(c + Mathf.Pow(r, 6f) * 0.08f);
        return new Color(c, c, c, a);
    }

    private static PixelFn RingFn(int size, float thick, bool dashed)
    {
        return delegate (float u, float v)
        {
            float x = (u - 0.5f) * size, y = (v - 0.5f) * size;
            float r = Mathf.Sqrt(x * x + y * y);
            float R = size * 0.5f - thick - 1f;
            float a = Mathf.Clamp01(thick * 0.5f + 0.75f - Mathf.Abs(r - R));
            if (dashed)
            {
                float k = Mathf.Repeat(Mathf.Atan2(y, x) / (2f * Mathf.PI) * 72f, 1f);
                if (k > 0.55f) a = 0f;
            }
            return new Color(1f, 1f, 1f, a);
        };
    }

    private static Color GlowFn(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
        float r = Mathf.Sqrt(x * x + y * y);
        return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f));
    }

    private static Vector2[] StarPoly()
    {
        var p = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float ang = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float rad = (i % 2 == 0) ? 0.48f : 0.20f;
            p[i] = new Vector2(0.5f + Mathf.Cos(ang) * rad, 0.5f + Mathf.Sin(ang) * rad);
        }
        return p;
    }

    private static Vector2[][] RocketPolys()
    {
        return new[]
        {
            new[] { new Vector2(0.5f, 0.96f), new Vector2(0.63f, 0.72f), new Vector2(0.63f, 0.28f), new Vector2(0.37f, 0.28f), new Vector2(0.37f, 0.72f) },
            new[] { new Vector2(0.37f, 0.46f), new Vector2(0.20f, 0.12f), new Vector2(0.37f, 0.24f) },
            new[] { new Vector2(0.63f, 0.46f), new Vector2(0.80f, 0.12f), new Vector2(0.63f, 0.24f) },
            new[] { new Vector2(0.44f, 0.26f), new Vector2(0.56f, 0.26f), new Vector2(0.5f, 0.06f) }
        };
    }

    private static PixelFn PolyFn(Vector2[][] polys)
    {
        return delegate (float u, float v)
        {
            // 3x3 supersample for anti-aliased edges
            int hits = 0;
            for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                {
                    float px = u + (sx - 1) * 0.0035f, py = v + (sy - 1) * 0.0035f;
                    for (int i = 0; i < polys.Length; i++)
                        if (Inside(polys[i], px, py)) { hits++; break; }
                }
            return new Color(1f, 1f, 1f, hits / 9f);
        };
    }

    private static bool Inside(Vector2[] poly, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if (((poly[i].y > y) != (poly[j].y > y)) &&
                (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                inside = !inside;
        }
        return inside;
    }
}
#endif

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class AutoSceneBuilder : IPreprocessBuildWithReport
{
    private const string SceneFolder = "Assets/Scenes";
    private const string StartupScenePath = "Assets/Scenes/StartupScene.unity";
    private const string ArenaScenePath = "Assets/Scenes/ArenaScene.unity";

    public int callbackOrder => 0;

    // Runs automatically before Unity builds an APK / Player (including via GameCI)
    public void OnPreprocessBuild(BuildReport report)
    {
        BuildAllScenes();
    }

    [MenuItem("VR Sandbox/Build Startup and Arena Scenes")]
    public static void BuildAllScenesMenu()
    {
        BuildAllScenes();
        EditorUtility.DisplayDialog("VR Sandbox", "Created and wired StartupScene and ArenaScene.", "OK");
    }

    public static void BuildAllScenes()
    {
        if (!Directory.Exists(SceneFolder))
        {
            Directory.CreateDirectory(SceneFolder);
        }

        EnsureEventSystemInCurrentOrNewScene();
        CreateStartupScene();
        CreateArenaScene();

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(StartupScenePath, true),
            new EditorBuildSettingsScene(ArenaScenePath, true)
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void CreateStartupScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camObj.AddComponent<AudioListener>();

        EnsureEventSystem();

        GameObject canvasObj = new GameObject("GeminiSplashCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();
        CanvasGroup canvasGroup = canvasObj.AddComponent<CanvasGroup>();

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.position = new Vector3(0f, 1.6f, 2.0f);
        canvasRect.sizeDelta = new Vector2(600f, 350f);
        canvasRect.localScale = Vector3.one * 0.003f;

        GameObject labelObj = new GameObject("GeminiLogoPlaceholder");
        labelObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
        label.text = "GEMINI VR\nPowered by Gemini";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 48f;
        label.color = Color.white;

        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        StartupManager startup = canvasObj.AddComponent<StartupManager>();
        startup.logoCanvas = canvasGroup;
        startup.mainSceneName = "ArenaScene";

        EditorSceneManager.SaveScene(scene, StartupScenePath);
    }

    private static void CreateArenaScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Remove default camera; we create a stereoscopic VR rig below
        Camera defaultCam = Camera.main;
        if (defaultCam != null)
        {
            DestroyImmediate(defaultCam.gameObject);
        }

        EnsureEventSystem();

        // Floor
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "ArenaFloor";
        floor.transform.localScale = new Vector3(4f, 1f, 4f);

        // Player Rig with CharacterController + Left Joystick Movement
        GameObject playerRig = new GameObject("PlayerRig");
        CharacterController charCtrl = playerRig.AddComponent<CharacterController>();
        charCtrl.height = 1.75f;
        charCtrl.center = new Vector3(0f, 0.875f, 0f);

        VRMovementController mover = playerRig.AddComponent<VRMovementController>();

        // Head / Gyroscope Pivot + Left/Right Eye Cameras
        GameObject headPivot = new GameObject("HeadGyroPivot");
        headPivot.transform.SetParent(playerRig.transform, false);
        headPivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        VRHeadTracker headTracker = headPivot.AddComponent<VRHeadTracker>();
        mover.headTransform = headPivot.transform;

        Camera leftEye = CreateEyeCamera("LeftEyeCamera", headPivot.transform, new Vector3(-0.032f, 0f, 0f), true);
        Camera rightEye = CreateEyeCamera("RightEyeCamera", headPivot.transform, new Vector3(0.032f, 0f, 0f), false);
        headTracker.leftEyeCam = leftEye;
        headTracker.rightEyeCam = rightEye;

        // Left & Right Hand Trackers
        HandTrackingMgr leftHand = CreateHandObject("LeftHandTracker", headPivot.transform, new Vector3(-0.25f, -0.25f, 0.45f));
        HandTrackingMgr rightHand = CreateHandObject("RightHandTracker", headPivot.transform, new Vector3(0.25f, -0.25f, 0.45f));

        // Sample Weapon Prefab-like Object in Arena
        GameObject weaponSpawnPoint = new GameObject("WeaponSpawnPoint");
        weaponSpawnPoint.transform.SetParent(playerRig.transform, false);
        weaponSpawnPoint.transform.localPosition = new Vector3(0f, 1.1f, 1.2f);

        GameObject sampleBlade = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sampleBlade.name = "CombatBlade";
        sampleBlade.transform.position = new Vector3(-0.7f, 1.0f, 2.0f);
        sampleBlade.transform.localScale = new Vector3(0.08f, 0.08f, 0.75f);
        Rigidbody bladeRb = sampleBlade.AddComponent<Rigidbody>();
        bladeRb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        WeaponPhysics bladePhys = sampleBlade.AddComponent<WeaponPhysics>();
        bladePhys.isSharp = true;

        // Combat Dummy + Respawn Indicator
        GameObject spawnPt = new GameObject("DummySpawnPoint");
        spawnPt.transform.position = new Vector3(0f, 0f, 3.0f);

        GameObject dummy = CreateRagdollDummy("CombatDummy", spawnPt.transform.position);
        DummyController dummyCtrl = dummy.GetComponent<DummyController>();
        dummyCtrl.spawnPoint = spawnPt.transform;

        TextMeshProUGUI respawnText = CreateWorldRespawnIndicator(dummy.transform.position + Vector3.up * 2.1f);
        dummyCtrl.respawnIndicatorText = respawnText;

        // World-Space VR Settings & Spawner Menu
        VRMenuManager menuMgr = CreateVRMenu(
            playerRig.transform,
            headPivot.transform,
            headTracker,
            leftHand,
            rightHand,
            weaponSpawnPoint.transform,
            new[] { sampleBlade }
        );
        menuMgr.cameraTransform = leftEye.transform;

        EditorSceneManager.SaveScene(scene, ArenaScenePath);
    }

    private static Camera CreateEyeCamera(string name, Transform parent, Vector3 localPos, bool isMainAudio)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Camera cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        cam.fieldOfView = 90f;
        if (isMainAudio)
        {
            go.tag = "MainCamera";
            go.AddComponent<AudioListener>();
        }
        return cam;
    }

    private static HandTrackingMgr CreateHandObject(string name, Transform parent, Vector3 localPos)
    {
        GameObject handObj = new GameObject(name);
        handObj.transform.SetParent(parent, false);
        handObj.transform.localPosition = localPos;

        SphereCollider col = handObj.AddComponent<SphereCollider>();
        col.radius = 0.08f;

        Rigidbody rb = handObj.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        HandTrackingMgr mgr = handObj.AddComponent<HandTrackingMgr>();
        mgr.handRoot = handObj.transform;
        return mgr;
    }

    private static GameObject CreateRagdollDummy(string name, Vector3 pos)
    {
        GameObject root = new GameObject(name);
        root.transform.position = pos;

        GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        torso.name = "Torso";
        torso.transform.SetParent(root.transform, false);
        torso.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        torso.transform.localScale = new Vector3(0.45f, 0.45f, 0.3f);
        Rigidbody torsoRb = torso.AddComponent<Rigidbody>();
        torsoRb.mass = 25f;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.72f, 0f);
        head.transform.localScale = Vector3.one * 0.32f;
        Rigidbody headRb = head.AddComponent<Rigidbody>();
        headRb.mass = 5f;
        CharacterJoint headJoint = head.AddComponent<CharacterJoint>();
        headJoint.connectedBody = torsoRb;

        GameObject leftArm = CreateArmSegment("LeftArm", root.transform, new Vector3(-0.42f, 1.35f, 0f), torsoRb);
        GameObject rightArm = CreateArmSegment("RightArm", root.transform, new Vector3(0.42f, 1.35f, 0f), torsoRb);

        DummyController ctrl = root.AddComponent<DummyController>();
        ctrl.rootHipsBody = torsoRb;
        ctrl.torsoSocket = torso.transform;
        ctrl.ragdollBodies = new[] { torsoRb, headRb, leftArm.GetComponent<Rigidbody>(), rightArm.GetComponent<Rigidbody>() };
        ctrl.ragdollColliders = root.GetComponentsInChildren<Collider>();

        return root;
    }

    private static GameObject CreateArmSegment(string name, Transform parent, Vector3 localPos, Rigidbody connectedTo)
    {
        GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        arm.name = name;
        arm.transform.SetParent(parent, false);
        arm.transform.localPosition = localPos;
        arm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        arm.transform.localScale = new Vector3(0.14f, 0.35f, 0.14f);

        Rigidbody rb = arm.AddComponent<Rigidbody>();
        rb.mass = 4f;
        CharacterJoint joint = arm.AddComponent<CharacterJoint>();
        joint.connectedBody = connectedTo;
        return arm;
    }

    private static TextMeshProUGUI CreateWorldRespawnIndicator(Vector3 worldPos)
    {
        GameObject canvasObj = new GameObject("RespawnIndicatorCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform rt = canvasObj.GetComponent<RectTransform>();
        rt.position = worldPos;
        rt.sizeDelta = new Vector2(400f, 80f);
        rt.localScale = Vector3.one * 0.004f;

        GameObject textObj = new GameObject("RespawnCountdownText");
        textObj.transform.SetParent(canvasObj.transform, false);
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = "RESPAWNING IN: 3.0s";
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 36f;
        tmp.color = Color.red;

        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        return tmp;
    }

    private static VRMenuManager CreateVRMenu(
        Transform playerRoot,
        Transform headPivot,
        VRHeadTracker headTracker,
        HandTrackingMgr leftHand,
        HandTrackingMgr rightHand,
        Transform weaponSpawnPoint,
        GameObject[] weaponPrefabs)
    {
        GameObject menuObj = new GameObject("VRSettingsMenu");
        menuObj.transform.SetParent(playerRoot, false);

        Canvas canvas = menuObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        menuObj.AddComponent<CanvasScaler>();
        menuObj.AddComponent<GraphicRaycaster>();

        RectTransform rt = menuObj.GetComponent<RectTransform>();
        rt.localPosition = new Vector3(0.75f, 1.45f, 1.6f);
        rt.sizeDelta = new Vector2(420f, 300f);
        rt.localScale = Vector3.one * 0.0025f;

        GameObject panel = new GameObject("MenuPanel");
        panel.transform.SetParent(menuObj.transform, false);
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.1f, 0.85f);

        RectTransform panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        VRMenuManager mgr = menuObj.AddComponent<VRMenuManager>();
        mgr.headTracker = headTracker;
        mgr.leftHand = leftHand;
        mgr.rightHand = rightHand;
        mgr.menuPanel = panel;
        mgr.weaponSpawnPoint = weaponSpawnPoint;
        mgr.weaponPrefabs = weaponPrefabs;

        // Clear Weapons Button with BoxCollider for VR Gaze
        GameObject btnObj = new GameObject("ClearWeaponsButton");
        btnObj.transform.SetParent(panel.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.75f, 0.15f, 0.15f, 1f);
        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(mgr.ClearWeapons);

        BoxCollider btnCol = btnObj.AddComponent<BoxCollider>();
        btnCol.size = new Vector3(220f, 60f, 10f);

        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchoredPosition = new Vector2(0f, -80f);
        btnRt.sizeDelta = new Vector2(220f, 60f);

        GameObject btnLabelObj = new GameObject("Label");
        btnLabelObj.transform.SetParent(btnObj.transform, false);
        TextMeshProUGUI btnTmp = btnLabelObj.AddComponent<TextMeshProUGUI>();
        btnTmp.text = "Clear Weapons";
        btnTmp.alignment = TextAlignmentOptions.Center;
        btnTmp.fontSize = 24f;
        btnTmp.color = Color.white;

        RectTransform lblRt = btnLabelObj.GetComponent<RectTransform>();
        lblRt.anchorMin = Vector2.zero;
        lblRt.anchorMax = Vector2.one;
        lblRt.offsetMin = Vector2.zero;
        lblRt.offsetMax = Vector2.zero;

        return mgr;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    private static void EnsureEventSystemInCurrentOrNewScene()
    {
        EnsureEventSystem();
    }
}
#endif

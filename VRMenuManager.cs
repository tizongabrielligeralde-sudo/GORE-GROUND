using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class VRMenuManager : MonoBehaviour
{
    [Header("Core Systems")]
    public VRHeadTracker headTracker;
    public HandTrackingMgr leftHand;
    public HandTrackingMgr rightHand;
    public Transform cameraTransform;

    [Header("Menu Canvas & Gaze")]
    public GameObject menuPanel;
    public Image gazeProgressRing;
    public float gazeClickTime = 1.2f;

    [Header("Settings Sliders & Dropdowns")]
    public Slider ipdSlider;
    public Slider fovSlider;
    public Slider gyroSensitivitySlider;
    public TMP_Dropdown trackingQualityDropdown;
    public TMP_Dropdown graphicsQualityDropdown; // 0 = Low, 1 = Medium, 2 = High

    [Header("Weapon Spawner")]
    public Transform weaponSpawnPoint;
    public GameObject[] weaponPrefabs;
    public float spawnSpacing = 0.25f;

    private readonly List<GameObject> spawnedWeapons = new List<GameObject>();
    private float gazeTimer = 0f;
    private Button currentHoveredButton;

    void Start()
    {
        if (ipdSlider != null)
            ipdSlider.onValueChanged.AddListener(val => headTracker.ApplyLensSettings(val, headTracker.fov));

        if (fovSlider != null)
            fovSlider.onValueChanged.AddListener(val => headTracker.ApplyLensSettings(headTracker.ipd, val));

        if (gyroSensitivitySlider != null

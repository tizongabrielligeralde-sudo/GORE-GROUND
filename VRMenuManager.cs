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
    public TMP_Dropdown cameraQualityDropdown;  // 0 = Low (Fast), 1 = High (Detailed)
    public TMP_Dropdown cameraFacingDropdown;   // 0 = Rear, 1 = Front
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

        if (gyroSensitivitySlider != null)
            gyroSensitivitySlider.onValueChanged.AddListener(val => headTracker.gyroSensitivity = val);

        if (trackingQualityDropdown != null)
        {
            trackingQualityDropdown.onValueChanged.AddListener(index => {
                var quality = (HandTrackingMgr.TrackingQuality)index;
                if (leftHand != null) leftHand.SetTrackingQuality(quality);
                if (rightHand != null) rightHand.SetTrackingQuality(quality);
            });
        }

        if (cameraQualityDropdown != null)
        {
            cameraQualityDropdown.onValueChanged.AddListener(SetCameraQuality);
            SetCameraQuality(cameraQualityDropdown.value);
        }

        if (cameraFacingDropdown != null)
        {
            cameraFacingDropdown.onValueChanged.AddListener(SetCameraFacing);
            SetCameraFacing(cameraFacingDropdown.value);
        }

        if (graphicsQualityDropdown != null)
        {
            graphicsQualityDropdown.onValueChanged.AddListener(SetGraphicsQuality);
            SetGraphicsQuality(graphicsQualityDropdown.value);
        }
    }

    public void SetCameraQuality(int index)
    {
        var camQuality = (HandTrackingMgr.CameraQualityMode)Mathf.Clamp(index, 0, 1);
        if (leftHand != null) leftHand.SetCameraQuality(camQuality);
        if (rightHand != null) rightHand.SetCameraQuality(camQuality);
    }

    public void SetCameraFacing(int index)
    {
        var facing = (HandTrackingMgr.CameraFacing)Mathf.Clamp(index, 0, 1);
        if (leftHand != null) leftHand.SetCameraFacing(facing);
        if (rightHand != null) rightHand.SetCameraFacing(facing);
    }

    public void SetGraphicsQuality(int levelIndex)
    {
        int clampedLevel = Mathf.Clamp(levelIndex, 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(clampedLevel, true);

        switch (clampedLevel)
        {
            case 0: // Low
                Application.targetFrameRate = 60;
                QualitySettings.resolutionScale = 0.75f;
                QualitySettings.shadows = ShadowQuality.Disable;
                break;

            case 1: // Medium
                Application.targetFrameRate = 60;
                QualitySettings.resolutionScale = 1.0f;
                QualitySettings.shadows = ShadowQuality.HardOnly;
                break;

            case 2: // High
                Application.targetFrameRate = 90;
                QualitySettings.resolutionScale = 1.2f;
                QualitySettings.shadows = ShadowQuality.All;
                break;
        }
    }

    void Update()
    {
        HandleGazeInteraction();
    }

    void HandleGazeInteraction()
    {
        if (cameraTransform == null) return;

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, 10f))
        {
            Button btn = hit.collider.GetComponent<Button>();
            if (btn != null)
            {
                if (currentHoveredButton != btn)
                {
                    currentHoveredButton = btn;
                    gazeTimer = 0f;
                }

                gazeTimer += Time.deltaTime;
                if (gazeProgressRing != null)
                    gazeProgressRing.fillAmount = gazeTimer / gazeClickTime;

                if (gazeTimer >= gazeClickTime)
                {
                    btn.onClick.Invoke();
                    gazeTimer = 0f;
                }
                return;
            }
        }

        currentHoveredButton = null;
        gazeTimer = 0f;
        if (gazeProgressRing != null)
            gazeProgressRing.fillAmount = 0f;
    }

    public void ToggleMenu()
    {
        if (menuPanel != null)
            menuPanel.SetActive(!menuPanel.activeSelf);
    }

    public void SpawnWeapon(int index)
    {
        if (weaponPrefabs == null || index < 0 || index >= weaponPrefabs.Length || weaponSpawnPoint == null)
            return;

        if (weaponPrefabs[index] == null)
            return;

        CleanupNullEntries();
        Vector3 offset = weaponSpawnPoint.right * (spawnedWeapons.Count % 4) * spawnSpacing;
        GameObject weapon = Instantiate(weaponPrefabs[index], weaponSpawnPoint.position + offset, weaponSpawnPoint.rotation);
        spawnedWeapons.Add(weapon);
    }

    public void ClearWeapons()
    {
        for (int i = spawnedWeapons.Count - 1; i >= 0; i--)
        {
            if (spawnedWeapons[i] != null)
            {
                Destroy(spawnedWeapons[i]);
            }
        }
        spawnedWeapons.Clear();
    }

    private void CleanupNullEntries()
    {
        for (int i = spawnedWeapons.Count - 1; i >= 0; i--)
        {
            if (spawnedWeapons[i] == null)
            {
                spawnedWeapons.RemoveAt(i);
            }
        }
    }
}

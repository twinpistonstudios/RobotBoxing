using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace IronKnuckle.Core
{
    public class GraphicsSettingsManager : MonoBehaviour
    {
        public static GraphicsSettingsManager Instance { get; private set; }
        private static readonly int DisableOutlineId = Shader.PropertyToID("_DisableOutline");

        public FPSOverlay FpsOverlay { get; private set; }

        public const float MinRenderScale = 0.55f;
        /// <summary>Above 1 the frame is rendered larger and scaled down (supersampling).</summary>
        public const float MaxRenderScale = 2.0f;
        private const int CurrentGraphicsDefaultsVersion = 2;
        private static readonly int RealismId = Shader.PropertyToID("_IK_Realism");

        /// <summary>
        /// Moves desktop players onto the Ultra preset once. Returns true if the save changed.
        /// Mobile keeps its battery-friendly default.
        /// </summary>
        public static bool UpgradeGraphicsDefaults(PlayerSaveData save)
        {
            if (save == null || save.graphicsDefaultsVersion >= CurrentGraphicsDefaultsVersion) return false;
            if (save.graphicsDefaultsVersion < 1 && !Application.isMobilePlatform) ApplyPresetToData(save, 3);
            if (save.graphicsDefaultsVersion < 2)
            {
                // v2: realistic metal robots; cartoon outlines fight the realistic look, so they start off.
                save.realisticRobots = true;
                save.outlinesEnabled = false;
            }
            save.graphicsDefaultsVersion = CurrentGraphicsDefaultsVersion;
            return true;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            FpsOverlay = gameObject.AddComponent<FPSOverlay>();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.SaveData != null)
            {
                ApplySettings(gm.SaveData);
            }
        }

        public static void ApplyPresetToData(PlayerSaveData save, int presetIndex)
        {
            if (save == null) return;
            save.graphicsQuality = Mathf.Clamp(presetIndex, 0, 3);
            switch (save.graphicsQuality)
            {
                case 0: // Low (Battery Saver)
                    save.renderScale = 0.70f;
                    save.postProcessingEnabled = false;
                    save.bloomEnabled = false;
                    save.outlinesEnabled = !save.realisticRobots;
                    save.shadowsEnabled = false;
                    save.targetFps = 30;
                    break;
                case 1: // Medium
                    save.renderScale = 0.85f;
                    save.postProcessingEnabled = true;
                    save.bloomEnabled = false;
                    save.outlinesEnabled = !save.realisticRobots;
                    save.shadowsEnabled = true;
                    save.targetFps = 60;
                    break;
                case 2: // High
                    save.renderScale = 1.0f;
                    save.postProcessingEnabled = true;
                    save.bloomEnabled = true;
                    save.outlinesEnabled = !save.realisticRobots;
                    save.shadowsEnabled = true;
                    save.targetFps = 60;
                    break;
                case 3: // Ultra: supersampled on desktop for the sharpest edges
                    save.renderScale = Application.isMobilePlatform ? 1.0f : 1.5f;
                    save.postProcessingEnabled = true;
                    save.bloomEnabled = true;
                    save.outlinesEnabled = !save.realisticRobots;
                    save.shadowsEnabled = true;
                    save.targetFps = 120;
                    break;
            }
        }

        public void ApplySettings(PlayerSaveData save)
        {
            if (save == null) return;

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Clamp(save.targetFps, 30, 120);

            // Global toon outline toggle (0 = enabled, 1 = disabled)
            Shader.SetGlobalFloat(DisableOutlineId, save.outlinesEnabled ? 0f : 1f);
            Shader.SetGlobalFloat(RealismId, save.realisticRobots ? 1f : 0f);

            // URP Pipeline adjustments
            int q = save.graphicsQuality;
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urpAsset != null)
            {
                urpAsset.renderScale = Mathf.Clamp(save.renderScale, MinRenderScale, MaxRenderScale);
                // Below 100% use FSR instead of a blurry bilinear stretch.
                urpAsset.upscalingFilter = urpAsset.renderScale < 0.99f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
                urpAsset.msaaSampleCount = q >= 2 ? 4 : (q >= 1 ? 2 : 1);
                urpAsset.shadowDistance = save.shadowsEnabled ? (q >= 2 ? 32f : 18f) : 0f;
                urpAsset.mainLightShadowmapResolution = q >= 3 ? 4096 : (q >= 2 ? 2048 : 1024);
                urpAsset.shadowCascadeCount = q >= 2 ? 4 : (q >= 1 ? 2 : 1);
            }

            // Sharper textures at grazing angles (ring canvas, floor grid).
            QualitySettings.anisotropicFiltering = q >= 2 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;

            // Post-processing and edge smoothing on every scene camera.
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var ucd = cam.GetUniversalAdditionalCameraData();
                if (ucd == null || ucd.renderType != CameraRenderType.Base) continue;
                ucd.renderPostProcessing = save.postProcessingEnabled;
                ucd.antialiasing = q >= 2 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                    : (q >= 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None);
                ucd.antialiasingQuality = AntialiasingQuality.High;
            }

            // Scene Volume Bloom override
            var volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            foreach (var vol in volumes)
            {
                if (vol != null && vol.sharedProfile != null && vol.sharedProfile.TryGet<Bloom>(out var bloom))
                {
                    bloom.active = save.postProcessingEnabled && save.bloomEnabled;
                }
            }

            // Main directional light shadows
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional && l.name.Contains("Key"))
                {
                    l.shadows = save.shadowsEnabled ? LightShadows.Soft : LightShadows.None;
                }
            }

            if (FpsOverlay != null)
            {
                FpsOverlay.SetVisible(save.showFpsCounter);
            }
        }
    }
}

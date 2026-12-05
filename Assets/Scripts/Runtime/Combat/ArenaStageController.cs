using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    public class ArenaStageController : MonoBehaviour
    {
        public Renderer ringFloorRenderer;
        public Material[] themeFloorMaterials = new Material[7];
        public GameObject[] themeStageGroups = new GameObject[7];
        public Light keyLight;
        public Light rimLight;

        public void ApplyTheme(ArenaTheme theme)
        {
            int idx = Mathf.Clamp((int)theme, 0, 6);

            if (ringFloorRenderer != null && themeFloorMaterials != null && idx < themeFloorMaterials.Length && themeFloorMaterials[idx] != null)
            {
                ringFloorRenderer.sharedMaterial = themeFloorMaterials[idx];
            }

            if (themeStageGroups != null)
            {
                for (int i = 0; i < themeStageGroups.Length; i++)
                {
                    if (themeStageGroups[i] != null)
                        themeStageGroups[i].SetActive(i == idx);
                }
            }

            switch (theme)
            {
                case ArenaTheme.RustpitCage:
                    RenderSettings.fogColor = new Color(0.16f, 0.10f, 0.06f);
                    RenderSettings.fogDensity = 0.012f;
                    if (keyLight != null) { keyLight.color = new Color(1.0f, 0.88f, 0.72f); keyLight.intensity = 1.9f; }
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.56f, 0.20f);
                    break;
                case ArenaTheme.GasworksRefinery:
                    RenderSettings.fogColor = new Color(0.08f, 0.10f, 0.09f);
                    RenderSettings.fogDensity = 0.014f;
                    if (keyLight != null) { keyLight.color = new Color(1.0f, 0.82f, 0.58f); keyLight.intensity = 1.8f; }
                    if (rimLight != null) rimLight.color = new Color(0.24f, 0.82f, 0.72f);
                    break;
                case ArenaTheme.RedCanyonConvoy:
                    RenderSettings.fogColor = new Color(0.26f, 0.11f, 0.06f);
                    RenderSettings.fogDensity = 0.010f;
                    if (keyLight != null) { keyLight.color = new Color(1.0f, 0.84f, 0.68f); keyLight.intensity = 2.15f; }
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.42f, 0.16f);
                    break;
                case ArenaTheme.CitadelThunderdome:
                    RenderSettings.fogColor = new Color(0.11f, 0.05f, 0.05f);
                    RenderSettings.fogDensity = 0.013f;
                    if (keyLight != null) { keyLight.color = new Color(1.0f, 0.90f, 0.74f); keyLight.intensity = 2.0f; }
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.28f, 0.14f);
                    break;
                case ArenaTheme.SolarSaltFlats:
                    RenderSettings.fogColor = new Color(0.46f, 0.42f, 0.35f);
                    RenderSettings.fogDensity = 0.008f;
                    if (keyLight != null) { keyLight.color = new Color(1.0f, 0.96f, 0.88f); keyLight.intensity = 2.35f; }
                    if (rimLight != null) rimLight.color = new Color(0.32f, 0.88f, 1.0f);
                    break;
                case ArenaTheme.SunkenSubwayPit:
                    RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.10f);
                    RenderSettings.fogDensity = 0.018f;
                    if (keyLight != null) { keyLight.color = new Color(0.74f, 0.88f, 1.0f); keyLight.intensity = 1.65f; }
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.78f, 0.18f);
                    break;
                case ArenaTheme.UndergroundBloodRing:
                    RenderSettings.fogColor = new Color(0.09f, 0.02f, 0.04f);
                    RenderSettings.fogDensity = 0.020f;
                    if (keyLight != null) { keyLight.color = new Color(1.0f, 0.62f, 0.62f); keyLight.intensity = 1.75f; }
                    if (rimLight != null) rimLight.color = new Color(0.95f, 0.14f, 0.32f);
                    break;
            }
            if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
        }
    }
}

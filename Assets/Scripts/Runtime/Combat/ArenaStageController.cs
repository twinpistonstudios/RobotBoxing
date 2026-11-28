using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    public class ArenaStageController : MonoBehaviour
    {
        public Renderer ringFloorRenderer;
        public Material[] themeFloorMaterials = new Material[4];
        public GameObject[] themeStageGroups = new GameObject[4];
        public Light keyLight;
        public Light rimLight;

        public void ApplyTheme(ArenaTheme theme)
        {
            int idx = Mathf.Clamp((int)theme, 0, 3);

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
                    if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
                    if (keyLight != null) keyLight.color = new Color(1.0f, 0.88f, 0.72f);
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.56f, 0.20f);
                    break;
                case ArenaTheme.GasworksRefinery:
                    RenderSettings.fogColor = new Color(0.09f, 0.08f, 0.07f);
                    if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
                    if (keyLight != null) keyLight.color = new Color(1.0f, 0.82f, 0.58f);
                    if (rimLight != null) rimLight.color = new Color(0.24f, 0.82f, 0.72f);
                    break;
                case ArenaTheme.RedCanyonConvoy:
                    RenderSettings.fogColor = new Color(0.24f, 0.10f, 0.06f);
                    if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
                    if (keyLight != null) keyLight.color = new Color(1.0f, 0.84f, 0.68f);
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.42f, 0.16f);
                    break;
                case ArenaTheme.CitadelThunderdome:
                    RenderSettings.fogColor = new Color(0.11f, 0.05f, 0.05f);
                    if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
                    if (keyLight != null) keyLight.color = new Color(1.0f, 0.90f, 0.74f);
                    if (rimLight != null) rimLight.color = new Color(1.0f, 0.28f, 0.14f);
                    break;
            }
        }
    }
}

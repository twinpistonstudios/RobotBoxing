using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronKnuckle.EditorTools
{
    /// <summary>
    /// Copies the Effekseer sample effects that CombatFx uses into Resources/Effects (so they ship with the player)
    /// and makes sure the URP renderers carry the Effekseer render feature. Safe to run repeatedly.
    /// </summary>
    public static class CombatFxSetup
    {
        private const string Src = "Assets/Effekseer/Example/Effects/";
        private const string Dst = "Assets/Resources/Effects/";

        private static readonly (string from, string to)[] Map =
        {
            ("Simple_Ring_Shape1.asset", "Fx_Ring.asset"),
            ("Simple_Distortion.asset", "Fx_Wave.asset"),
            ("Laser01.asset", "Fx_Beam.asset"),
            ("Simple_Sprite_BillBoard.asset", "Fx_Burst.asset"),
        };

        [MenuItem("Tools/Iron Knuckle/Combat FX: Efektleri Hazirla")]
        public static void Run()
        {
            Directory.CreateDirectory(Dst);
            foreach (var (from, to) in Map)
            {
                if (File.Exists(Dst + to)) continue;
                if (!AssetDatabase.CopyAsset(Src + from, Dst + to))
                    Debug.LogWarning("[CombatFxSetup] Efekt kopyalanamadi: " + from);
            }
            // EffekseerURPSetup.Run() is intentionally NOT called: with Direct3D12 the Effekseer URP render feature blacks out the player.
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}

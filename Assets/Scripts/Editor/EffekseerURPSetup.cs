using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace IronKnuckle.EditorTools
{
    /// <summary>Adds the Effekseer URP render pass feature to the project's URP renderers (Effekseer needs it to draw in URP).</summary>
    public static class EffekseerURPSetup
    {
        private static readonly string[] RendererPaths =
        {
            "Assets/Settings/PC_Renderer.asset",
            "Assets/Settings/Mobile_Renderer.asset",
        };

        [MenuItem("Tools/Iron Knuckle/Effekseer: URP Render Feature Ekle")]
        public static void Run()
        {
            var featureType = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } })
                .FirstOrDefault(t => t.Name == "EffekseerURPRenderPassFeature");
            if (featureType == null) { Debug.LogError("EffekseerURPRenderPassFeature bulunamadi (Effekseer URP derlenmedi mi?)"); return; }

            foreach (var path in RendererPaths)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null) { Debug.LogWarning("Renderer yok: " + path); continue; }
                if (data.rendererFeatures.Any(f => f != null && f.GetType() == featureType)) { Debug.Log("Zaten ekli: " + path); continue; }

                var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(featureType);
                feature.name = "EffekseerURPRenderPassFeature";
                AssetDatabase.AddObjectToAsset(feature, data);

                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(data);
                Debug.Log("Effekseer feature eklendi: " + path);
            }
            AssetDatabase.SaveAssets();
        }
    }
}

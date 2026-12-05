using System;
using System.Collections.Generic;
using System.IO;
using IronKnuckle.Combat;
using IronKnuckle.Data;
using IronKnuckle.Robot;
using IronKnuckle.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace IronKnuckle.Editor
{
    public static class RobotBoxingProjectBuilder
    {
        private const string DataRoot = "Assets/Data";
        private const string MaterialsRoot = "Assets/Art/Materials";
        private const string ScenesRoot = "Assets/Scenes";

        [MenuItem("Tools/Iron Knuckle/Rebuild Full Project")]
        public static void BuildAllMenu()
        {
            BuildAll();
            Debug.Log("[RobotBoxingProjectBuilder] Full project rebuild completed successfully.");
        }

        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[RobotBoxingProjectBuilder] Batch build finished cleanly.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[RobotBoxingProjectBuilder] Batch build failed: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildAll()
        {
            EnsureFolders();
            ConfigureAllTextureImporters();
            var db = CreateMaterialsAndDatabase();
            var volProfile = CreateOrUpdateVolumeProfile();
            BuildMainMenuScene(db, volProfile);
            WastelandContentBuilder.BuildWastelandHubScene(db, volProfile);
            BuildGarageScene(db, volProfile);
            BuildArenaScene(db, volProfile);
            ConfigureProjectSettings();
            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/Resources",
                "Assets/Settings",
                DataRoot,
                DataRoot + "/Skeletons",
                DataRoot + "/Parts",
                DataRoot + "/Presets",
                DataRoot + "/Abilities",
                DataRoot + "/Colors",
                DataRoot + "/Opponents",
                MaterialsRoot,
                ScenesRoot
            };
            foreach (var d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    string folder = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, folder);
                }
            }
        }

        private static void ConfigureAllTextureImporters()
        {
            string[] uiGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/UI" });
            foreach (string guid in uiGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool changed = false;
                if (imp.textureType != TextureImporterType.Sprite)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (imp.spriteImportMode != SpriteImportMode.Single)
                {
                    imp.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                if (path.Contains("ui_panel") || path.Contains("ui_button") || path.Contains("ui_bar") || path.Contains("ui_btn_combat"))
                {
                    Vector4 targetBorder = path.Contains("ui_btn_combat")
                        ? new Vector4(48, 48, 48, 48)
                        : (path.Contains("ui_bar") ? new Vector4(12, 12, 12, 12) : new Vector4(28, 28, 28, 28));
                    if (imp.spriteBorder != targetBorder)
                    {
                        imp.spriteBorder = targetBorder;
                        changed = true;
                    }
                    if (imp.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        imp.textureCompression = TextureImporterCompression.Uncompressed;
                        changed = true;
                    }
                    var tSettings = new TextureImporterSettings();
                    imp.ReadTextureSettings(tSettings);
                    if (tSettings.spriteMeshType != SpriteMeshType.FullRect)
                    {
                        tSettings.spriteMeshType = SpriteMeshType.FullRect;
                        imp.SetTextureSettings(tSettings);
                        changed = true;
                    }
                }
                if (changed) imp.SaveAndReimport();
            }

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Textures" });
            foreach (string guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool changed = false;
                if (path.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (imp.textureType != TextureImporterType.NormalMap)
                    {
                        imp.textureType = TextureImporterType.NormalMap;
                        changed = true;
                    }
                }
                else if (path.EndsWith("_mask.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (imp.sRGBTexture)
                    {
                        imp.sRGBTexture = false;
                        changed = true;
                    }
                }
                else if (path.EndsWith("visor_faces_atlas.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (imp.wrapMode != TextureWrapMode.Clamp)
                    {
                        imp.wrapMode = TextureWrapMode.Clamp;
                        changed = true;
                    }
                }
                else if (path.Contains("/SeriA/") || path.Contains("/SeriB/"))
                {
                    if (imp.wrapMode != TextureWrapMode.Repeat)
                    {
                        imp.wrapMode = TextureWrapMode.Repeat;
                        changed = true;
                    }
                    if (!imp.sRGBTexture)
                    {
                        imp.sRGBTexture = true;
                        changed = true;
                    }
                }
                else if (path.Contains("finish_"))
                {
                    if (imp.wrapMode != TextureWrapMode.Repeat)
                    {
                        imp.wrapMode = TextureWrapMode.Repeat;
                        changed = true;
                    }
                    if (imp.anisoLevel < 4)
                    {
                        imp.anisoLevel = 4;
                        changed = true;
                    }
                }
                if (changed) imp.SaveAndReimport();
            }

            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Models/Parts" });
            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                bool changed = false;
                if (imp.importNormals != ModelImporterNormals.Import)
                {
                    imp.importNormals = ModelImporterNormals.Import;
                    changed = true;
                }
                if (imp.importTangents != ModelImporterTangents.CalculateMikk)
                {
                    imp.importTangents = ModelImporterTangents.CalculateMikk;
                    changed = true;
                }
                if (imp.indexFormat != ModelImporterIndexFormat.Auto)
                {
                    imp.indexFormat = ModelImporterIndexFormat.Auto;
                    changed = true;
                }
                if (changed) imp.SaveAndReimport();
            }
        }

        private static Mesh LoadMesh(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var obj in all)
            {
                if (obj is Mesh mesh) return mesh;
            }
            Debug.LogWarning("Mesh not found at: " + path);
            return null;
        }

        private static Sprite LoadUISprite(string fileName) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/" + fileName);
        private static Sprite LoadPartIcon(string fileName) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/PartIcons/" + fileName);

        private static Material CreateOrUpdateMaterial(string fileName, Shader shader, Action<Material> configure)
        {
            string path = MaterialsRoot + "/" + fileName;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            configure?.Invoke(mat);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static VolumeProfile CreateOrUpdateVolumeProfile()
        {
            string path = "Assets/Settings/IronKnuckleVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(0.90f);
            bloom.intensity.Override(0.58f);
            bloom.scatter.Override(0.65f);
            bloom.highQualityFiltering.Override(false);

            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.Override(0.28f);
            vig.smoothness.Override(0.48f);

            if (!profile.TryGet<ColorAdjustments>(out var col)) col = profile.Add<ColorAdjustments>(true);
            col.active = true;
            col.contrast.Override(14f);
            col.saturation.Override(18f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static GameDatabase CreateMaterialsAndDatabase()
        {
            Shader toonShader = Shader.Find("IronKnuckle/StylizedRobotToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader visorShader = Shader.Find("IronKnuckle/VisorEmissive") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

            var armorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/armor_stylized_albedo.png");
            var armorNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/armor_stylized_normal.png");
            var gunmetalTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/finish_gunmetal_albedo.png");
            var gunmetalNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/finish_gunmetal_normal.png");
            var gunmetalMask = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/finish_gunmetal_mask.png");

            string[] finishSlugs =
            {
                "matte", "chrome", "carbon", "hazard", "circuit",
                "scarred", "hex", "shogun", "magma", "champ"
            };
            var finishAlbedos = new Texture2D[finishSlugs.Length];
            var finishNormals = new Texture2D[finishSlugs.Length];
            var finishMasks = new Texture2D[finishSlugs.Length];
            for (int f = 0; f < finishSlugs.Length; f++)
            {
                finishAlbedos[f] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/finish_{finishSlugs[f]}_albedo.png");
                finishNormals[f] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/finish_{finishSlugs[f]}_normal.png");
                finishMasks[f] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/finish_{finishSlugs[f]}_mask.png");
            }

            var hazardTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/hazard_stripes.png");
            var ringTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/ring_canvas.png");
            var garageFloorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/garage_floor_grid.png");
            var billboardTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_billboard.png");
            var visorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/visor_faces_atlas.png");
            var rustpitTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_rustpit_floor.png");
            var refineryTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_refinery_floor.png");
            var canyonTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_canyon_floor.png");
            var citadelTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_citadel_floor.png");
            var wastelandTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/wasteland_terrain.png");

            var matRobot = CreateOrUpdateMaterial("Mat_RobotBase.mat", toonShader, m =>
            {
                m.SetTexture("_BaseMap", finishAlbedos[0] ?? armorTex);
                m.SetTexture("_BumpMap", finishNormals[0] ?? armorNorm);
                m.SetTexture("_MaskMap", finishMasks[0]);
                m.SetFloat("_BumpScale", 1.35f);
                m.SetFloat("_AOStrength", 0.85f);
                m.SetFloat("_EdgeWearBoost", 0.45f);
                m.SetFloat("_UseTriplanar", 1f);
                m.SetFloat("_FinishTiling", 2.4f);
                m.SetFloat("_RustAmount", 0.10f);
                m.SetFloat("_OriginalBlend", 0f);
                m.SetColor("_BaseColor", new Color(0.56f, 0.32f, 0.20f, 1f));
                m.SetColor("_ShadeTint", new Color(0.48f, 0.48f, 0.52f, 1f));
                m.SetColor("_TopTint", new Color(1.06f, 1.04f, 1.02f, 1f));
                m.SetColor("_BottomTint", new Color(0.74f, 0.74f, 0.78f, 1f));
                m.SetFloat("_GradStrength", 0.25f);
                m.SetFloat("_Steps", 4f);
                m.SetFloat("_MetallicSpec", 1.05f);
                m.SetColor("_HorizonSheenColor", new Color(0.96f, 0.58f, 0.22f, 1f));
                m.SetColor("_RimSecondaryColor", new Color(1.0f, 0.42f, 0.12f, 1f));
                m.SetFloat("_OutlineWidth", 0.011f);
            });

            var matGunmetal = CreateOrUpdateMaterial("Mat_GunmetalBase.mat", toonShader, m =>
            {
                m.SetTexture("_BaseMap", gunmetalTex ?? finishAlbedos[1]);
                m.SetTexture("_BumpMap", gunmetalNorm ?? armorNorm);
                m.SetTexture("_MaskMap", gunmetalMask ?? finishMasks[1]);
                m.SetFloat("_BumpScale", 1.25f);
                m.SetFloat("_AOStrength", 0.88f);
                m.SetFloat("_EdgeWearBoost", 0.48f);
                m.SetFloat("_UseTriplanar", 1f);
                m.SetFloat("_FinishTiling", 2.4f);
                m.SetFloat("_RustAmount", 0.10f);
                m.SetFloat("_OriginalBlend", 0f);
                m.SetColor("_BaseColor", new Color(0.24f, 0.24f, 0.26f, 1f));
                m.SetColor("_ShadeTint", new Color(0.48f, 0.48f, 0.52f, 1f));
                m.SetColor("_TopTint", new Color(1.06f, 1.04f, 1.02f, 1f));
                m.SetColor("_BottomTint", new Color(0.74f, 0.74f, 0.78f, 1f));
                m.SetFloat("_GradStrength", 0.25f);
                m.SetFloat("_Steps", 4f);
                m.SetFloat("_MetallicSpec", 1.45f);
                m.SetFloat("_SpecSmoothness", 0.78f);
                m.SetColor("_HorizonSheenColor", new Color(0.92f, 0.54f, 0.22f, 1f));
                m.SetFloat("_OutlineWidth", 0.009f);
            });

            var matEmissive = CreateOrUpdateMaterial("Mat_EmissiveBase.mat", toonShader, m =>
            {
                m.SetTexture("_BaseMap", armorTex);
                m.SetColor("_BaseColor", new Color(1f, 0.48f, 0.10f, 1f));
                m.SetColor("_EmissionColor", new Color(1.65f, 0.65f, 0.12f, 1f));
                m.SetFloat("_Steps", 2f);
                m.SetFloat("_OutlineWidth", 0.007f);
            });

            var matTrim = CreateOrUpdateMaterial("Mat_TrimBase.mat", toonShader, m =>
            {
                m.SetTexture("_BaseMap", finishAlbedos[1] ?? armorTex);
                m.SetTexture("_BumpMap", finishNormals[1] ?? armorNorm);
                m.SetTexture("_MaskMap", finishMasks[1]);
                m.SetFloat("_BumpScale", 1.15f);
                m.SetFloat("_AOStrength", 0.80f);
                m.SetFloat("_EdgeWearBoost", 0.55f);
                m.SetFloat("_UseTriplanar", 1f);
                m.SetFloat("_FinishTiling", 2.6f);
                m.SetFloat("_RustAmount", 0.08f);
                m.SetFloat("_OriginalBlend", 0f);
                m.SetColor("_BaseColor", new Color(0.84f, 0.60f, 0.24f, 1f));
                m.SetColor("_ShadeTint", new Color(0.48f, 0.48f, 0.52f, 1f));
                m.SetColor("_TopTint", new Color(1.06f, 1.04f, 1.02f, 1f));
                m.SetColor("_BottomTint", new Color(0.74f, 0.74f, 0.78f, 1f));
                m.SetFloat("_GradStrength", 0.22f);
                m.SetFloat("_Steps", 4f);
                m.SetFloat("_MetallicSpec", 1.65f);
                m.SetFloat("_SpecSmoothness", 0.76f);
                m.SetColor("_HorizonSheenColor", new Color(1.0f, 0.72f, 0.32f, 1f));
                m.SetFloat("_OutlineWidth", 0.008f);
            });

            var matVisor = CreateOrUpdateMaterial("Mat_VisorBase.mat", visorShader, m =>
            {
                m.SetTexture("_BaseMap", visorTex);
                m.SetColor("_Color", new Color(1.0f, 0.52f, 0.14f, 1f));
                m.SetFloat("_EmissionStrength", 2.2f);
            });

            CreateOrUpdateMaterial("Mat_RingCanvas.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", ringTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.30f);
            });

            CreateOrUpdateMaterial("Mat_GarageFloor.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", garageFloorTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.48f);
            });

            CreateOrUpdateMaterial("Mat_ArenaMetal.mat", toonShader, m =>
            {
                m.SetTexture("_BaseMap", armorTex);
                m.SetTexture("_BumpMap", armorNorm);
                m.SetColor("_BaseColor", new Color(0.18f, 0.22f, 0.30f, 1f));
                m.SetFloat("_OutlineWidth", 0.008f);
            });

            CreateOrUpdateMaterial("Mat_Hazard.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", hazardTex);
                m.SetColor("_BaseColor", Color.white);
            });

            CreateOrUpdateMaterial("Mat_Billboard.mat", urpUnlit, m =>
            {
                m.SetTexture("_BaseMap", billboardTex);
                m.SetColor("_BaseColor", new Color(0.92f, 0.98f, 1.0f, 1f));
            });

            CreateOrUpdateMaterial("Mat_RingGlow.mat", urpUnlit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.08f, 0.85f, 1.0f, 1f));
            });

            CreateOrUpdateMaterial("Mat_ArenaFloor.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", rustpitTex);
                m.SetColor("_BaseColor", new Color(0.88f, 0.80f, 0.72f, 1f));
                m.SetFloat("_Smoothness", 0.35f);
            });

            CreateOrUpdateMaterial("Mat_ArenaRustpit.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", rustpitTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.30f);
            });

            CreateOrUpdateMaterial("Mat_ArenaRefinery.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", refineryTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.48f);
            });

            CreateOrUpdateMaterial("Mat_ArenaCanyon.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", canyonTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.22f);
            });

            CreateOrUpdateMaterial("Mat_ArenaCitadel.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", citadelTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.42f);
            });

            var saltflatsTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_saltflats.png");
            var subwayTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_subway.png");
            var undergroundTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_underground.png");

            CreateOrUpdateMaterial("Mat_ArenaSaltFlats.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", saltflatsTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.25f);
            });

            CreateOrUpdateMaterial("Mat_ArenaSubway.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", subwayTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.36f);
            });

            CreateOrUpdateMaterial("Mat_ArenaUnderground.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", undergroundTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.48f);
            });

            CreateOrUpdateMaterial("Mat_WastelandTerrain.mat", urpLit, m =>
            {
                m.SetTexture("_BaseMap", wastelandTex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.14f);
            });

            CreateOrUpdateMaterial("Mat_LightCone.mat", urpUnlit, m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetColor("_BaseColor", new Color(0.38f, 0.84f, 1.0f, 0.075f));
            });

            CreateOrUpdateMaterial("Mat_RingRopeRed.mat", urpLit, m => m.SetColor("_BaseColor", new Color(0.92f, 0.20f, 0.22f, 1f)));
            CreateOrUpdateMaterial("Mat_RingRopeWhite.mat", urpLit, m => m.SetColor("_BaseColor", new Color(0.94f, 0.96f, 1f, 1f)));
            CreateOrUpdateMaterial("Mat_RingRopeBlue.mat", urpLit, m => m.SetColor("_BaseColor", new Color(0.18f, 0.56f, 0.98f, 1f)));

            // Wasteland Spectator Crowd & Brazier Flame Materials (GPU-Instanced)
            CreateOrUpdateMaterial("Mat_CrowdRust.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.56f, 0.34f, 0.22f, 1f));
                m.SetFloat("_Smoothness", 0.25f);
            });
            CreateOrUpdateMaterial("Mat_CrowdScrap.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.28f, 0.30f, 0.34f, 1f));
                m.SetFloat("_Smoothness", 0.42f);
            });
            CreateOrUpdateMaterial("Mat_CrowdOchre.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.76f, 0.56f, 0.24f, 1f));
                m.SetFloat("_Smoothness", 0.28f);
            });
            CreateOrUpdateMaterial("Mat_BrazierFlame.mat", urpUnlit, m =>
            {
                m.SetColor("_BaseColor", new Color(1.0f, 0.48f, 0.08f, 1f));
            });

            string dbPath = "Assets/Resources/GameDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(dbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<GameDatabase>();
                AssetDatabase.CreateAsset(db, dbPath);
            }

            db.visorScreenMesh = null;
            db.pelvisMesh = LoadMesh("Assets/Art/Models/Parts/skel_a01_pelvis.obj");
            db.shoulderPadMesh = LoadMesh("Assets/Art/Models/Parts/skel_a01_shoulder.obj");
            db.upperArmMesh = LoadMesh("Assets/Art/Models/Parts/skel_a01_upperarm.obj");
            db.robotBaseMaterial = matRobot;
            db.gunmetalBaseMaterial = matGunmetal;
            db.emissiveBaseMaterial = matEmissive;
            db.trimBaseMaterial = matTrim;
            db.visorBaseMaterial = matVisor;
            db.armorNormalMap = armorNorm;
            db.surfaceFinishTextures = finishAlbedos;
            db.surfaceFinishNormalMaps = finishNormals;
            db.surfaceFinishMaskMaps = finishMasks;

            var partDefaultLookup = BuildSeriADefaultMaterials();
            db.skeletons = CreateAllSkeletons(partDefaultLookup);
            db.parts = CreateAllParts(partDefaultLookup);
            db.presets = CreateAllPresets();
            db.abilities = CreateAllAbilities();
            db.colorSchemes = CreateAllColors();
            db.opponents = CreateAllOpponents();
            db.tournaments = WastelandContentBuilder.CreateAllTournaments();

            EditorUtility.SetDirty(db);
            return db;
        }

        [Serializable]
        private class SeriAMaterialManifest
        {
            public List<SeriAMatDef> materials;
            public List<SeriAPartMatMap> parts;
            public List<SeriAKineticDef> kineticParts;
        }

        [Serializable]
        private class SeriAMatDef
        {
            public string name;
            public string slug;
            public int bucket;
            public float[] baseColor;
            public float[] emissive;
            public float metallic;
            public float smoothness;
            public string albedoTexPath;
        }

        [Serializable]
        private class SeriAPartMatMap
        {
            public string objKey;
            public List<string> materialNames;
            public List<int> buckets;
        }

        [Serializable]
        private class SeriAKineticDef
        {
            public string id;
            public string parentObjKey;
            public string objKey;
            public List<string> materialNames;
            public List<int> buckets;
            public float[] localPosition;
            public string motionType;
            public float[] localAxis;
            public float idleSpeed;
            public float idleAmplitude;
            public float combatAmplitude;
            public float phaseOffset;
            public string reactTrigger;
            public bool clampPositive;
        }

        private class PartMaterialBinding
        {
            public Material[] materials;
            public int[] buckets;
            public KineticPartSpec[] kineticParts;
        }

        private static Dictionary<string, PartMaterialBinding> BuildSeriADefaultMaterials()
        {
            var result = new Dictionary<string, PartMaterialBinding>();
            LoadManifestIntoLookup("Assets/Art/Models/Parts/seri_a_materials.json", "SeriA", result);
            LoadManifestIntoLookup("Assets/Art/Models/Parts/seri_b_materials.json", "SeriB", result);
            return result;
        }

        private static void LoadManifestIntoLookup(string manifestPath, string matSubFolder, Dictionary<string, PartMaterialBinding> result)
        {
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning("[RobotBoxingProjectBuilder] Missing materials manifest at " + manifestPath);
                return;
            }

            if (!AssetDatabase.IsValidFolder(MaterialsRoot + "/" + matSubFolder))
                AssetDatabase.CreateFolder(MaterialsRoot, matSubFolder);

            var manifest = JsonUtility.FromJson<SeriAMaterialManifest>(File.ReadAllText(manifestPath));
            if (manifest == null) return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var createdMats = new Dictionary<string, Material>();
            if (manifest.materials != null)
            {
                foreach (var md in manifest.materials)
                {
                    if (md == null || string.IsNullOrEmpty(md.name)) continue;
                    string matPath = $"{MaterialsRoot}/{matSubFolder}/{md.name}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(urpLit);
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else if (mat.shader != urpLit)
                    {
                        mat.shader = urpLit;
                    }

                    Color bc = (md.baseColor != null && md.baseColor.Length >= 3)
                        ? new Color(md.baseColor[0], md.baseColor[1], md.baseColor[2], 1f)
                        : Color.gray;
                    mat.SetColor("_BaseColor", bc);

                    Texture2D tex = !string.IsNullOrEmpty(md.albedoTexPath)
                        ? AssetDatabase.LoadAssetAtPath<Texture2D>(md.albedoTexPath)
                        : null;
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetFloat("_Metallic", Mathf.Clamp01(md.metallic));
                    mat.SetFloat("_Smoothness", Mathf.Clamp01(md.smoothness));

                    bool hasEmis = md.emissive != null && md.emissive.Length >= 3 &&
                        (md.emissive[0] > 0.02f || md.emissive[1] > 0.02f || md.emissive[2] > 0.02f);
                    if (hasEmis)
                    {
                        Color em = new Color(md.emissive[0], md.emissive[1], md.emissive[2], 1f) * (md.bucket == 2 ? 1.85f : 1.0f);
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", em);
                    }
                    else
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                    createdMats[md.name] = mat;
                }
            }

            var kineticByParent = new Dictionary<string, List<KineticPartSpec>>();
            if (manifest.kineticParts != null)
            {
                foreach (var kd in manifest.kineticParts)
                {
                    if (kd == null || string.IsNullOrEmpty(kd.parentObjKey) || string.IsNullOrEmpty(kd.objKey)) continue;
                    Mesh kMesh = LoadMesh($"Assets/Art/Models/Parts/{kd.objKey}.obj");
                    if (kMesh == null)
                    {
                        Debug.LogWarning($"[RobotBoxingProjectBuilder] Missing kinetic mesh Assets/Art/Models/Parts/{kd.objKey}.obj");
                        continue;
                    }

                    int mCount = kd.materialNames != null ? kd.materialNames.Count : 0;
                    var kmats = new Material[mCount];
                    var kbkts = new int[mCount];
                    for (int i = 0; i < mCount; i++)
                    {
                        createdMats.TryGetValue(kd.materialNames[i], out kmats[i]);
                        kbkts[i] = (kd.buckets != null && i < kd.buckets.Count) ? kd.buckets[i] : (i % 4);
                    }

                    Enum.TryParse(kd.motionType, out KineticMotionType mType);
                    Enum.TryParse(kd.reactTrigger, out KineticReactTrigger rTrig);
                    Vector3 lPos = (kd.localPosition != null && kd.localPosition.Length >= 3)
                        ? new Vector3(kd.localPosition[0], kd.localPosition[1], kd.localPosition[2])
                        : Vector3.zero;
                    Vector3 lAxis = (kd.localAxis != null && kd.localAxis.Length >= 3)
                        ? new Vector3(kd.localAxis[0], kd.localAxis[1], kd.localAxis[2])
                        : Vector3.forward;

                    if (!kineticByParent.TryGetValue(kd.parentObjKey, out var kList))
                    {
                        kList = new List<KineticPartSpec>();
                        kineticByParent[kd.parentObjKey] = kList;
                    }
                    kList.Add(new KineticPartSpec
                    {
                        id = kd.id,
                        mesh = kMesh,
                        defaultMaterials = kmats,
                        submeshBuckets = kbkts,
                        localPosition = lPos,
                        motionType = mType,
                        localAxis = lAxis,
                        idleSpeed = kd.idleSpeed,
                        idleAmplitude = kd.idleAmplitude,
                        combatAmplitude = kd.combatAmplitude,
                        phaseOffset = kd.phaseOffset,
                        reactTrigger = rTrig,
                        clampPositive = kd.clampPositive
                    });
                }
            }

            if (manifest.parts != null)
            {
                foreach (var pm in manifest.parts)
                {
                    if (pm == null || string.IsNullOrEmpty(pm.objKey) || pm.materialNames == null) continue;
                    var mats = new Material[pm.materialNames.Count];
                    var bkts = new int[pm.materialNames.Count];
                    for (int i = 0; i < pm.materialNames.Count; i++)
                    {
                        createdMats.TryGetValue(pm.materialNames[i], out mats[i]);
                        bkts[i] = (pm.buckets != null && i < pm.buckets.Count) ? pm.buckets[i] : (i % 4);
                    }
                    kineticByParent.TryGetValue(pm.objKey, out var kSpecs);
                    result[pm.objKey] = new PartMaterialBinding
                    {
                        materials = mats,
                        buckets = bkts,
                        kineticParts = kSpecs != null ? kSpecs.ToArray() : Array.Empty<KineticPartSpec>()
                    };
                }
            }
        }

        private static T CreateOrLoadSO<T>(string assetPath) where T : ScriptableObject
        {
            var obj = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (obj == null)
            {
                obj = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(obj, assetPath);
            }
            return obj;
        }

        private static List<RobotSkeletonData> CreateAllSkeletons(Dictionary<string, PartMaterialBinding> matLookup)
        {
            var list = new List<RobotSkeletonData>();
            void AddSkel(string id, string name, string arch, string desc, PartRarity rarity, RobotBrand brand, string slug,
                float scale, float hp, float atk, float spd, float def, float stm, float crit, float od, int cost, int upS, int upG,
                RobotSeries series = RobotSeries.SeriA, int reqLvl = 1, int reqWins = 0)
            {
                var s = CreateOrLoadSO<RobotSkeletonData>($"{DataRoot}/Skeletons/{id}.asset");
                s.id = id;
                s.displayName = name;
                s.archetype = arch;
                s.description = desc;
                s.rarity = rarity;
                s.brand = brand;
                s.series = series;
                s.isBlackMarket = false;
                s.requiredPilotLevel = reqLvl;
                s.requiredWins = reqWins;
                s.pelvisMesh = LoadMesh($"Assets/Art/Models/Parts/skel_{slug}_pelvis.obj");
                s.shoulderMesh = LoadMesh($"Assets/Art/Models/Parts/skel_{slug}_shoulder.obj");
                s.upperArmMesh = LoadMesh($"Assets/Art/Models/Parts/skel_{slug}_upperarm.obj");
                if (matLookup != null)
                {
                    if (matLookup.TryGetValue($"skel_{slug}_pelvis", out var pb))
                    {
                        s.pelvisDefaultMaterials = pb.materials;
                        s.pelvisSubmeshBuckets = pb.buckets;
                    }
                    if (matLookup.TryGetValue($"skel_{slug}_shoulder", out var sb))
                    {
                        s.shoulderDefaultMaterials = sb.materials;
                        s.shoulderSubmeshBuckets = sb.buckets;
                    }
                    if (matLookup.TryGetValue($"skel_{slug}_upperarm", out var ub))
                    {
                        s.upperArmDefaultMaterials = ub.materials;
                        s.upperArmSubmeshBuckets = ub.buckets;
                    }
                }
                s.icon = LoadPartIcon($"icon_skel_{slug}.png");
                s.pelvisHeight = 0.96f;
                s.shoulderWidth = series == RobotSeries.SeriB ? 0.42f : 0.44f;
                s.shoulderHeight = series == RobotSeries.SeriB ? 0.50f : 0.52f;
                s.upperArmLength = 0.34f;
                s.legSpacing = series == RobotSeries.SeriB ? 0.22f : 0.24f;
                s.headHeight = 0.68f;
                s.overallScale = scale;
                s.baseStats = new RobotStats
                {
                    maxHp = hp, attack = atk, speed = spd, defense = def, stamina = stm, critChance = crit, overdriveGain = od
                };
                s.buyCostScrap = cost;
                s.upgradeBaseScrap = upS;
                s.upgradeBaseShards = upG;
                EditorUtility.SetDirty(s);
                list.Add(s);
            }

            // SERI A: Heavy & Balanced Scrap Brawlers (Exponential Costs & Tier Gates on Upper Tiers)
            AddSkel("skel_a01", "A-01 Wasteland Boxer", "Balanced Frame", "Classic rust-belt championship boxing endoskeleton with balanced reach.", PartRarity.Common, RobotBrand.Scrapworks, "a01", 1.00f, 44, 7, 7, 7, 12, 0.03f, 5, 0, 90, 5, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a02", "A-02 Ironbrawl Mk-IV", "Heavy Industrial", "Thick welded pelvis & hydraulic shoulder yokes built for slugfests.", PartRarity.Common, RobotBrand.Scrapworks, "a02", 1.01f, 54, 9, 5, 8, 14, 0.03f, 5, 190, 100, 6, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a03", "A-03 Bastion Mk-IV", "Roll-Cage Rig", "Tubular steel roll-cage skeleton offering sturdy midrange poise.", PartRarity.Common, RobotBrand.TitanForge, "a03", 1.02f, 60, 8, 6, 10, 13, 0.02f, 4, 260, 110, 7, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a04", "A-04 Ironclad Arena", "Gladiator Frame", "Chain-belted pit fighter chassis tuned for sustained pocket exchanges.", PartRarity.Rare, RobotBrand.TitanForge, "a04", 1.03f, 68, 11, 6, 12, 16, 0.04f, 6, 380, 125, 8, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a05", "A-05 Muffler Brawler", "Light Exhaust Rig", "Trimmed street frame stripped down for brisk footwork & exhaust burst.", PartRarity.Rare, RobotBrand.Scrapworks, "a05", 0.97f, 48, 9, 13, 6, 18, 0.05f, 8, 360, 120, 8, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a06", "A-06 Kanca Hurdaci", "Scavenger Hook", "Salvaged loader chassis balanced for asymmetric hook & jab pressure.", PartRarity.Rare, RobotBrand.PyroCore, "a06", 1.00f, 56, 12, 9, 8, 16, 0.06f, 7, 480, 135, 9, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a07", "A-07 Desert Radiator", "Thermal Siege", "Heavy twin-tank radiator endoskeleton cooling high-output servos.", PartRarity.Rare, RobotBrand.PyroCore, "a07", 1.04f, 76, 13, 5, 13, 20, 0.04f, 7, 620, 150, 10, RobotSeries.SeriA, 2, 2);
            AddSkel("skel_a08", "A-08 Riveted Helmet", "Pit Veteran", "Broad shouldered street veteran frame reinforced with dome rivets.", PartRarity.Epic, RobotBrand.TitanForge, "a08", 1.02f, 72, 13, 9, 13, 18, 0.06f, 8, 760, 165, 11, RobotSeries.SeriA, 1, 0);
            AddSkel("skel_a09", "A-09 Compressor Rig", "Overdrive Frame", "Pressurized twin-cylinder frame feeding rapid combo stamina.", PartRarity.Epic, RobotBrand.VoltTech, "a09", 0.99f, 64, 12, 13, 9, 24, 0.06f, 12, 920, 180, 12, RobotSeries.SeriA, 3, 4);
            AddSkel("skel_a10", "A-10 Chisel Jaw", "Hardened Bruiser", "Hardened steel hip-drum chassis anchoring crushing counters.", PartRarity.Epic, RobotBrand.TitanForge, "a10", 1.04f, 84, 15, 6, 15, 18, 0.06f, 7, 1120, 195, 13, RobotSeries.SeriA, 4, 5);
            AddSkel("skel_a11", "A-11 Coil Suspension", "Shock Absorber", "External coil-over suspension frame turning heavy hits into forward drive.", PartRarity.Epic, RobotBrand.VoltTech, "a11", 1.03f, 78, 14, 11, 14, 22, 0.07f, 10, 1360, 215, 14, RobotSeries.SeriA, 4, 6);
            AddSkel("skel_a12", "A-12 Oil Drum", "Tanker Chassis", "Heavy road-tanker drum core engineered for maximum ring durability.", PartRarity.Epic, RobotBrand.PyroCore, "a12", 1.03f, 88, 14, 7, 16, 22, 0.05f, 8, 1640, 235, 15, RobotSeries.SeriA, 5, 7);
            AddSkel("skel_a13", "A-13 Cage Mask", "Agile Counter", "Compact reinforced skeleton calibrated for lightning slips and parries.", PartRarity.Epic, RobotBrand.MantisLabs, "a13", 0.95f, 58, 13, 18, 8, 22, 0.09f, 9, 1850, 250, 16, RobotSeries.SeriA, 5, 8);
            AddSkel("skel_a14", "A-14 Jack-Fist", "Siege Colossus", "Towering heavy hydraulic frame dwarfing lighter wasteland bots.", PartRarity.Legendary, RobotBrand.TitanForge, "a14", 1.08f, 110, 18, 5, 20, 22, 0.06f, 8, 2600, 310, 20, RobotSeries.SeriA, 7, 10);
            AddSkel("skel_a15", "A-15 Storm-Eye", "Thunderdome Apex", "Supreme desert warlord endoskeleton tuning speed, power & Overdrive.", PartRarity.Legendary, RobotBrand.ApexCorp, "a15", 1.06f, 96, 19, 15, 16, 26, 0.10f, 13, 3400, 360, 24, RobotSeries.SeriA, 8, 12);

            // SERI B: High-Speed Acrobatic Desert Fighters (Low HP/ATK, Blistering Speed/Dodge/Crit, Ground-Roll Capable)
            AddSkel("skel_b16", "B-16 Jackal Frame", "Agile Scout", "Featherweight gyro desert frame capable of acrobatic ground-roll dodges.", PartRarity.Common, RobotBrand.NomadAero, "b16", 0.96f, 30, 5, 16, 4, 18, 0.05f, 7, 240, 105, 6, RobotSeries.SeriB, 1, 0);
            AddSkel("skel_b18", "B-18 Scorpion Frame", "Venom Striker", "Whip-balanced agile chassis tuned for low ducking rolls and sudden counters.", PartRarity.Rare, RobotBrand.NomadAero, "b18", 0.96f, 34, 6, 18, 4, 20, 0.07f, 8, 420, 125, 8, RobotSeries.SeriB, 1, 1);
            AddSkel("skel_b19", "B-19 Aero-Plate Frame", "Slotted Sprinter", "Curved aero-plated endoskeleton slicing drag during rapid ring circling.", PartRarity.Rare, RobotBrand.NomadAero, "b19", 0.97f, 36, 6, 20, 5, 21, 0.07f, 9, 560, 140, 9, RobotSeries.SeriB, 2, 2);
            AddSkel("skel_b20", "B-20 Twin-Visor Rig", "Recon Dasher", "Balanced recon gyro rig reading opponent hooks before rolling cleanly clear.", PartRarity.Rare, RobotBrand.MantisLabs, "b20", 0.97f, 38, 7, 21, 5, 22, 0.09f, 9, 690, 155, 10, RobotSeries.SeriB, 2, 3);
            AddSkel("skel_b21", "B-21 Rally-Lite Rig", "Desert Rally", "Off-road rally servo skeleton engineered for rapid footwork & chase.", PartRarity.Rare, RobotBrand.NomadAero, "b21", 0.98f, 40, 7, 22, 5, 24, 0.08f, 10, 820, 170, 11, RobotSeries.SeriB, 3, 4);
            AddSkel("skel_b22", "B-22 Edge-Blade Rig", "Blade Acrobat", "Razor-slim agile frame turning rolled dodges into immediate blade flurries.", PartRarity.Epic, RobotBrand.MantisLabs, "b22", 0.96f, 42, 9, 25, 5, 25, 0.11f, 11, 1080, 195, 13, RobotSeries.SeriB, 4, 5);
            AddSkel("skel_b23", "B-23 Signal-Whip Frame", "Pulse Courier", "High-frequency comms rig syncing gyro rolls with rapid overdrive gain.", PartRarity.Epic, RobotBrand.VoltTech, "b23", 0.97f, 43, 8, 25, 6, 26, 0.10f, 13, 1240, 210, 14, RobotSeries.SeriB, 4, 6);
            AddSkel("skel_b24", "B-24 Desert Fox Rig", "Fennec Evader", "Compact low-profile fox chassis almost impossible to pin down.", PartRarity.Epic, RobotBrand.NomadAero, "b24", 0.95f, 40, 8, 28, 5, 27, 0.11f, 12, 1420, 225, 15, RobotSeries.SeriB, 5, 7);
            AddSkel("skel_b25", "B-25 Turbo-Impeller Rig", "Forced-Induction", "Turbocharged dorsal air-frame sustaining endless high-tempo evasion.", PartRarity.Epic, RobotBrand.VoltTech, "b25", 0.98f, 46, 9, 29, 6, 30, 0.10f, 15, 1680, 245, 16, RobotSeries.SeriB, 5, 8);
            AddSkel("skel_b26", "B-26 Whip-Cable Rig", "Lash Acrobat", "Articulated cable gyro frame maximizing whip range and dodge velocity.", PartRarity.Epic, RobotBrand.MantisLabs, "b26", 0.97f, 48, 10, 30, 6, 28, 0.12f, 12, 1940, 265, 17, RobotSeries.SeriB, 6, 9);
            AddSkel("skel_b27", "B-27 V-Wing Sprinter", "Supersonic Aero", "V-spoiler stabilized frame delivering lightning dive attacks.", PartRarity.Legendary, RobotBrand.NomadAero, "b27", 0.98f, 50, 10, 33, 6, 31, 0.13f, 14, 2380, 295, 19, RobotSeries.SeriB, 7, 10);
            AddSkel("skel_b28", "B-28 Twin-Lens Scout", "Sniper Gyro", "Ultra-calibrated optical gyro rig punishing every single whiff with crits.", PartRarity.Legendary, RobotBrand.MantisLabs, "b28", 0.98f, 52, 11, 34, 7, 32, 0.15f, 14, 2750, 320, 21, RobotSeries.SeriB, 7, 11);
            AddSkel("skel_b29", "B-29 Scale-Acrobat", "Apex Acrobat", "Segmented scale-plate endoskeleton executing effortless rolling counters.", PartRarity.Legendary, RobotBrand.NomadAero, "b29", 0.97f, 54, 11, 36, 7, 34, 0.14f, 15, 3100, 345, 22, RobotSeries.SeriB, 8, 12);
            AddSkel("skel_b30", "B-30 Sand-Skimmer Zero", "Wind Phantom", "Supreme Seri-B desert skimmer chassis — peak agility, speed & overdrive.", PartRarity.Legendary, RobotBrand.NomadAero, "b30", 0.99f, 58, 12, 39, 8, 36, 0.16f, 17, 3600, 380, 25, RobotSeries.SeriB, 9, 14);

            return list;
        }

        private static List<RobotPartData> CreateAllParts(Dictionary<string, PartMaterialBinding> matLookup)
        {
            var list = new List<RobotPartData>();
            void AddPart(string id, string name, string desc, PartSlot slot, PartRarity rarity, RobotBrand brand, string objFile,
                float hp, float atk, float spd, float def, float stm, float crit, float od, int cost, int upScrap, int upShards,
                RobotSeries series = RobotSeries.SeriA, bool isBlackMarket = false, int reqLvl = 1, int reqWins = 0, string perk = "", string drawback = "")
            {
                var p = CreateOrLoadSO<RobotPartData>($"{DataRoot}/Parts/{id}.asset");
                p.id = id;
                p.displayName = name;
                p.description = desc;
                p.slot = slot;
                p.rarity = rarity;
                p.brand = brand;
                p.series = series;
                p.isBlackMarket = isBlackMarket;
                p.requiredPilotLevel = reqLvl;
                p.requiredWins = reqWins;
                p.contrabandPerk = perk;
                p.contrabandDrawback = drawback;
                p.mesh = LoadMesh("Assets/Art/Models/Parts/" + objFile);
                string key = Path.GetFileNameWithoutExtension(objFile);
                if (matLookup != null && matLookup.TryGetValue(key, out var pb))
                {
                    p.defaultMaterials = pb.materials;
                    p.submeshBuckets = pb.buckets;
                    p.kineticParts = pb.kineticParts ?? Array.Empty<KineticPartSpec>();
                }
                else
                {
                    p.kineticParts = Array.Empty<KineticPartSpec>();
                }
                p.icon = LoadPartIcon("icon_" + key + ".png");
                p.meshScale = Vector3.one;
                p.baseStats = new RobotStats
                {
                    maxHp = hp, attack = atk, speed = spd, defense = def, stamina = stm, critChance = crit, overdriveGain = od
                };
                p.buyCostScrap = cost;
                p.upgradeBaseScrap = upScrap;
                p.upgradeBaseShards = upShards;
                EditorUtility.SetDirty(p);
                list.Add(p);
            }

            void AddArmPair(string slug, string baseName, string desc, PartRarity rarity, RobotBrand brand,
                float hp, float atkL, float atkR, float spd, float def, float stm, float crit, float od, int cost, int upScrap, int upShards,
                RobotSeries series = RobotSeries.SeriA, bool isBlackMarket = false, int reqLvl = 1, int reqWins = 0)
            {
                AddPart("larm_" + slug, baseName + " L", desc, PartSlot.LeftArm, rarity, brand, "larm_" + slug + ".obj",
                    hp, atkL, spd, def, stm, crit, od, cost, upScrap, upShards, series, isBlackMarket, reqLvl, reqWins);
                AddPart("rarm_" + slug, baseName + " R", desc, PartSlot.RightArm, rarity, brand, "rarm_" + slug + ".obj",
                    hp, atkR, spd, def, stm, crit + 0.01f, od, cost == 0 ? 0 : cost + 15, upScrap, upShards, series, isBlackMarket, reqLvl, reqWins);
            }

            // 15 HEADS (Seri A-01 .. A-15)
            AddPart("head_a01", "A-01 Dual-Optic Hood", "Starter wasteland boxing dome with twin glowing amber optics.", PartSlot.Head, PartRarity.Common, RobotBrand.Scrapworks, "head_a01.obj", 32, 4, 4, 4, 6, 0.03f, 2, 0, 70, 4);
            AddPart("head_a02", "A-02 Ironbrawl Visor", "Slatted amber lens sensor helm off the Mk-IV pit rig.", PartSlot.Head, PartRarity.Common, RobotBrand.Scrapworks, "head_a02.obj", 38, 5, 4, 5, 6, 0.05f, 3, 110, 75, 4);
            AddPart("head_a03", "A-03 Bastion Brow", "Heavy armored hood built to shrug off overhead hooks.", PartSlot.Head, PartRarity.Common, RobotBrand.TitanForge, "head_a03.obj", 44, 4, 3, 7, 5, 0.03f, 2, 130, 80, 5);
            AddPart("head_a04", "A-04 Ironclad Crest", "Vertical-barred arena visor guarding the optic core.", PartSlot.Head, PartRarity.Rare, RobotBrand.TitanForge, "head_a04.obj", 52, 6, 4, 7, 7, 0.06f, 4, 170, 95, 6);
            AddPart("head_a05", "A-05 Muffler Slit", "Wide-panoramic sensor slit tuned for agile dodging.", PartSlot.Head, PartRarity.Rare, RobotBrand.Scrapworks, "head_a05.obj", 44, 7, 8, 5, 8, 0.07f, 4, 195, 100, 6);
            AddPart("head_a06", "A-06 Scavenger Hood", "Weathered industrial dome with side rangefinder comms.", PartSlot.Head, PartRarity.Rare, RobotBrand.PyroCore, "head_a06.obj", 48, 8, 6, 6, 7, 0.07f, 5, 230, 110, 7);
            AddPart("head_a07", "A-07 Radiator Jaw", "Vented heavyjaw helmet dispersing combat servo heat.", PartSlot.Head, PartRarity.Rare, RobotBrand.PyroCore, "head_a07.obj", 58, 9, 4, 8, 9, 0.05f, 5, 270, 120, 8);
            AddPart("head_a08", "A-08 Riveted Dome", "Riveted foundry helmet engineered for ruthless brawls.", PartSlot.Head, PartRarity.Epic, RobotBrand.TitanForge, "head_a08.obj", 64, 10, 6, 9, 9, 0.08f, 5, 330, 135, 9);
            AddPart("head_a09", "A-09 Compressor Cowl", "Twin-optic recessed sensor pod with high Overdrive tuning.", PartSlot.Head, PartRarity.Epic, RobotBrand.VoltTech, "head_a09.obj", 56, 9, 8, 7, 10, 0.08f, 9, 360, 140, 9);
            AddPart("head_a10", "A-10 Chisel-Jaw", "Signature forged steel chisel-jaw helm built for counters.", PartSlot.Head, PartRarity.Epic, RobotBrand.PyroCore, "head_a10.obj", 66, 12, 6, 9, 9, 0.09f, 6, 420, 150, 10);
            AddPart("head_a11", "A-11 Coil Fin Helm", "Twin ear rangefinder fins feeding predictive strike logic.", PartSlot.Head, PartRarity.Epic, RobotBrand.VoltTech, "head_a11.obj", 60, 10, 10, 8, 10, 0.10f, 8, 690, 185, 11, RobotSeries.SeriA, false, 3, 4);
            AddPart("head_a12", "A-12 Barrel Visor", "Cylindrical tanker helm with armored narrow optic slot.", PartSlot.Head, PartRarity.Epic, RobotBrand.Scrapworks, "head_a12.obj", 68, 9, 7, 10, 10, 0.07f, 6, 840, 200, 12, RobotSeries.SeriA, false, 4, 5);
            AddPart("head_a13", "A-13 Steel Face-Cage", "Iconic slatted steel face-cage blocking fierce uppercuts.", PartSlot.Head, PartRarity.Epic, RobotBrand.MantisLabs, "head_a13.obj", 58, 10, 12, 9, 10, 0.11f, 7, 1060, 225, 14, RobotSeries.SeriA, false, 5, 7);
            AddPart("head_a14", "A-14 Jack-Brow", "Armored heavy war-rig head locking weak points at close range.", PartSlot.Head, PartRarity.Legendary, RobotBrand.TitanForge, "head_a14.obj", 86, 13, 5, 13, 11, 0.08f, 7, 1480, 265, 18, RobotSeries.SeriA, false, 6, 9);
            AddPart("head_a15", "A-15 Storm-Goggles", "Giant twin dust-goggle visor crowning the Thunderdome Warlord.", PartSlot.Head, PartRarity.Legendary, RobotBrand.ApexCorp, "head_a15.obj", 78, 14, 11, 10, 13, 0.12f, 10, 2050, 320, 22, RobotSeries.SeriA, false, 8, 12);

            // 15 TORSOS (Seri A-01 .. A-15)
            AddPart("torso_a01", "A-01 Valve-Wheel Hull", "Starter desert torso sporting the signature cast-iron chest wheel.", PartSlot.Torso, PartRarity.Common, RobotBrand.Scrapworks, "torso_a01.obj", 88, 6, 4, 8, 12, 0.02f, 2, 0, 80, 5);
            AddPart("torso_a02", "A-02 Ironbrawl Chest", "Bolted twin-plate hull tuned for sturdy pocket trading.", PartSlot.Torso, PartRarity.Common, RobotBrand.Scrapworks, "torso_a02.obj", 98, 8, 4, 9, 14, 0.02f, 3, 135, 85, 5);
            AddPart("torso_a03", "A-03 Bastion Roll-Cage", "Twin shoulder roll-bars guarding the upper collar from hooks.", PartSlot.Torso, PartRarity.Common, RobotBrand.TitanForge, "torso_a03.obj", 112, 7, 3, 12, 13, 0.02f, 3, 165, 95, 6);
            AddPart("torso_a04", "A-04 Ironclad Glacis", "Sloped pit-gladiator pectoral armor with intake louvers.", PartSlot.Torso, PartRarity.Rare, RobotBrand.TitanForge, "torso_a04.obj", 128, 9, 3, 14, 14, 0.02f, 3, 210, 105, 7);
            AddPart("torso_a05", "A-05 Muffler Frame", "Nimble welded chest hatch built for quick dash pivots.", PartSlot.Torso, PartRarity.Rare, RobotBrand.Scrapworks, "torso_a05.obj", 104, 9, 10, 8, 18, 0.04f, 5, 225, 110, 7);
            AddPart("torso_a06", "A-06 Scrapper Chassis", "Exposed dual-core sternum armor with balanced heat vents.", PartSlot.Torso, PartRarity.Rare, RobotBrand.PyroCore, "torso_a06.obj", 118, 11, 7, 10, 18, 0.04f, 5, 260, 115, 7);
            AddPart("torso_a07", "A-07 Radiator Grille", "Massive armored front radiator grille absorbing brutal counters.", PartSlot.Torso, PartRarity.Rare, RobotBrand.PyroCore, "torso_a07.obj", 142, 11, 4, 15, 19, 0.03f, 5, 310, 125, 8);
            AddPart("torso_a08", "A-08 Riveted Carapace", "Twin-ribbed foundry carapace forged under high pressure.", PartSlot.Torso, PartRarity.Epic, RobotBrand.TitanForge, "torso_a08.obj", 148, 12, 6, 15, 18, 0.04f, 6, 390, 140, 9);
            AddPart("torso_a09", "A-09 Compressor Hull", "Over-pressured circuit frame maximizing Overdrive & stamina.", PartSlot.Torso, PartRarity.Epic, RobotBrand.VoltTech, "torso_a09.obj", 126, 12, 11, 11, 22, 0.05f, 9, 430, 150, 10);
            AddPart("torso_a10", "A-10 Unit-10 Carapace", "Stenciled heavy chest carapace balancing guard and torque.", PartSlot.Torso, PartRarity.Epic, RobotBrand.VoltTech, "torso_a10.obj", 150, 14, 7, 15, 20, 0.05f, 7, 470, 155, 10);
            AddPart("torso_a11", "A-11 Brawler Bumper", "Sternum ram bumper torso designed for relentless infighting.", PartSlot.Torso, PartRarity.Epic, RobotBrand.VoltTech, "torso_a11.obj", 156, 15, 8, 15, 21, 0.05f, 8, 760, 195, 12, RobotSeries.SeriA, false, 3, 4);
            AddPart("torso_a12", "A-12 Ribbed Oil-Drum", "Iconic reinforced 55-gallon oil-drum hull welded for war.", PartSlot.Torso, PartRarity.Epic, RobotBrand.PyroCore, "torso_a12.obj", 168, 14, 5, 17, 23, 0.04f, 7, 940, 215, 13, RobotSeries.SeriA, false, 4, 5);
            AddPart("torso_a13", "A-13 Cage Endoskeleton", "Featherweight kinetic chest shell accelerating dodge timing.", PartSlot.Torso, PartRarity.Epic, RobotBrand.MantisLabs, "torso_a13.obj", 128, 13, 15, 10, 22, 0.07f, 8, 1180, 240, 15, RobotSeries.SeriA, false, 5, 7);
            AddPart("torso_a14", "A-14 Unit-14 Bulkhead", "Ultra-dense siege bulkhead smashing through lighter fighters.", PartSlot.Torso, PartRarity.Legendary, RobotBrand.TitanForge, "torso_a14.obj", 210, 16, 4, 22, 22, 0.04f, 7, 1680, 285, 19, RobotSeries.SeriA, false, 6, 9);
            AddPart("torso_a15", "A-15 Sovereign Core-Hull", "Championship apex chest rig uniting durability, speed & impact.", PartSlot.Torso, PartRarity.Legendary, RobotBrand.ApexCorp, "torso_a15.obj", 192, 18, 12, 19, 25, 0.07f, 11, 2280, 340, 23, RobotSeries.SeriA, false, 8, 12);

            // 15 LEFT ARMS & 15 RIGHT ARMS (30 Items)
            AddArmPair("a01", "A-01 Strapped Glove", "Hydraulic leather-strapped boxing gauntlet.", PartRarity.Common, RobotBrand.Scrapworks, 20, 11, 13, 5, 3, 6, 0.02f, 2, 0, 75, 4);
            AddArmPair("a02", "A-02 Bolted Ironbrawl", "Heavy bolted steel forearm gauntlet with knuckle plate.", PartRarity.Common, RobotBrand.Scrapworks, 24, 14, 16, 4, 4, 6, 0.03f, 3, 120, 80, 5);
            AddArmPair("a03", "A-03 Bastion Ram-Cuff", "Squared cage forearm bracer tuned for tight guard.", PartRarity.Common, RobotBrand.TitanForge, 26, 13, 15, 4, 6, 6, 0.03f, 3, 145, 85, 5);
            AddArmPair("a04", "A-04 Ironclad Fist", "Recessed actuator fist built for clean counter-crosses.", PartRarity.Rare, RobotBrand.TitanForge, 27, 16, 18, 5, 6, 7, 0.05f, 4, 180, 95, 6);
            AddArmPair("a05", "A-05 Muffler Striker", "Articulated finger-plated street brawler glove.", PartRarity.Rare, RobotBrand.Scrapworks, 24, 16, 18, 8, 4, 8, 0.06f, 5, 200, 100, 6);
            AddArmPair("a06", "A-06 Tow-Hook Arm", "Asymmetric forged steel crane tow-hook paired with heavy bracer.", PartRarity.Rare, RobotBrand.PyroCore, 28, 17, 23, 5, 5, 7, 0.08f, 5, 245, 115, 7);
            AddArmPair("a07", "A-07 Radiator Fist", "Twin-vented piston forearm delivering heavy concussive punches.", PartRarity.Rare, RobotBrand.PyroCore, 30, 19, 21, 5, 6, 8, 0.05f, 5, 280, 120, 8);
            AddArmPair("a08", "A-08 Riveted Knuckle", "Padded dorsal knuckle cuff protecting wrists during blocks.", PartRarity.Epic, RobotBrand.TitanForge, 33, 21, 23, 6, 8, 8, 0.06f, 5, 350, 135, 9);
            AddArmPair("a09", "A-09 Pressure Puncher", "Pneumatic accumulator gauntlet charging rapid Overdrive.", PartRarity.Epic, RobotBrand.VoltTech, 28, 20, 22, 8, 5, 9, 0.07f, 9, 390, 145, 9);
            AddArmPair("a10", "A-10 Rotary Chisel", "Drum-hinged gauntlet built for devastating hooks.", PartRarity.Epic, RobotBrand.VoltTech, 32, 23, 25, 7, 6, 8, 0.08f, 6, 440, 150, 10);
            AddArmPair("a11", "A-11 Coil Knuckle", "Spring-assisted brawler fist multiplying uppercut snap.", PartRarity.Epic, RobotBrand.VoltTech, 31, 23, 25, 9, 6, 9, 0.08f, 7, 710, 185, 11, RobotSeries.SeriA, false, 3, 4);
            AddArmPair("a12", "A-12 Oil-Drum Crusher", "Tri-pad welded knuckle block with reinforced cuff.", PartRarity.Epic, RobotBrand.PyroCore, 35, 24, 26, 5, 8, 9, 0.07f, 6, 880, 205, 12, RobotSeries.SeriA, false, 4, 5);
            AddArmPair("a13", "A-13 Buckler Bracer", "Dual-shield forearm bracer maximizing speed and parries.", PartRarity.Epic, RobotBrand.MantisLabs, 32, 20, 22, 12, 9, 10, 0.10f, 7, 1120, 230, 14, RobotSeries.SeriA, false, 5, 7);
            AddArmPair("a14", "A-14 Hydraulic Jack-Fist", "Colossal hydraulic jack-piston gauntlet shattering guards.", PartRarity.Legendary, RobotBrand.TitanForge, 40, 28, 31, 6, 9, 10, 0.09f, 8, 1580, 275, 18, RobotSeries.SeriA, false, 6, 9);
            AddArmPair("a15", "A-15 Storm-Gauntlet", "Apex Thunderdome war-gauntlet uniting velocity and knockout force.", PartRarity.Legendary, RobotBrand.ApexCorp, 42, 30, 33, 11, 8, 11, 0.11f, 10, 2140, 325, 22, RobotSeries.SeriA, false, 8, 12);

            // 15 LEGS (Seri A-01 .. A-15)
            AddPart("legs_a01", "A-01 Riveted Greaves", "Starter heavy hydraulic shin plates with wide steel boots.", PartSlot.Legs, PartRarity.Common, RobotBrand.Scrapworks, "legs_a01.obj", 32, 3, 6, 5, 14, 0.02f, 2, 0, 70, 4);
            AddPart("legs_a02", "A-02 Ironbrawl Pistons", "Twin-strut knee joints stabilizing heavy hook pivots.", PartSlot.Legs, PartRarity.Common, RobotBrand.Scrapworks, "legs_a02.obj", 38, 4, 6, 6, 15, 0.02f, 3, 115, 75, 5);
            AddPart("legs_a03", "A-03 Bastion Pillars", "Wide stance armored boots built for anchor defense.", PartSlot.Legs, PartRarity.Common, RobotBrand.TitanForge, "legs_a03.obj", 46, 4, 4, 9, 14, 0.01f, 2, 140, 85, 5);
            AddPart("legs_a04", "A-04 Ironclad Struts", "Achilles-actuator legs driving crisp forward step-ins.", PartSlot.Legs, PartRarity.Rare, RobotBrand.TitanForge, "legs_a04.obj", 52, 5, 7, 10, 17, 0.03f, 4, 185, 95, 6);
            AddPart("legs_a05", "A-05 Muffler Dashers", "Light alloy knee struts accelerating lateral slips.", PartSlot.Legs, PartRarity.Rare, RobotBrand.Scrapworks, "legs_a05.obj", 40, 5, 13, 5, 19, 0.04f, 4, 205, 100, 6);
            AddPart("legs_a06", "A-06 Scrapper Shins", "Heavy welded shin bumpers built for yard endurance.", PartSlot.Legs, PartRarity.Rare, RobotBrand.PyroCore, "legs_a06.obj", 50, 6, 8, 9, 18, 0.03f, 4, 240, 110, 7);
            AddPart("legs_a07", "A-07 Radiator Ankles", "Dual-damper hydraulic legs absorbing ring shockwaves.", PartSlot.Legs, PartRarity.Rare, RobotBrand.PyroCore, "legs_a07.obj", 58, 7, 6, 11, 18, 0.03f, 4, 280, 120, 7);
            AddPart("legs_a08", "A-08 Riveted Anchors", "Broad heavy boots maximizing guard balance under pressure.", PartSlot.Legs, PartRarity.Epic, RobotBrand.TitanForge, "legs_a08.obj", 62, 7, 8, 12, 20, 0.04f, 5, 350, 135, 9);
            AddPart("legs_a09", "A-09 Strider Servos", "High-torque thighs engineered for rapid ring circling.", PartSlot.Legs, PartRarity.Epic, RobotBrand.VoltTech, "legs_a09.obj", 52, 7, 14, 8, 22, 0.05f, 7, 390, 145, 9);
            AddPart("legs_a10", "A-10 Drum-Knee Legs", "Rotary knee-drum legs anchoring fierce counter uppercuts.", PartSlot.Legs, PartRarity.Epic, RobotBrand.TitanForge, "legs_a10.obj", 64, 9, 9, 13, 21, 0.04f, 5, 440, 150, 10);
            AddPart("legs_a11", "A-11 Coil-Spring Legs", "Signature external coil-suspension struts multiplying dash drive.", PartSlot.Legs, PartRarity.Epic, RobotBrand.VoltTech, "legs_a11.obj", 60, 10, 13, 11, 24, 0.05f, 7, 720, 185, 11, RobotSeries.SeriA, false, 3, 4);
            AddPart("legs_a12", "A-12 Damper Boots", "Pressurized damper shins resisting wall-slam stuns.", PartSlot.Legs, PartRarity.Epic, RobotBrand.PyroCore, "legs_a12.obj", 68, 9, 9, 14, 22, 0.04f, 5, 890, 205, 12, RobotSeries.SeriA, false, 4, 5);
            AddPart("legs_a13", "A-13 Cage Runners", "Slim lightweight pursuit legs with blazing dash recovery.", PartSlot.Legs, PartRarity.Epic, RobotBrand.MantisLabs, "legs_a13.obj", 48, 8, 18, 7, 25, 0.06f, 6, 1140, 235, 14, RobotSeries.SeriA, false, 5, 7);
            AddPart("legs_a14", "A-14 Hydraulic Stompers", "Reinforced war-rig greaves adding devastating mass behind hooks.", PartSlot.Legs, PartRarity.Legendary, RobotBrand.TitanForge, "legs_a14.obj", 76, 12, 9, 16, 25, 0.05f, 6, 1590, 275, 18, RobotSeries.SeriA, false, 6, 9);
            AddPart("legs_a15", "A-15 Storm Striders", "Apex championship titanium greaves tuning agility & power.", PartSlot.Legs, PartRarity.Legendary, RobotBrand.ApexCorp, "legs_a15.obj", 78, 12, 16, 15, 28, 0.06f, 8, 2120, 325, 22, RobotSeries.SeriA, false, 8, 12);

            // 15 POWER CORES / DORSAL PACKS (Seri A-01 .. A-15)
            AddPart("core_a01", "A-01 Dual Stacks", "Starter twin exhaust pipes and rear junction battery.", PartSlot.Core, PartRarity.Common, RobotBrand.Scrapworks, "core_a01.obj", 18, 3, 2, 3, 16, 0.01f, 5, 0, 65, 4);
            AddPart("core_a02", "A-02 Chrome Exhausts", "Heat-stained dual diesel pipes with dorsal engine housing.", PartSlot.Core, PartRarity.Common, RobotBrand.Scrapworks, "core_a02.obj", 24, 5, 3, 4, 20, 0.02f, 6, 115, 75, 5);
            AddPart("core_a03", "A-03 Bastion Reactor", "Caged rear heat-sink pack feeding steady guard endurance.", PartSlot.Core, PartRarity.Rare, RobotBrand.TitanForge, "core_a03.obj", 30, 5, 4, 7, 22, 0.02f, 7, 165, 90, 6);
            AddPart("core_a04", "A-04 Dorsal Fin Pack", "Slotted heat-dissipation fins steadying stamina regeneration.", PartSlot.Core, PartRarity.Rare, RobotBrand.TitanForge, "core_a04.obj", 32, 6, 5, 7, 23, 0.03f, 8, 195, 95, 6);
            AddPart("core_a05", "A-05 Finned Muffler", "Dual back heat-sink array accelerating sprint burst.", PartSlot.Core, PartRarity.Rare, RobotBrand.Scrapworks, "core_a05.obj", 26, 6, 10, 4, 24, 0.04f, 8, 225, 105, 7);
            AddPart("core_a06", "A-06 Dual Canisters", "Twin rugged exhaust canisters for prolonged alley bouts.", PartSlot.Core, PartRarity.Rare, RobotBrand.PyroCore, "core_a06.obj", 30, 8, 7, 5, 25, 0.04f, 9, 260, 115, 7);
            AddPart("core_a07", "A-07 Coolant Tanks", "Twin pressurized coolant tanks supercharging heavy blows.", PartSlot.Core, PartRarity.Epic, RobotBrand.PyroCore, "core_a07.obj", 36, 10, 6, 7, 28, 0.04f, 11, 320, 125, 8);
            AddPart("core_a08", "A-08 Spine Carapace", "Armored spinal exhaust shell shielding flank strikes.", PartSlot.Core, PartRarity.Epic, RobotBrand.TitanForge, "core_a08.obj", 42, 9, 6, 10, 26, 0.04f, 10, 360, 135, 9);
            AddPart("core_a09", "A-09 Twin Compressor", "Signature dual-cylinder compressor with analog pressure gauges.", PartSlot.Core, PartRarity.Epic, RobotBrand.VoltTech, "core_a09.obj", 36, 9, 9, 6, 30, 0.06f, 16, 420, 145, 10);
            AddPart("core_a10", "A-10 Unit-10 Reactor", "Shielded industrial reactor feeding relentless combinations.", PartSlot.Core, PartRarity.Epic, RobotBrand.VoltTech, "core_a10.obj", 40, 11, 8, 8, 29, 0.06f, 14, 460, 155, 10);
            AddPart("core_a11", "A-11 Rear Twin-Cooler", "Oversized thermal core array venting superheated overdrive.", PartSlot.Core, PartRarity.Epic, RobotBrand.PyroCore, "core_a11.obj", 44, 12, 8, 8, 32, 0.05f, 14, 700, 180, 11, RobotSeries.SeriA, false, 3, 4);
            AddPart("core_a12", "A-12 Tanker Powerpack", "Vented heavy powerpack mounted cleanly to drum hulls.", PartSlot.Core, PartRarity.Epic, RobotBrand.PyroCore, "core_a12.obj", 46, 11, 7, 10, 31, 0.05f, 13, 860, 200, 12, RobotSeries.SeriA, false, 4, 5);
            AddPart("core_a13", "A-13 Kinetic Vents", "Featherweight twin dorsal vents maximizing evade recovery.", PartSlot.Core, PartRarity.Legendary, RobotBrand.MantisLabs, "core_a13.obj", 44, 10, 15, 9, 34, 0.08f, 15, 1090, 225, 14, RobotSeries.SeriA, false, 5, 7);
            AddPart("core_a14", "A-14 Siege Generator", "High-output war-rig pack amplifying guard breaks & hooks.", PartSlot.Core, PartRarity.Legendary, RobotBrand.TitanForge, "core_a14.obj", 56, 14, 8, 12, 36, 0.07f, 17, 1450, 260, 18, RobotSeries.SeriA, false, 6, 9);
            AddPart("core_a15", "A-15 Sovereign Core", "Supreme Thunderdome dorsal reactor with peak energy throughput.", PartSlot.Core, PartRarity.Legendary, RobotBrand.ApexCorp, "core_a15.obj", 62, 15, 13, 12, 40, 0.09f, 21, 1950, 310, 21, RobotSeries.SeriA, false, 8, 12);

            // ==================================================================
            // SERI B: HIZLI & ÇEVİK ÇÖL DÖVÜŞÇÜLERİ (14 Full Sets = 84 Parts)
            // Distinct identity: High Speed / Agility / Crit / Overdrive, Low HP & ATK
            // ==================================================================
            var seriBDefs = new (string slug, string name, string arch, string tagline, PartRarity rar, RobotBrand br,
                float hpScale, float atkScale, float spdBase, int presetCost, int reqLvl, int reqWins)[]
            {
                ("b16", "B-16 Jackal Evader", "Agile Scout", "Featherweight jackal frame built for ground-roll dodges.", PartRarity.Common, RobotBrand.NomadAero, 0.65f, 0.72f, 1.0f, 390, 1, 0),
                ("b18", "B-18 Scorpion Whip", "Venom Striker", "Articulated tail gyro mech built to slip & sting counters.", PartRarity.Rare, RobotBrand.NomadAero, 0.70f, 0.78f, 1.1f, 680, 1, 1),
                ("b19", "B-19 Aero-Curve", "Vent Sprinter", "Curved aero armor plates reducing drag during rapid evasion.", PartRarity.Rare, RobotBrand.NomadAero, 0.74f, 0.80f, 1.2f, 920, 2, 2),
                ("b20", "B-20 Twin-Visor Scout", "Recon Dasher", "Dual-optic recon boxer reading hooks cleanly.", PartRarity.Rare, RobotBrand.MantisLabs, 0.76f, 0.84f, 1.28f, 1180, 2, 3),
                ("b21", "B-21 Rally-Lite", "Desert Rally", "Dual-headlamp rally sprinter with frantic combo tempo.", PartRarity.Rare, RobotBrand.NomadAero, 0.80f, 0.86f, 1.35f, 1460, 3, 4),
                ("b22", "B-22 Forearm-Blade", "Blade Acrobat", "Razor twin-blade forearms carving light armor apart.", PartRarity.Epic, RobotBrand.MantisLabs, 0.84f, 0.94f, 1.44f, 1890, 4, 5),
                ("b23", "B-23 Signal-Whip", "Pulse Courier", "Twin spring antennas supercharging Overdrive momentum.", PartRarity.Epic, RobotBrand.VoltTech, 0.88f, 0.92f, 1.50f, 2240, 4, 6),
                ("b24", "B-24 Desert Fox", "Fennec Evader", "Low-slung desert fox chassis with blazing dodge recovery.", PartRarity.Epic, RobotBrand.NomadAero, 0.82f, 0.94f, 1.62f, 2650, 5, 7),
                ("b25", "B-25 Turbo Impeller", "Turbo Acrobat", "Spinning dorsal compressor feeding relentless speed.", PartRarity.Epic, RobotBrand.VoltTech, 0.92f, 0.98f, 1.68f, 3150, 5, 8),
                ("b26", "B-26 Whip-Cable", "Cable Lasher", "Coiled whip-hydraulics dominating mid-range footsies.", PartRarity.Epic, RobotBrand.MantisLabs, 0.96f, 1.04f, 1.76f, 3680, 6, 9),
                ("b27", "B-27 V-Wing Sprinter", "Supersonic Aero", "V-spoiler winged acrobat diving straight over counters.", PartRarity.Legendary, RobotBrand.NomadAero, 1.00f, 1.08f, 1.88f, 4450, 7, 10),
                ("b28", "B-28 Twin-Lens Observer", "Sniper Gyro", "Telephoto optics locking pinpoint critical weakpoints.", PartRarity.Legendary, RobotBrand.MantisLabs, 1.04f, 1.14f, 1.94f, 5200, 7, 11),
                ("b29", "B-29 Scale-Acrobat", "Apex Acrobat", "Overlapping scale plates built for seamless ground rolls.", PartRarity.Legendary, RobotBrand.NomadAero, 1.08f, 1.16f, 2.04f, 6100, 8, 12),
                ("b30", "B-30 Sand-Skimmer Zero", "Wind Phantom", "Supreme Seri-B sand-skimmer war rig — untouchable reflex.", PartRarity.Legendary, RobotBrand.NomadAero, 1.14f, 1.22f, 2.18f, 7400, 9, 14),
            };

            for (int bi = 0; bi < seriBDefs.Length; bi++)
            {
                var d = seriBDefs[bi];
                int tierIdx = bi + 1;
                int baseCost = Mathf.RoundToInt(110f * Mathf.Pow(1.22f, bi));
                int upS = 85 + tierIdx * 16;
                int upG = 5 + tierIdx;

                AddPart($"head_{d.slug}", $"{d.name} Helm", $"{d.arch} nimble sensor head tuned for evasion & critical tracking.", PartSlot.Head, d.rar, d.br, $"head_{d.slug}.obj",
                    Mathf.Round(22 * d.hpScale), Mathf.Round(3 * d.atkScale), Mathf.Round(9 * d.spdBase), 3, 9, 0.05f + bi * 0.006f, 4 + bi / 2,
                    baseCost, upS, upG, RobotSeries.SeriB, false, d.reqLvl, d.reqWins);

                AddPart($"torso_{d.slug}", $"{d.name} Hull", $"{d.arch} featherweight gyro carapace for ground-roll flexibility.", PartSlot.Torso, d.rar, d.br, $"torso_{d.slug}.obj",
                    Mathf.Round(56 * d.hpScale), Mathf.Round(4 * d.atkScale), Mathf.Round(10 * d.spdBase), 4 + bi / 3, 16, 0.03f + bi * 0.004f, 5 + bi / 2,
                    Mathf.RoundToInt(baseCost * 1.15f), upS + 10, upG + 1, RobotSeries.SeriB, false, d.reqLvl, d.reqWins);

                AddArmPair(d.slug, $"{d.name} Gauntlet", $"{d.arch} rapid-snap striker forearm.", d.rar, d.br,
                    Mathf.Round(14 * d.hpScale), Mathf.Round(9 * d.atkScale), Mathf.Round(10 * d.atkScale), Mathf.Round(10 * d.spdBase), 2 + bi / 4, 8, 0.04f + bi * 0.005f, 4 + bi / 3,
                    baseCost, upS, upG, RobotSeries.SeriB, false, d.reqLvl, d.reqWins);

                AddPart($"legs_{d.slug}", $"{d.name} Striders", $"{d.arch} acrobatic thrusters engineered for floor-roll slips.", PartSlot.Legs, d.rar, d.br, $"legs_{d.slug}.obj",
                    Mathf.Round(22 * d.hpScale), Mathf.Round(3 * d.atkScale), Mathf.Round(14 * d.spdBase), 3 + bi / 3, 20 + bi, 0.04f + bi * 0.004f, 5 + bi / 3,
                    baseCost + 15, upS + 5, upG, RobotSeries.SeriB, false, d.reqLvl, d.reqWins);

                AddPart($"core_{d.slug}", $"{d.name} Core", $"{d.arch} high-RPM dorsal gyro & overdrive pack.", PartSlot.Core, d.rar, d.br, $"core_{d.slug}.obj",
                    Mathf.Round(16 * d.hpScale), Mathf.Round(3 * d.atkScale), Mathf.Round(11 * d.spdBase), 3, 22 + bi, 0.03f + bi * 0.004f, 8 + bi,
                    baseCost + 25, upS + 8, upG + 1, RobotSeries.SeriB, false, d.reqLvl, d.reqWins);
            }

            // ==================================================================
            // UNDERGROUND BLACK MARKET CONTRABAND PARTS (Including Standalone B-17!)
            // High-Risk / High-Reward: Strong upside perks paired with clear drawbacks
            // ==================================================================
            AddPart("rarm_b17", "B-17 Rüzgar Kırıcı Blade-Arm",
                "Kaçak tek-kol prototipi: Yüksek frekanslı uzayan bilek bıçağı zırhı biçer ama yan denge zırhından ödün verir.",
                PartSlot.RightArm, PartRarity.Legendary, RobotBrand.SyndicateBlack, "rarm_b17.obj",
                14f, 34f, 18f, -8f, 12f, 0.14f, 10f,
                1650, 220, 15, RobotSeries.BlackMarket, true, 3, 3,
                "+55% ARMOR SHRED & EXTENDING BLADE", "-8 DEF | GYRO INSTABILITY RISK");

            AddPart("head_bm_optic", "BM-01 Predator Target Dome",
                "Illegal military targeting dome overclocking critical weakpoint acquisition at the cost of skull plating.",
                PartSlot.Head, PartRarity.Epic, RobotBrand.SyndicateBlack, "head_b28.obj",
                -24f, 20f, 14f, -6f, 10f, 0.18f, 8f,
                1250, 180, 12, RobotSeries.BlackMarket, true, 2, 2,
                "+18% CRIT CHANCE & +20 ATK", "-24 MAX HP | THIN VISOR SHIELD");

            AddPart("torso_bm_spikes", "BM-02 Illegal Furnace Carapace",
                "Over-pressured black-market barrel core dumping raw heat into punch hydraulics.",
                PartSlot.Torso, PartRarity.Legendary, RobotBrand.SyndicateBlack, "torso_a12.obj",
                85f, 32f, 6f, -12f, 14f, 0.06f, 18f,
                2100, 240, 16, RobotSeries.BlackMarket, true, 4, 5,
                "+32 ATK & +18 OVERDRIVE SURGE", "-12 DEF | EXPOSED CORE PLATES");

            AddPart("larm_bm_saw", "BM-03 Twin-Edge Ripper L",
                "Modded underground wrist-blade gauntlet slicing guards wide open.",
                PartSlot.LeftArm, PartRarity.Epic, RobotBrand.SyndicateBlack, "larm_b22.obj",
                12f, 30f, 14f, -7f, 10f, 0.12f, 9f,
                1480, 200, 14, RobotSeries.BlackMarket, true, 3, 4,
                "+30 ATK & GUARD SHRED", "-7 DEF | HIGH HEAT BUILDUP");

            AddPart("legs_bm_zerog", "BM-04 Zero-G Skimmer Legs",
                "Unregulated sand-skimmer thrusters delivering blinding footwork with fragile ankle struts.",
                PartSlot.Legs, PartRarity.Legendary, RobotBrand.SyndicateBlack, "legs_b30.obj",
                -28f, 10f, 28f, -6f, 32f, 0.08f, 12f,
                2350, 260, 17, RobotSeries.BlackMarket, true, 5, 6,
                "+28 SPD & +32 STAMINA", "-28 MAX HP | LIGHT ANKLE ARMOR");

            AddPart("core_bm_nitro", "BM-05 Unstable Nitro Turbine",
                "Illicit twin-turbine overdrive core pushing every strike past safety limits.",
                PartSlot.Core, PartRarity.Legendary, RobotBrand.SyndicateBlack, "core_b25.obj",
                18f, 16f, 22f, -10f, 26f, 0.09f, 28f,
                2550, 280, 19, RobotSeries.BlackMarket, true, 6, 8,
                "+28 OVERDRIVE & +22 SPD", "-10 DEF | UNSHIELDED TURBINE");

            return list;
        }

        private static List<RobotPresetData> CreateAllPresets()
        {
            var list = new List<RobotPresetData>();
            void AddPreset(string id, string name, string tagline, string arch, int cost, bool starter, string slug, string col,
                RobotSeries series = RobotSeries.SeriA, int reqLvl = 1, int reqWins = 0)
            {
                var p = CreateOrLoadSO<RobotPresetData>($"{DataRoot}/Presets/{id}.asset");
                p.id = id;
                p.displayName = name;
                p.tagline = tagline;
                p.archetype = arch;
                p.buyCostScrap = cost;
                p.isStarter = starter;
                p.series = series;
                p.isBlackMarket = false;
                p.requiredPilotLevel = reqLvl;
                p.requiredWins = reqWins;
                p.skeletonId = "skel_" + slug;
                p.headPartId = "head_" + slug;
                p.torsoPartId = "torso_" + slug;
                p.leftArmPartId = "larm_" + slug;
                p.rightArmPartId = "rarm_" + slug;
                p.legsPartId = "legs_" + slug;
                p.corePartId = "core_" + slug;
                p.defaultColorSchemeId = col;
                EditorUtility.SetDirty(p);
                list.Add(p);
            }

            // SERI A (15 Full Rigs with Exponential Progression & Upper-Tier Gates)
            AddPreset("preset_a01", "A-01 Wasteland Boxer", "Iconic valve-wheel brawler (Complete Seri A-01 rig).", "All-Rounder", 0, true, "a01", "color_asset_default", RobotSeries.SeriA, 1, 0);
            AddPreset("preset_a02", "A-02 Ironbrawl Mk-IV", "Heavy chrome-exhaust desert bruiser.", "Brawler", 480, false, "a02", "color_asset_default", RobotSeries.SeriA, 1, 0);
            AddPreset("preset_a03", "A-03 Bastion Mk-IV", "Roll-cage fortified sandy armored brawler.", "Sturdy Guard", 720, false, "a03", "color_asset_default", RobotSeries.SeriA, 1, 0);
            AddPreset("preset_a04", "A-04 Ironclad Arena", "Chain-belted slate-and-sienna pit gladiator.", "Arena Veteran", 1040, false, "a04", "color_asset_default", RobotSeries.SeriA, 1, 1);
            AddPreset("preset_a05", "A-05 Muffler Brawler", "Light nimble street boxer with twin back fins.", "Speed Boxer", 1280, false, "a05", "color_asset_default", RobotSeries.SeriA, 2, 2);
            AddPreset("preset_a06", "A-06 Kanca Hurdaci", "Asymmetric forged tow-hook scavenger mech.", "Hook Specialist", 1560, false, "a06", "color_asset_default", RobotSeries.SeriA, 2, 3);
            AddPreset("preset_a07", "A-07 Desert Radiator", "Twin coolant tank heavy thermal slugger.", "Heavy Slugger", 1950, false, "a07", "color_asset_default", RobotSeries.SeriA, 3, 4);
            AddPreset("preset_a08", "A-08 Riveted Helmet", "Bolted heavy-dome wasteland pit contender.", "Bruiser", 2380, false, "a08", "color_asset_default", RobotSeries.SeriA, 1, 0);
            AddPreset("preset_a09", "A-09 Compressor Rig", "Twin air-compressor high-Overdrive striker.", "Overdrive Striker", 2850, false, "a09", "color_asset_default", RobotSeries.SeriA, 4, 5);
            AddPreset("preset_a10", "A-10 Chisel-Jaw", "Hardened steel-jaw knockout counter fighter.", "Counter Heavy", 3400, false, "a10", "color_asset_default", RobotSeries.SeriA, 5, 6);
            AddPreset("preset_a11", "A-11 Coil Suspension", "Exposed spring-suspension shock brawler.", "Shock Fighter", 4100, false, "a11", "color_asset_default", RobotSeries.SeriA, 5, 7);
            AddPreset("preset_a12", "A-12 Oil Drum", "Ribbed 55-gallon oil-drum tanker war rig.", "Heavy Tank", 4850, false, "a12", "color_asset_default", RobotSeries.SeriA, 6, 8);
            AddPreset("preset_a13", "A-13 Cage Mask", "Slatted face-cage agile counter specialist.", "Counter Striker", 5600, false, "a13", "color_asset_default", RobotSeries.SeriA, 6, 9);
            AddPreset("preset_a14", "A-14 Hydraulic Jack-Fist", "Rusted ochre siege powerhouse with jackhammer fists.", "Siege Colossus", 7200, false, "a14", "color_asset_default", RobotSeries.SeriA, 7, 10);
            AddPreset("preset_a15", "A-15 Storm-Eye Sovereign", "Supreme twin-goggle Thunderdome champion.", "Apex Champion", 9200, false, "a15", "color_asset_default", RobotSeries.SeriA, 8, 12);

            // SERI B (14 Full Acrobatic Rigs)
            AddPreset("preset_b16", "B-16 Jackal Evader", "Featherweight gyro scout built for floor-roll dodges.", "Agile Scout", 420, false, "b16", "color_asset_default", RobotSeries.SeriB, 1, 0);
            AddPreset("preset_b18", "B-18 Scorpion Whip", "Tail-balanced counter specialist.", "Venom Striker", 740, false, "b18", "color_asset_default", RobotSeries.SeriB, 1, 1);
            AddPreset("preset_b19", "B-19 Aero-Curve", "Aero-plated radiator sprinter.", "Vent Sprinter", 1020, false, "b19", "color_asset_default", RobotSeries.SeriB, 2, 2);
            AddPreset("preset_b20", "B-20 Twin-Visor Scout", "Dual-visor precision dodge boxer.", "Recon Dasher", 1320, false, "b20", "color_asset_default", RobotSeries.SeriB, 2, 3);
            AddPreset("preset_b21", "B-21 Rally-Lite", "Headlamp rally frame with nonstop chase pressure.", "Desert Rally", 1680, false, "b21", "color_asset_default", RobotSeries.SeriB, 3, 4);
            AddPreset("preset_b22", "B-22 Forearm-Blade", "Twin extending forearm blade acrobat.", "Blade Acrobat", 2150, false, "b22", "color_asset_default", RobotSeries.SeriB, 4, 5);
            AddPreset("preset_b23", "B-23 Signal-Whip", "Spring-antenna pulse overdrive sprinter.", "Pulse Courier", 2680, false, "b23", "color_asset_default", RobotSeries.SeriB, 4, 6);
            AddPreset("preset_b24", "B-24 Desert Fox", "Compact ultra-evasive fennec fighter.", "Fennec Evader", 3250, false, "b24", "color_asset_default", RobotSeries.SeriB, 5, 7);
            AddPreset("preset_b25", "B-25 Turbo Impeller", "Dorsal turbofan high-tempo boxer.", "Turbo Acrobat", 3850, false, "b25", "color_asset_default", RobotSeries.SeriB, 5, 8);
            AddPreset("preset_b26", "B-26 Whip-Cable", "Coiled whip-hydraulics mid-range duelist.", "Cable Lasher", 4550, false, "b26", "color_asset_default", RobotSeries.SeriB, 6, 9);
            AddPreset("preset_b27", "B-27 V-Wing Sprinter", "Supersonic aero V-spoiler striker.", "Supersonic Aero", 5450, false, "b27", "color_asset_default", RobotSeries.SeriB, 7, 10);
            AddPreset("preset_b28", "B-28 Twin-Lens Observer", "Rotating telephoto lens critical sniper.", "Sniper Gyro", 6400, false, "b28", "color_asset_default", RobotSeries.SeriB, 7, 11);
            AddPreset("preset_b29", "B-29 Scale-Acrobat", "Segmented scale-plate acrobatic master.", "Apex Acrobat", 7600, false, "b29", "color_asset_default", RobotSeries.SeriB, 8, 12);
            AddPreset("preset_b30", "B-30 Sand-Skimmer Zero", "Supreme Seri-B wind phantom.", "Wind Phantom", 9500, false, "b30", "color_asset_default", RobotSeries.SeriB, 9, 14);

            return list;
        }

        private static List<CombatAbilityData> CreateAllAbilities()
        {
            var list = new List<CombatAbilityData>();
            void AddActive(string id, string name, string desc, int scrap, int shards, float odCost, float dmgMult, float gb, float stun, Color col)
            {
                var a = CreateOrLoadSO<CombatAbilityData>($"{DataRoot}/Abilities/{id}.asset");
                a.id = id;
                a.displayName = name;
                a.description = desc;
                a.isPassive = false;
                a.unlockCostScrap = scrap;
                a.unlockCostShards = shards;
                a.overdriveCost = odCost;
                a.damageMultiplier = dmgMult;
                a.guardBreakBonus = gb;
                a.stunDuration = stun;
                a.hitCount = 1;
                a.accentColor = col;
                EditorUtility.SetDirty(a);
                list.Add(a);
            }

            void AddPassive(string id, string name, string desc, int scrap, int shards, float hpB, float stmRegenB, float counterB, float odB, Color col)
            {
                var a = CreateOrLoadSO<CombatAbilityData>($"{DataRoot}/Abilities/{id}.asset");
                a.id = id;
                a.displayName = name;
                a.description = desc;
                a.isPassive = true;
                a.unlockCostScrap = scrap;
                a.unlockCostShards = shards;
                a.passiveHpBonus = hpB;
                a.passiveStaminaRegenBonus = stmRegenB;
                a.passiveCounterDamageBonus = counterB;
                a.passiveOverdriveBonus = odB;
                a.accentColor = col;
                EditorUtility.SetDirty(a);
                list.Add(a);
            }

            AddActive("ability_rocket_upper", "Rocket Uppercut", "Explosive rising uppercut dealing 2.1x damage and brief stun.", 0, 0, 50f, 2.10f, 0.35f, 0.45f, new Color(1f, 0.55f, 0.1f));
            AddActive("ability_emp_hook", "EMP Shock Hook", "High-voltage arc hook that stuns the opponent for 1.1s.", 220, 12, 55f, 1.90f, 0.40f, 1.10f, new Color(0.2f, 0.9f, 1f));
            AddActive("ability_guard_crusher", "Guard Crusher", "Massive twin ram strike with +120% Guard Break power.", 280, 15, 50f, 2.05f, 1.20f, 0.50f, new Color(1f, 0.3f, 0.25f));
            AddActive("ability_hydraulic_flurry", "Piston Flurry", "Unstoppable rapid combo barrage dealing 2.45x damage.", 360, 20, 65f, 2.45f, 0.60f, 0.60f, new Color(0.95f, 0.4f, 0.95f));
            AddActive("ability_magma_haymaker", "Magma Haymaker", "Superheated knockout hook with massive 2.75x damage.", 480, 25, 75f, 2.75f, 0.85f, 0.85f, new Color(1f, 0.35f, 0.1f));
            AddActive("ability_quantum_overdrive", "Quantum Nova", "Apex finisher unleashing 3.2x devastating championship force.", 650, 35, 90f, 3.20f, 1.40f, 1.25f, new Color(1f, 0.82f, 0.2f));

            AddPassive("passive_titan_plating", "Titanium Sub-Frame", "Passive Mod: +65 Max Armor HP in every match.", 240, 12, 65f, 0f, 0f, 0f, new Color(0.35f, 0.85f, 0.55f));
            AddPassive("passive_coolant_vents", "Turbo Coolant Vents", "Passive Mod: +9 Stamina regeneration per second.", 260, 14, 0f, 9f, 0f, 0f, new Color(0.25f, 0.85f, 1f));
            AddPassive("passive_counter_chip", "Counter Reflex Chip", "Passive Mod: +35% extra damage on Counter-Punches.", 340, 18, 0f, 0f, 0.35f, 0f, new Color(1f, 0.7f, 0.2f));
            AddPassive("passive_dynamo_core", "Overdrive Dynamo", "Passive Mod: +18 Overdrive Gain rate from punches.", 400, 22, 0f, 0f, 0f, 18f, new Color(0.8f, 0.4f, 1f));

            return list;
        }

        private static List<ColorSchemeData> CreateAllColors()
        {
            var list = new List<ColorSchemeData>();
            void AddColor(string id, string name, Color pri, Color sec, Color acc, Color vis, int cost, bool assetDefault = false)
            {
                var c = CreateOrLoadSO<ColorSchemeData>($"{DataRoot}/Colors/{id}.asset");
                c.id = id;
                c.displayName = name;
                c.primaryColor = pri;
                c.secondaryColor = sec;
                c.accentColor = acc;
                c.visorColor = vis;
                c.unlockCostScrap = cost;
                c.useAssetDefaultMaterials = assetDefault;
                EditorUtility.SetDirty(c);
                list.Add(c);
            }

            AddColor("color_asset_default", "Original Asset Colors", new Color(0.62f, 0.50f, 0.36f), new Color(0.20f, 0.21f, 0.23f), new Color(0.86f, 0.68f, 0.34f), new Color(1.0f, 0.52f, 0.12f), 0, true);
            AddColor("color_wasteland_ochre", "Seri-A Desert Ochre", new Color(0.76f, 0.44f, 0.16f), new Color(0.20f, 0.19f, 0.19f), new Color(0.90f, 0.70f, 0.32f), new Color(1.0f, 0.56f, 0.12f), 0);
            AddColor("color_cobalt", "Wasteland Cobalt", new Color(0.18f, 0.46f, 0.86f), new Color(0.18f, 0.20f, 0.24f), new Color(0.94f, 0.66f, 0.18f), new Color(0.32f, 0.88f, 1.0f), 0);
            AddColor("color_crimson", "Blood & Rust", new Color(0.82f, 0.16f, 0.14f), new Color(0.18f, 0.16f, 0.16f), new Color(0.94f, 0.70f, 0.20f), new Color(1.0f, 0.32f, 0.16f), 0);
            AddColor("color_hazard", "Dozer Hazard Rust", new Color(0.92f, 0.66f, 0.12f), new Color(0.16f, 0.15f, 0.14f), new Color(0.94f, 0.28f, 0.12f), new Color(1.0f, 0.78f, 0.20f), 90);
            AddColor("color_neon_cyan", "Verdigris Oxide", new Color(0.14f, 0.74f, 0.70f), new Color(0.16f, 0.17f, 0.18f), new Color(0.94f, 0.48f, 0.18f), new Color(0.32f, 0.96f, 0.84f), 120);
            AddColor("color_emerald", "Acid Sludge Rig", new Color(0.22f, 0.68f, 0.28f), new Color(0.16f, 0.16f, 0.14f), new Color(0.76f, 0.90f, 0.22f), new Color(0.52f, 0.98f, 0.28f), 140);
            AddColor("color_sunset", "Scorched Fury", new Color(0.90f, 0.36f, 0.12f), new Color(0.20f, 0.16f, 0.14f), new Color(0.98f, 0.74f, 0.20f), new Color(1.0f, 0.56f, 0.15f), 160);
            AddColor("color_magma", "Furnace Slag", new Color(0.28f, 0.18f, 0.16f), new Color(0.14f, 0.11f, 0.10f), new Color(1.0f, 0.38f, 0.08f), new Color(1.0f, 0.50f, 0.12f), 180);
            AddColor("color_pharaoh", "Desert Brass-War", new Color(0.80f, 0.58f, 0.20f), new Color(0.18f, 0.16f, 0.14f), new Color(0.94f, 0.36f, 0.14f), new Color(1.0f, 0.84f, 0.32f), 200);
            AddColor("color_phantom", "Ash & Bone Warpaint", new Color(0.88f, 0.86f, 0.80f), new Color(0.22f, 0.20f, 0.19f), new Color(0.90f, 0.34f, 0.14f), new Color(1.0f, 0.65f, 0.25f), 220);
            AddColor("color_violet", "Oil-Slick Bruiser", new Color(0.54f, 0.24f, 0.72f), new Color(0.16f, 0.14f, 0.18f), new Color(0.94f, 0.56f, 0.20f), new Color(0.96f, 0.45f, 0.88f), 250);
            AddColor("color_gold", "Thunderdome Warlord", new Color(0.94f, 0.72f, 0.18f), new Color(0.18f, 0.16f, 0.13f), new Color(1.0f, 0.42f, 0.10f), new Color(1.0f, 0.86f, 0.34f), 320);
            AddColor("color_b_windgold", "B-Series Desert Gold", new Color(0.76f, 0.50f, 0.14f), new Color(0.16f, 0.20f, 0.26f), new Color(0.88f, 0.68f, 0.24f), new Color(0.24f, 0.96f, 0.90f), 190);
            AddColor("color_b_scorpion", "Seri-B Scorpion Ember", new Color(0.90f, 0.34f, 0.08f), new Color(0.12f, 0.13f, 0.15f), new Color(0.96f, 0.62f, 0.18f), new Color(1.0f, 0.48f, 0.08f), 210);
            AddColor("color_b_scoutgreen", "Seri-B Dual-Optic Sage", new Color(0.44f, 0.36f, 0.18f), new Color(0.14f, 0.16f, 0.20f), new Color(0.80f, 0.88f, 0.32f), new Color(0.12f, 1.0f, 0.36f), 230);
            AddColor("color_b_terracotta", "Seri-B Acrobat Clay", new Color(0.68f, 0.28f, 0.18f), new Color(0.24f, 0.26f, 0.30f), new Color(0.86f, 0.72f, 0.52f), new Color(1.0f, 0.62f, 0.18f), 240);
            AddColor("color_b_lensteal", "Seri-B Recon Teal", new Color(0.14f, 0.42f, 0.54f), new Color(0.12f, 0.14f, 0.18f), new Color(0.72f, 0.50f, 0.26f), new Color(0.20f, 0.94f, 1.0f), 280);
            AddColor("color_bm_syndicate", "Black Market Bloodline", new Color(0.56f, 0.08f, 0.16f), new Color(0.08f, 0.08f, 0.10f), new Color(0.96f, 0.26f, 0.36f), new Color(1.0f, 0.18f, 0.28f), 380);

            return list;
        }

        private static List<OpponentData> CreateAllOpponents()
        {
            var list = new List<OpponentData>();
            void AddOpp(string id, string name, string title, int league, int match, bool boss, AIStyle style, float diff, string skel,
                string h, string t, string la, string ra, string l, string c, int lvl, string col, string sp, int sc, int sh, string quote,
                ArenaTheme arenaTheme = ArenaTheme.RustpitCage, bool isUnderground = false, UndergroundMutator mutator = UndergroundMutator.None, int entryFee = 0)
            {
                var o = CreateOrLoadSO<OpponentData>($"{DataRoot}/Opponents/{id}.asset");
                o.id = id;
                o.fighterName = name;
                o.title = title;
                o.leagueIndex = league;
                o.matchIndex = match;
                o.isBoss = boss;
                o.isUnderground = isUnderground;
                o.preferredArenaTheme = arenaTheme;
                o.mutator = mutator;
                o.entryFeeScrap = entryFee;
                o.aiStyle = style;
                o.aiDifficulty = diff;
                o.skeletonId = skel;
                o.headPartId = h;
                o.torsoPartId = t;
                o.leftArmPartId = la;
                o.rightArmPartId = ra;
                o.legsPartId = l;
                o.corePartId = c;
                o.partLevel = lvl;
                o.colorSchemeId = "color_asset_default";
                o.specialAbilityId = sp;
                o.rewardScrap = sc;
                o.rewardShards = sh;
                o.quote = quote;
                EditorUtility.SetDirty(o);
                list.Add(o);
            }

            // 12 CAREER OPPONENTS (Across Multiple Desert, Salt Flats, Refinery, Canyon, Subway & Citadel Arenas)
            AddOpp("opp_01_tin_man", "Tin Man", "Rookie Rustbucket", 0, 0, false, AIStyle.Swarmer, 0.20f, "skel_a02",
                "head_a02", "torso_a02", "larm_a02", "rarm_a02", "legs_a02", "core_a02", 1, "color_hazard", "ability_rocket_upper", 140, 8, "Hope your bolts are tightened!", ArenaTheme.RustpitCage);
            AddOpp("opp_02_sparky", "Sparky", "Salt Flats Jackal", 0, 1, false, AIStyle.OutBoxer, 0.28f, "skel_b16",
                "head_b16", "torso_b16", "larm_b16", "rarm_b16", "legs_b16", "core_b16", 1, "color_emerald", "ability_emp_hook", 175, 10, "Catch a desert roll on the salt crust!", ArenaTheme.SolarSaltFlats);
            AddOpp("opp_03_bulldozer", "Bulldozer", "Scrapyard Boss", 0, 2, true, AIStyle.Slugger, 0.38f, "skel_a03",
                "head_a03", "torso_a03", "larm_a03", "rarm_a06", "legs_a03", "core_a03", 2, "color_crimson", "ability_guard_crusher", 260, 15, "Nothing survives the tow-hook!", ArenaTheme.RustpitCage);

            AddOpp("opp_04_neon_kid", "Neon Kid", "Subway Rat", 1, 0, false, AIStyle.Swarmer, 0.45f, "skel_b18",
                "head_b18", "torso_b18", "larm_b18", "rarm_b18", "legs_b18", "core_b18", 2, "color_neon_cyan", "ability_emp_hook", 300, 16, "Too fast for your optics down in the tunnels!", ArenaTheme.SunkenSubwayPit);
            AddOpp("opp_05_ronin_x", "Ronin-X", "Cage Counterist", 1, 1, false, AIStyle.CounterPuncher, 0.52f, "skel_a13",
                "head_a13", "torso_a13", "larm_a13", "rarm_a05", "legs_a13", "core_a13", 2, "color_phantom", "ability_hydraulic_flurry", 360, 18, "Show me your rhythm.", ArenaTheme.GasworksRefinery);
            AddOpp("opp_06_volt_king", "Volt King", "Street Circuit Boss", 1, 2, true, AIStyle.OutBoxer, 0.60f, "skel_a09",
                "head_a09", "torso_a09", "larm_a09", "rarm_a09", "legs_a09", "core_a09", 3, "color_cobalt", "ability_emp_hook", 470, 24, "Feel full compressor pressure in the ring!", ArenaTheme.GasworksRefinery);

            AddOpp("opp_07_anvil_9", "Anvil-9", "Heavy Forged", 2, 0, false, AIStyle.Slugger, 0.66f, "skel_a04",
                "head_a04", "torso_a04", "larm_a04", "rarm_a04", "legs_a04", "core_a04", 3, "color_hazard", "ability_guard_crusher", 530, 26, "Try blocking this, lightweight!", ArenaTheme.RedCanyonConvoy);
            AddOpp("opp_08_cinder", "Fennec Mirage", "Salt-Flat Acrobat", 2, 1, false, AIStyle.Swarmer, 0.72f, "skel_b25",
                "head_b25", "torso_b25", "larm_b25", "rarm_b25", "legs_b25", "core_b25", 4, "color_sunset", "ability_magma_haymaker", 620, 30, "You can't hit smoke on the flats!", ArenaTheme.SolarSaltFlats);
            AddOpp("opp_09_magma_lord", "Magma Lord", "Tanker Boss", 2, 2, true, AIStyle.Slugger, 0.80f, "skel_a12",
                "head_a08", "torso_a12", "larm_a12", "rarm_a12", "legs_a12", "core_a12", 4, "color_magma", "ability_magma_haymaker", 780, 38, "Melt inside the oil drum!", ArenaTheme.RedCanyonConvoy);

            AddOpp("opp_10_phantom_0", "Phantom Zero", "Chisel Striker", 3, 0, false, AIStyle.CounterPuncher, 0.85f, "skel_a10",
                "head_a10", "torso_a10", "larm_a10", "rarm_a10", "legs_a10", "core_a10", 4, "color_violet", "ability_hydraulic_flurry", 880, 42, "Every opening is mine.", ArenaTheme.CitadelThunderdome);
            AddOpp("opp_11_aegis_prime", "V-Wing Valkyrie", "Supersonic Semi-Boss", 3, 1, false, AIStyle.OutBoxer, 0.92f, "skel_b27",
                "head_b27", "torso_b27", "larm_b27", "rarm_b27", "legs_b27", "core_b27", 5, "color_pharaoh", "ability_guard_crusher", 1060, 50, "Catch my slipstream if you can!", ArenaTheme.CitadelThunderdome);
            AddOpp("opp_12_omega_apex", "OMEGA APEX", "Undisputed Warlord", 3, 2, true, AIStyle.CounterPuncher, 1.0f, "skel_a15",
                "head_a15", "torso_a14", "larm_a14", "rarm_a15", "legs_a15", "core_a15", 5, "color_gold", "ability_quantum_overdrive", 1650, 75, "Two bots enter, one rolls out!", ArenaTheme.CitadelThunderdome);

            // 6 UNDERGROUND BLOOD RING & SUNKEN SUBWAY CIRCUIT OPPONENTS (Seri-B + Black Market Bosses)
            AddOpp("opp_ug_01_jackal_kid", "Sidewinder 16", "Subway Roll-Rat", 4, 0, false, AIStyle.Swarmer, 0.42f, "skel_b16",
                "head_b16", "torso_b16", "larm_b16", "rarm_b16", "legs_b16", "core_b16", 2, "color_asset_default", "ability_rocket_upper", 420, 22, "Down in the subway, speed pays the bills!", ArenaTheme.SunkenSubwayPit, true, UndergroundMutator.TurboAgility, 120);
            AddOpp("opp_ug_02_scorpion_sting", "Stinger 18", "Pit Venom", 4, 1, false, AIStyle.CounterPuncher, 0.54f, "skel_b18",
                "head_b18", "torso_b18", "larm_b18", "rarm_b18", "legs_b18", "core_b18", 2, "color_asset_default", "ability_emp_hook", 580, 28, "Watch the tail arc in the dark!", ArenaTheme.UndergroundBloodRing, true, UndergroundMutator.NoGuardBrawl, 180);
            AddOpp("opp_ug_03_blade_dancer", "Razorwing 22", "Contraband Slicer", 4, 2, false, AIStyle.Swarmer, 0.64f, "skel_b22",
                "head_b22", "torso_b22", "larm_b22", "rarm_b17", "legs_b22", "core_b22", 3, "color_asset_default", "ability_hydraulic_flurry", 760, 36, "Bootleg Rüzgar Kırıcı blades cut clean!", ArenaTheme.UndergroundBloodRing, true, UndergroundMutator.HighVoltageRing, 250);
            AddOpp("opp_ug_04_whip_courier", "Coil-Lash 26", "Cable Pitmaster", 4, 3, false, AIStyle.OutBoxer, 0.74f, "skel_b26",
                "head_b26", "torso_b26", "larm_b26", "rarm_b26", "legs_b26", "core_b26", 4, "color_asset_default", "ability_emp_hook", 980, 44, "Double stakes on the third bell, rookie!", ArenaTheme.SunkenSubwayPit, true, UndergroundMutator.DoubleStakes, 350);
            AddOpp("opp_ug_05_lens_sniper", "Optic-28 Ghost", "Blood Ring Assassin", 4, 4, false, AIStyle.CounterPuncher, 0.86f, "skel_b28",
                "head_b28", "torso_b28", "larm_bm_saw", "rarm_b28", "legs_b28", "core_b28", 4, "color_asset_default", "ability_magma_haymaker", 1320, 56, "My telephoto lenses see your next punch before you throw it.", ArenaTheme.UndergroundBloodRing, true, UndergroundMutator.IronEndurance, 450);
            AddOpp("opp_ug_06_underground_king", "SAND-SKIMMER 30", "Underground Phantom Champion", 4, 5, true, AIStyle.CounterPuncher, 0.98f, "skel_b30",
                "head_b30", "torso_bm_spikes", "larm_b30", "rarm_b17", "legs_b30", "core_bm_nitro", 5, "color_asset_default", "ability_quantum_overdrive", 2400, 95, "Welcome to the bottom of the pit — catch me if you can!", ArenaTheme.UndergroundBloodRing, true, UndergroundMutator.DoubleStakes, 700);

            return list;
        }

        private static EventSystem EnsureEventSystem()
        {
            var go = new GameObject("EventSystem");
            var es = go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
            return es;
        }

        private static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static void SetupLightingAndBackdrop(Color bgColor, Vector3 camPos, Vector3 camLookAt, VolumeProfile volProfile)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bgColor;
            cam.fieldOfView = 44f;
            camGo.transform.position = camPos;
            camGo.transform.LookAt(camLookAt);
            camGo.AddComponent<AudioListener>();
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.38f, 0.24f, 0.16f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.14f, 0.10f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.06f, 0.04f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = bgColor;
            RenderSettings.fogDensity = 0.020f;

            // Global Post-Processing Volume
            var volGo = new GameObject("GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            // Key Light
            var keyGo = new GameObject("Key Light");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.75f;
            key.color = new Color(1f, 0.96f, 0.92f);
            key.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);

            // Molten Desert Rim Light
            var rimGo = new GameObject("Rim Light");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 1.25f;
            rim.color = new Color(1.0f, 0.52f, 0.18f);
            rimGo.transform.rotation = Quaternion.Euler(22f, 145f, 0f);

            // Warm Amber Foundry Fill
            var fillGo = new GameObject("Warm Fill Light");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 16f;
            fill.intensity = 6.0f;
            fill.color = new Color(1f, 0.58f, 0.22f);
            fillGo.transform.position = new Vector3(2.8f, 2.6f, -1.6f);
        }

        private static GameObject SpawnArenaMesh(string objName, string meshPath, string matPath, Vector3 pos, Vector3 rot, Vector3 scale)
        {
            var go = new GameObject(objName);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(rot);
            go.transform.localScale = scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = LoadMesh(meshPath);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            return go;
        }

        private static void SpawnHangarEnvironment(Vector3 center)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "HangarFloor";
            floor.transform.position = new Vector3(center.x, -0.36f, center.z);
            floor.transform.localScale = new Vector3(2.8f, 1f, 2.8f);
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_GarageFloor.mat");

            SpawnArenaMesh("Turntable", "Assets/Art/Models/Arena/garage_turntable.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                center, Vector3.zero, Vector3.one);
            SpawnArenaMesh("StudioBeam", "Assets/Art/Models/Arena/light_cone.obj", MaterialsRoot + "/Mat_LightCone.mat",
                center + new Vector3(0f, 2.4f, 0f), Vector3.zero, new Vector3(0.85f, 1.0f, 0.85f));
            SpawnArenaMesh("HangarArch_Back", "Assets/Art/Models/Arena/garage_arch.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                center + new Vector3(0f, -0.35f, 3.2f), Vector3.zero, Vector3.one);
            SpawnArenaMesh("HangarArch_Mid", "Assets/Art/Models/Arena/garage_arch.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                center + new Vector3(0f, -0.35f, 0.5f), Vector3.zero, new Vector3(1.1f, 1.05f, 1f));
        }

        private static GraphicsSettingsUI BuildGraphicsModal(Transform safeRoot, Sprite panelSp, Sprite btnPrimary, Sprite btnSecondary)
        {
            var modal = UIThemeHelper.CreatePanel("GraphicsSettingsModal", safeRoot, new Color(0.05f, 0.07f, 0.12f, 0.97f), panelSp);
            modal.rectTransform.anchorMin = new Vector2(0.14f, 0.08f);
            modal.rectTransform.anchorMax = new Vector2(0.86f, 0.92f);
            modal.rectTransform.offsetMin = Vector2.zero;
            modal.rectTransform.offsetMax = Vector2.zero;

            var ui = modal.gameObject.AddComponent<GraphicsSettingsUI>();
            var vlg = modal.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(32, 32, 24, 24);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var title = UIThemeHelper.CreateText("Title", modal.transform, "GRAPHICS, DISPLAY & AUDIO", 30, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            // Quality Presets
            var qRow = UIThemeHelper.CreateUIObject("QualityRow", modal.transform);
            qRow.AddComponent<LayoutElement>().preferredHeight = 56f;
            var qHlg = qRow.AddComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 12f;
            qHlg.childControlWidth = true;
            qHlg.childControlHeight = true;

            string[] qNames = { "LOW (30 FPS)", "MEDIUM", "HIGH", "ULTRA (120 FPS)" };
            ui.qualityButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                ui.qualityButtons[i] = UIThemeHelper.CreateButton("Q_" + i, qRow.transform, qNames[i], UIThemeHelper.MutedSlate, 19, btnSecondary);
            }

            // Render Scale Slider
            ui.renderScaleSlider = CreateLabeledSlider(modal.transform, "RENDER SCALE: 100%", panelSp, 0.55f, 1.0f, out ui.renderScaleLabel);

            // FPS Cap Row
            var fRow = UIThemeHelper.CreateUIObject("FpsRow", modal.transform);
            fRow.AddComponent<LayoutElement>().preferredHeight = 50f;
            var fHlg = fRow.AddComponent<HorizontalLayoutGroup>();
            fHlg.spacing = 12f;
            fHlg.childControlWidth = true;
            fHlg.childControlHeight = true;
            ui.fpsButtons = new Button[3];
            string[] fpsLabels = { "30 FPS CAP", "60 FPS CAP", "120 FPS CAP" };
            for (int i = 0; i < 3; i++)
            {
                ui.fpsButtons[i] = UIThemeHelper.CreateButton("Fps_" + i, fRow.transform, fpsLabels[i], UIThemeHelper.MutedSlate, 19, btnSecondary);
            }

            // Feature Toggles Row
            var tRow = UIThemeHelper.CreateUIObject("TogglesRow", modal.transform);
            tRow.AddComponent<LayoutElement>().preferredHeight = 54f;
            var tHlg = tRow.AddComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 10f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;

            ui.postFxToggleBtn = UIThemeHelper.CreateButton("PostFx", tRow.transform, "POST-FX: ON", UIThemeHelper.AccentGreen, 17, btnSecondary);
            ui.bloomToggleBtn = UIThemeHelper.CreateButton("Bloom", tRow.transform, "BLOOM: ON", UIThemeHelper.AccentGreen, 17, btnSecondary);
            ui.outlinesToggleBtn = UIThemeHelper.CreateButton("Outlines", tRow.transform, "OUTLINES: ON", UIThemeHelper.AccentGreen, 17, btnSecondary);
            ui.shadowsToggleBtn = UIThemeHelper.CreateButton("Shadows", tRow.transform, "SHADOWS: ON", UIThemeHelper.AccentGreen, 17, btnSecondary);
            ui.fpsCounterToggleBtn = UIThemeHelper.CreateButton("FpsHud", tRow.transform, "FPS HUD: OFF", UIThemeHelper.MutedSlate, 17, btnSecondary);

            // Audio Sliders
            ui.sfxSlider = CreateLabeledSlider(modal.transform, "SFX VOLUME", panelSp, 0f, 1f, out _);
            ui.bgmSlider = CreateLabeledSlider(modal.transform, "MUSIC VOLUME", panelSp, 0f, 1f, out _);

            var guide = UIThemeHelper.CreateText("Guide", modal.transform,
                "CONTROLS: Joystick/WASD = Move Ring | J/K or Tap = Jab/Cross | U/O/I or Swipe = Hook/Upper | Space = Guard | Q/E = Slip",
                17, TextAnchor.MiddleCenter, new Color(0.78f, 0.88f, 1f), FontStyle.Normal);
            UIThemeHelper.ConfigureTextBestFit(guide, 12, 17);
            guide.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            var btnRow = UIThemeHelper.CreateUIObject("Buttons", modal.transform);
            btnRow.AddComponent<LayoutElement>().preferredHeight = 62f;
            var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;

            ui.resetSaveButton = UIThemeHelper.CreateButton("ResetSave", btnRow.transform, "RESET PROGRESS", UIThemeHelper.AccentRed, 21, btnSecondary);
            ui.closeButton = UIThemeHelper.CreateButton("Close", btnRow.transform, "APPLY & CLOSE", UIThemeHelper.PrimaryCyan, 23, btnPrimary);

            modal.gameObject.SetActive(false);
            return ui;
        }

        private static Slider CreateLabeledSlider(Transform parent, string label, Sprite barSprite, float minVal, float maxVal, out Text labelOut)
        {
            var row = UIThemeHelper.CreateUIObject("Slider_" + label, parent);
            row.AddComponent<LayoutElement>().preferredHeight = 46f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            labelOut = UIThemeHelper.CreateText("Lbl", row.transform, label, 20, TextAnchor.MiddleLeft, Color.white);
            UIThemeHelper.ConfigureTextBestFit(labelOut, 13, 20);
            labelOut.gameObject.AddComponent<LayoutElement>().preferredWidth = 280f;

            var bg = UIThemeHelper.CreatePanel("SliderBg", row.transform, new Color(0.18f, 0.22f, 0.30f), barSprite);
            bg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var slider = bg.gameObject.AddComponent<Slider>();
            var fillArea = UIThemeHelper.CreateUIObject("FillArea", bg.transform);
            UIThemeHelper.StretchFull(fillArea.GetComponent<RectTransform>(), 6f);
            var fill = UIThemeHelper.CreatePanel("Fill", fillArea.transform, UIThemeHelper.PrimaryCyan, barSprite);
            UIThemeHelper.StretchFull(fill.rectTransform);
            slider.fillRect = fill.rectTransform;

            var handle = UIThemeHelper.CreatePanel("Handle", bg.transform, UIThemeHelper.AccentGold, barSprite);
            handle.rectTransform.sizeDelta = new Vector2(28f, 40f);
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            return slider;
        }

        // ======================================================================
        // SCENE 1: MAIN MENU
        // ======================================================================
        private static void BuildMainMenuScene(GameDatabase db, VolumeProfile volProfile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLightingAndBackdrop(new Color(0.12f, 0.06f, 0.04f, 1f), new Vector3(0f, 1.72f, -4.15f), new Vector3(0f, 1.08f, 0f), volProfile);
            EnsureEventSystem();

            SpawnHangarEnvironment(Vector3.zero);

            var botGo = new GameObject("ShowcaseRobot");
            botGo.transform.position = Vector3.zero;
            botGo.transform.rotation = Quaternion.Euler(0f, 172f, 0f);
            var builder = botGo.AddComponent<RobotBuilder>();
            var vis = botGo.AddComponent<RobotVisualController>();
            builder.ApplyLoadout(db, "head_a01", "torso_a01", "larm_a01", "rarm_a01", "legs_a01", "core_a01", "color_asset_default", 0, "skel_a01");
            vis.Initialize(true);

            var tt = botGo.AddComponent<GarageTurntableController>();
            tt.targetRoot = botGo.transform;
            tt.idleSpinSpeed = 14f;

            var canvas = CreateCanvas("MainMenuCanvas");
            var safeGo = UIThemeHelper.CreateUIObject("SafeArea", canvas.transform);
            UIThemeHelper.StretchFull(safeGo.GetComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            var panelSp = LoadUISprite("ui_panel_rounded.png");
            var panelAcc = LoadUISprite("ui_panel_accent.png");
            var btnPrimary = LoadUISprite("ui_button_primary.png");
            var btnSecondary = LoadUISprite("ui_button_secondary.png");

            var menuUI = canvas.gameObject.AddComponent<MainMenuUI>();
            menuUI.showcaseRobot = builder;

            // Slim Floating Chamfered Top Bar
            var topBar = UIThemeHelper.CreatePanel("TopBar", safeGo.transform, UIThemeHelper.PanelDark, panelAcc);
            var topRt = topBar.rectTransform;
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.sizeDelta = new Vector2(-48f, 78f);
            topRt.anchoredPosition = new Vector2(0f, -14f);

            var topHlg = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            topHlg.padding = new RectOffset(20, 20, 10, 10);
            topHlg.spacing = 16f;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childAlignment = TextAnchor.MiddleLeft;

            var logoIcon = UIThemeHelper.CreatePanel("Logo", topBar.transform, Color.white, LoadUISprite("ui_logo_badge.png"));
            logoIcon.preserveAspect = true;
            logoIcon.gameObject.AddComponent<LayoutElement>().preferredWidth = 58f;

            var title = UIThemeHelper.CreateText("GameTitle", topBar.transform, "IRON KNUCKLE  //  WASTELAND THUNDERDOME", 28, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(title, 16, 30);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            menuUI.powerText = UIThemeHelper.CreateText("PowerTxt", topBar.transform, "PWR 240", 24, TextAnchor.MiddleCenter, UIThemeHelper.PrimaryCyan);
            menuUI.powerText.gameObject.AddComponent<LayoutElement>().preferredWidth = 155f;

            var coinIc = UIThemeHelper.CreatePanel("CoinIcon", topBar.transform, Color.white, LoadUISprite("icon_coin.png"));
            coinIc.preserveAspect = true;
            coinIc.gameObject.AddComponent<LayoutElement>().preferredWidth = 38f;
            menuUI.scrapText = UIThemeHelper.CreateText("ScrapTxt", topBar.transform, "350", 25, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            menuUI.scrapText.gameObject.AddComponent<LayoutElement>().preferredWidth = 105f;

            var shardIc = UIThemeHelper.CreatePanel("ShardIcon", topBar.transform, Color.white, LoadUISprite("icon_shard.png"));
            shardIc.preserveAspect = true;
            shardIc.gameObject.AddComponent<LayoutElement>().preferredWidth = 38f;
            menuUI.shardsText = UIThemeHelper.CreateText("ShardsTxt", topBar.transform, "15", 25, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            menuUI.shardsText.gameObject.AddComponent<LayoutElement>().preferredWidth = 80f;

            menuUI.settingsButton = UIThemeHelper.CreateButton("SettingsBtn", topBar.transform, "SETTINGS", UIThemeHelper.MutedSlate, 18, btnSecondary);
            menuUI.settingsButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 165f;

            // Left Action Dock (Clean esports navigation + Pilot Rank header)
            var leftPanel = UIThemeHelper.CreatePanel("LeftMenu", safeGo.transform, UIThemeHelper.PanelDark, panelAcc);
            var lRt = leftPanel.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0.05f);
            lRt.anchorMax = new Vector2(0f, 0.87f);
            lRt.pivot = new Vector2(0f, 0.5f);
            lRt.sizeDelta = new Vector2(405f, 0f);
            lRt.anchoredPosition = new Vector2(28f, 0f);

            var lVlg = leftPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            lVlg.padding = new RectOffset(16, 16, 12, 12);
            lVlg.spacing = 8f;
            lVlg.childControlWidth = true;
            lVlg.childControlHeight = true;
            lVlg.childForceExpandWidth = true;
            lVlg.childForceExpandHeight = false;

            var profCard = UIThemeHelper.CreatePanel("PilotCard", leftPanel.transform, UIThemeHelper.PanelCard, panelSp);
            profCard.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            var pVlg = profCard.gameObject.AddComponent<VerticalLayoutGroup>();
            pVlg.padding = new RectOffset(12, 12, 6, 6);
            pVlg.spacing = 3f;
            pVlg.childControlWidth = true;
            pVlg.childControlHeight = true;
            pVlg.childForceExpandWidth = true;
            pVlg.childForceExpandHeight = false;

            menuUI.pilotRankText = UIThemeHelper.CreateText("PilotRank", profCard.transform, "LV.1 SCRAPYARD ROOKIE  |  XP 0/100", 16, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(menuUI.pilotRankText, 11, 16);
            menuUI.pilotRankText.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            menuUI.recordText = UIThemeHelper.CreateText("Record", profCard.transform, "WINS: 0  |  K.O.: 0  |  STREAK: 0", 15, TextAnchor.MiddleLeft, new Color(0.92f, 0.85f, 0.74f));
            UIThemeHelper.ConfigureTextBestFit(menuUI.recordText, 10, 15);
            menuUI.recordText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            menuUI.wastelandHubButton = UIThemeHelper.CreateButton("WastelandBtn", leftPanel.transform, "ENTER WASTELAND (3D WORLD)", UIThemeHelper.AccentOrange, 21, btnPrimary);
            menuUI.wastelandHubButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 66f;

            menuUI.storyButton = UIThemeHelper.CreateButton("StoryBtn", leftPanel.transform, "STORY CAMPAIGN", UIThemeHelper.AccentGold, 20, btnPrimary);
            menuUI.storyButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;

            menuUI.tournamentsButton = UIThemeHelper.CreateButton("TournamentsBtn", leftPanel.transform, "BRACKET TOURNAMENTS", UIThemeHelper.PrimaryCyan, 20, btnPrimary);
            menuUI.tournamentsButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;

            menuUI.careerButton = UIThemeHelper.CreateButton("CareerBtn", leftPanel.transform, "BOUNTY FIGHTS", new Color(0.84f, 0.38f, 0.14f), 19, btnSecondary);
            menuUI.careerButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;

            menuUI.quickSparButton = UIThemeHelper.CreateButton("QuickSparBtn", leftPanel.transform, "SPARRING PIT", UIThemeHelper.MutedSlate, 17, btnSecondary);
            menuUI.quickSparButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;

            menuUI.workshopButton = UIThemeHelper.CreateButton("WorkshopBtn", leftPanel.transform, "SCRAP GARAGE", UIThemeHelper.AccentGold, 18, btnPrimary);
            menuUI.workshopButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            menuUI.skillLabButton = UIThemeHelper.CreateButton("SkillLabBtn", leftPanel.transform, "SKILL TREE & PART SKILLS", new Color(0.55f, 0.34f, 0.22f), 17, btnSecondary);
            menuUI.skillLabButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            menuUI.blackMarketButton = UIThemeHelper.CreateButton("BlackMarketBtn", leftPanel.transform, "BLACK MARKET", new Color(0.28f, 0.16f, 0.28f), 17, btnSecondary);
            menuUI.blackMarketButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            menuUI.undergroundButton = UIThemeHelper.CreateButton("UndergroundBtn", leftPanel.transform, "UNDERGROUND STADIUM", new Color(0.45f, 0.12f, 0.14f), 17, btnSecondary);
            menuUI.undergroundButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            // Right Operations & Contracts Glass Drawer (Leaves centerpiece robot 100% unobstructed)
            var rightPanel = UIThemeHelper.CreatePanel("RightOperations", safeGo.transform, UIThemeHelper.PanelDark, panelSp);
            var rRt = rightPanel.rectTransform;
            rRt.anchorMin = new Vector2(1f, 0.05f);
            rRt.anchorMax = new Vector2(1f, 0.87f);
            rRt.pivot = new Vector2(1f, 0.5f);
            rRt.sizeDelta = new Vector2(440f, 0f);
            rRt.anchoredPosition = new Vector2(-28f, 0f);

            var roVlg = rightPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            roVlg.padding = new RectOffset(18, 18, 16, 16);
            roVlg.spacing = 10f;
            roVlg.childControlWidth = true;
            roVlg.childControlHeight = true;
            roVlg.childForceExpandWidth = true;
            roVlg.childForceExpandHeight = false;

            var opsHdr = UIThemeHelper.CreateText("OpsHeader", rightPanel.transform, "WASTELAND LOG & FIGHT CONTRACTS", 19, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(opsHdr, 13, 19);
            opsHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            var storyBanner = UIThemeHelper.CreatePanel("StoryBanner", rightPanel.transform, UIThemeHelper.PanelCard, panelAcc);
            storyBanner.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;
            menuUI.storyObjectiveText = UIThemeHelper.CreateText("StoryTxt", storyBanner.transform, "STORY: Enter the Wasteland Compound", 15, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(menuUI.storyObjectiveText, 11, 15);
            UIThemeHelper.StretchFull(menuUI.storyObjectiveText.rectTransform, 10f);

            var dailyCard = UIThemeHelper.CreatePanel("DailyBounty", rightPanel.transform, UIThemeHelper.PanelCard, panelAcc);
            dailyCard.gameObject.AddComponent<LayoutElement>().preferredHeight = 112f;
            var dVlg = dailyCard.gameObject.AddComponent<VerticalLayoutGroup>();
            dVlg.padding = new RectOffset(14, 14, 10, 10);
            dVlg.spacing = 8f;
            dVlg.childControlWidth = true;
            dVlg.childControlHeight = true;
            dVlg.childForceExpandWidth = true;
            dVlg.childForceExpandHeight = false;

            menuUI.dailyMissionText = UIThemeHelper.CreateText("MissionTxt", dailyCard.transform, "DAILY BOUNTY: Fight 3 Matches (0/3)", 17, TextAnchor.MiddleLeft, Color.white);
            UIThemeHelper.ConfigureTextBestFit(menuUI.dailyMissionText, 12, 17);
            menuUI.dailyMissionText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            menuUI.claimDailyButton = UIThemeHelper.CreateButton("ClaimBtn", dailyCard.transform, "0/3", UIThemeHelper.AccentGreen, 19, btnPrimary);
            menuUI.claimDailyButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            menuUI.claimDailyLabel = menuUI.claimDailyButton.GetComponentInChildren<Text>();

            var contractsCard = UIThemeHelper.CreatePanel("ContractsCard", rightPanel.transform, UIThemeHelper.PanelCard, panelSp);
            contractsCard.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var cVlg = contractsCard.gameObject.AddComponent<VerticalLayoutGroup>();
            cVlg.padding = new RectOffset(14, 14, 12, 12);
            cVlg.spacing = 10f;
            cVlg.childControlWidth = true;
            cVlg.childControlHeight = true;
            cVlg.childForceExpandWidth = true;
            cVlg.childForceExpandHeight = false;

            menuUI.contractTexts = new Text[3];
            menuUI.contractButtons = new Button[3];
            for (int ci = 0; ci < 3; ci++)
            {
                var cRow = UIThemeHelper.CreatePanel("ContractRow_" + ci, contractsCard.transform, new Color(0.06f, 0.09f, 0.16f, 0.90f), panelSp);
                cRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
                var rHlg = cRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                rHlg.padding = new RectOffset(10, 10, 6, 6);
                rHlg.spacing = 8f;
                rHlg.childControlWidth = true;
                rHlg.childControlHeight = true;
                rHlg.childForceExpandWidth = false;
                rHlg.childForceExpandHeight = true;

                var cTxt = UIThemeHelper.CreateText("Txt", cRow.transform, $"CONTRACT {ci + 1}", 14, TextAnchor.MiddleLeft, Color.white);
                UIThemeHelper.ConfigureTextBestFit(cTxt, 10, 14);
                cTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                menuUI.contractTexts[ci] = cTxt;

                var cBtn = UIThemeHelper.CreateButton("Claim", cRow.transform, "ACTIVE", UIThemeHelper.PrimaryCyan, 15, btnSecondary);
                cBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 96f;
                menuUI.contractButtons[ci] = cBtn;
            }

            BuildLeagueModal(safeGo.transform, menuUI, panelSp, btnPrimary, btnSecondary);
            menuUI.tournamentModal = WastelandContentBuilder.BuildSharedTournamentModal(safeGo.transform);
            menuUI.storyModal = WastelandContentBuilder.BuildSharedStoryModal(safeGo.transform);
            menuUI.skillTreeModal = SkillTreeUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSecondary);
            menuUI.blackMarketModal = BlackMarketUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSecondary);
            menuUI.undergroundModal = UndergroundStadiumUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSecondary);
            menuUI.settingsModal = BuildGraphicsModal(safeGo.transform, panelSp, btnPrimary, btnSecondary);

            EditorSceneManager.SaveScene(scene, ScenesRoot + "/MainMenu.unity");
        }

        private static void BuildLeagueModal(Transform safeRoot, MainMenuUI menuUI, Sprite panelSp, Sprite btnPrimary, Sprite btnSecondary)
        {
            var modal = UIThemeHelper.CreatePanel("LeagueSelectModal", safeRoot, new Color(0.05f, 0.07f, 0.12f, 0.97f), panelSp);
            UIThemeHelper.StretchFull(modal.rectTransform, 24f);
            var leagueUI = modal.gameObject.AddComponent<LeagueSelectUI>();
            leagueUI.cardSprite = panelSp;
            leagueUI.buttonSprite = btnPrimary;
            leagueUI.starFilled = LoadUISprite("ui_star_filled.png");
            leagueUI.starEmpty = LoadUISprite("ui_star_empty.png");
            menuUI.leagueSelectModal = leagueUI;

            var header = UIThemeHelper.CreateText("Header", modal.transform, "CAREER LEAGUES — CHOOSE YOUR OPPONENT", 34, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(header, 20, 34);
            SetRect(header.rectTransform, 0.03f, 0.88f, 0.80f, 0.97f);

            leagueUI.closeButton = UIThemeHelper.CreateButton("CloseBtn", modal.transform, "BACK", UIThemeHelper.AccentRed, 24, btnSecondary);
            SetRect(leagueUI.closeButton.GetComponent<RectTransform>(), 0.83f, 0.89f, 0.97f, 0.96f);

            var tabRow = UIThemeHelper.CreateUIObject("LeagueTabs", modal.transform);
            SetRect(tabRow.GetComponent<RectTransform>(), 0.03f, 0.78f, 0.97f, 0.86f);
            var tHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 14f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;

            leagueUI.leagueTabButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                leagueUI.leagueTabButtons[i] = UIThemeHelper.CreateButton("Tab_" + i, tabRow.transform,
                    $"L{i + 1}: {GameDatabase.LeagueNames[i]}", UIThemeHelper.MutedSlate, 20, btnSecondary);
            }

            var cards = UIThemeHelper.CreateUIObject("CardsRow", modal.transform);
            SetRect(cards.GetComponent<RectTransform>(), 0.02f, 0.03f, 0.98f, 0.76f);
            var chlg = cards.AddComponent<HorizontalLayoutGroup>();
            chlg.spacing = 20f;
            chlg.childAlignment = TextAnchor.MiddleCenter;
            chlg.childControlWidth = true;
            chlg.childControlHeight = true;
            chlg.childForceExpandWidth = false;
            chlg.childForceExpandHeight = false;
            leagueUI.cardsContainer = cards.transform;

            modal.gameObject.SetActive(false);
        }

        // ======================================================================
        // SCENE 2: GARAGE (DEEP MECHA WORKSHOP)
        // ======================================================================
        private static void BuildGarageScene(GameDatabase db, VolumeProfile volProfile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLightingAndBackdrop(new Color(0.06f, 0.08f, 0.14f, 1f), new Vector3(-0.6f, 1.78f, -3.75f), new Vector3(0.35f, 1.12f, 0f), volProfile);
            EnsureEventSystem();

            Vector3 botCenter = new Vector3(-1.15f, 0f, 0f);
            SpawnHangarEnvironment(botCenter);

            var botGo = new GameObject("PreviewRobot");
            botGo.transform.position = botCenter;
            botGo.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
            var builder = botGo.AddComponent<RobotBuilder>();
            var vis = botGo.AddComponent<RobotVisualController>();
            builder.ApplyLoadout(db, "head_a01", "torso_a01", "larm_a01", "rarm_a01", "legs_a01", "core_a01", "color_asset_default", 0, "skel_a01");
            vis.Initialize(true);

            var tt = botGo.AddComponent<GarageTurntableController>();
            tt.targetRoot = botGo.transform;

            var camCtrl = Camera.main.gameObject.AddComponent<GarageCameraController>();
            camCtrl.robotTarget = botGo.transform;
            camCtrl.FocusOnFullBody();

            var canvas = CreateCanvas("GarageCanvas");
            var safeGo = UIThemeHelper.CreateUIObject("SafeArea", canvas.transform);
            UIThemeHelper.StretchFull(safeGo.GetComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            var panelSp = LoadUISprite("ui_panel_rounded.png");
            var panelAcc = LoadUISprite("ui_panel_accent.png");
            var btnPrimary = LoadUISprite("ui_button_primary.png");
            var btnSecondary = LoadUISprite("ui_button_secondary.png");
            var barBg = LoadUISprite("ui_bar_bg.png");
            var barFill = LoadUISprite("ui_bar_fill.png");

            var garageUI = canvas.gameObject.AddComponent<GarageUI>();
            garageUI.previewRobot = builder;
            garageUI.previewVisuals = vis;
            garageUI.cameraController = camCtrl;
            garageUI.cardSprite = panelSp;
            garageUI.buttonSprite = btnPrimary;

            // Top Header
            var topBar = UIThemeHelper.CreatePanel("TopBar", safeGo.transform, UIThemeHelper.PanelDark, panelAcc);
            var tRt = topBar.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.sizeDelta = new Vector2(-36f, 80f);
            tRt.anchoredPosition = new Vector2(0f, -12f);

            var tHlg = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tHlg.padding = new RectOffset(16, 16, 10, 10);
            tHlg.spacing = 14f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = false;
            tHlg.childAlignment = TextAnchor.MiddleLeft;

            garageUI.backButton = UIThemeHelper.CreateButton("BackBtn", topBar.transform, "< MENU", UIThemeHelper.MutedSlate, 21, btnSecondary);
            garageUI.backButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 140f;

            var hdr = UIThemeHelper.CreateText("Title", topBar.transform, "MECHA BUILDER & SHOP", 28, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hdr, 16, 28);
            hdr.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var coinIc = UIThemeHelper.CreatePanel("CoinIcon", topBar.transform, Color.white, LoadUISprite("icon_coin.png"));
            coinIc.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            garageUI.scrapText = UIThemeHelper.CreateText("Scrap", topBar.transform, "350", 25, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            garageUI.scrapText.gameObject.AddComponent<LayoutElement>().preferredWidth = 110f;

            var shardIc = UIThemeHelper.CreatePanel("ShardIcon", topBar.transform, Color.white, LoadUISprite("icon_shard.png"));
            shardIc.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            garageUI.shardsText = UIThemeHelper.CreateText("Shards", topBar.transform, "15", 25, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            garageUI.shardsText.gameObject.AddComponent<LayoutElement>().preferredWidth = 90f;

            garageUI.gfxButton = UIThemeHelper.CreateButton("GfxBtn", topBar.transform, "GFX", UIThemeHelper.MutedSlate, 21, btnSecondary);
            garageUI.gfxButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 100f;

            garageUI.blackMarketButton = UIThemeHelper.CreateButton("BlackMktBtn", topBar.transform, "BLACK MKT", new Color(0.32f, 0.14f, 0.28f), 19, btnSecondary);
            garageUI.blackMarketButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 145f;

            garageUI.fightNowButton = UIThemeHelper.CreateButton("FightNow", topBar.transform, "FIGHT NOW!", UIThemeHelper.AccentOrange, 23, btnPrimary);
            garageUI.fightNowButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;

            // Preview Mode Banner (above robot on left)
            var prevBanner = UIThemeHelper.CreatePanel("PreviewBanner", safeGo.transform, new Color(0.08f, 0.24f, 0.36f, 0.92f), panelSp);
            var pbRt = prevBanner.rectTransform;
            pbRt.anchorMin = new Vector2(0.02f, 0.82f);
            pbRt.anchorMax = new Vector2(0.39f, 0.89f);
            pbRt.offsetMin = Vector2.zero;
            pbRt.offsetMax = Vector2.zero;
            var pbHlg = prevBanner.gameObject.AddComponent<HorizontalLayoutGroup>();
            pbHlg.padding = new RectOffset(12, 12, 6, 6);
            pbHlg.spacing = 10f;
            pbHlg.childControlWidth = true;
            pbHlg.childControlHeight = true;
            garageUI.previewBanner = prevBanner.gameObject;
            garageUI.previewBannerText = UIThemeHelper.CreateText("PrevTxt", prevBanner.transform, "PREVIEW MODE", 18, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(garageUI.previewBannerText, 12, 18);
            garageUI.resetPreviewButton = UIThemeHelper.CreateButton("ResetPrev", prevBanner.transform, "RESET", UIThemeHelper.AccentRed, 17, btnSecondary);
            garageUI.resetPreviewButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 110f;
            prevBanner.gameObject.SetActive(false);

            // Studio Controls Strip (above bottom telemetry)
            var ctrlStrip = UIThemeHelper.CreateUIObject("StudioToolbar", safeGo.transform);
            var csRt = ctrlStrip.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(0.02f, 0.31f);
            csRt.anchorMax = new Vector2(0.40f, 0.37f);
            csRt.offsetMin = Vector2.zero;
            csRt.offsetMax = Vector2.zero;
            var csHlg = ctrlStrip.AddComponent<HorizontalLayoutGroup>();
            csHlg.spacing = 8f;
            csHlg.childControlWidth = true;
            csHlg.childControlHeight = true;

            garageUI.fullViewButton = UIThemeHelper.CreateButton("FullView", ctrlStrip.transform, "FULL VIEW", UIThemeHelper.MutedSlate, 16, btnSecondary);
            garageUI.testPunchButton = UIThemeHelper.CreateButton("TestPunch", ctrlStrip.transform, "TEST PUNCH!", UIThemeHelper.AccentOrange, 16, btnPrimary);
            garageUI.autoBestButton = UIThemeHelper.CreateButton("AutoBest", ctrlStrip.transform, "AUTO-BEST", UIThemeHelper.AccentGreen, 16, btnSecondary);

            garageUI.loadoutSlotButtons = new Button[3];
            for (int b = 0; b < 3; b++)
            {
                garageUI.loadoutSlotButtons[b] = UIThemeHelper.CreateButton("Build_" + b, ctrlStrip.transform, $"B{b + 1}", UIThemeHelper.MutedSlate, 16, btnSecondary);
                garageUI.loadoutSlotButtons[b].gameObject.AddComponent<LayoutElement>().preferredWidth = 64f;
            }

            // Bottom-Left Chamfered Stats & Visual Bars Card
            var statsPanel = UIThemeHelper.CreatePanel("StatsPanel", safeGo.transform, UIThemeHelper.PanelDark, panelAcc);
            var sRt = statsPanel.rectTransform;
            sRt.anchorMin = new Vector2(0.02f, 0.03f);
            sRt.anchorMax = new Vector2(0.40f, 0.30f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            var sVlg = statsPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            sVlg.padding = new RectOffset(14, 14, 10, 10);
            sVlg.spacing = 4f;
            sVlg.childControlWidth = true;
            sVlg.childControlHeight = true;
            sVlg.childForceExpandWidth = true;
            sVlg.childForceExpandHeight = false;

            garageUI.statsSummaryText = UIThemeHelper.CreateText("StatsText", statsPanel.transform, "POWER RATING: 240", 17, TextAnchor.MiddleCenter, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(garageUI.statsSummaryText, 12, 17);
            garageUI.statsSummaryText.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            UIThemeHelper.CreateStatBar(statsPanel.transform, "HP", UIThemeHelper.AccentGreen, barBg, barFill, out garageUI.hpStatBar, out garageUI.hpStatVal);
            UIThemeHelper.CreateStatBar(statsPanel.transform, "ATK", UIThemeHelper.AccentOrange, barBg, barFill, out garageUI.atkStatBar, out garageUI.atkStatVal);
            UIThemeHelper.CreateStatBar(statsPanel.transform, "SPD", UIThemeHelper.PrimaryCyan, barBg, barFill, out garageUI.spdStatBar, out garageUI.spdStatVal);
            UIThemeHelper.CreateStatBar(statsPanel.transform, "DEF", new Color(0.55f, 0.72f, 1f), barBg, barFill, out garageUI.defStatBar, out garageUI.defStatVal);
            UIThemeHelper.CreateStatBar(statsPanel.transform, "STM", UIThemeHelper.AccentGold, barBg, barFill, out garageUI.stmStatBar, out garageUI.stmStatVal);

            garageUI.setBonusText = UIThemeHelper.CreateText("SetBonusText", statsPanel.transform, "SET SYNERGY: SCRAPWORKS 3/6", 13, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(garageUI.setBonusText, 10, 13);
            garageUI.setBonusText.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Right Catalog Panel
            var rightPanel = UIThemeHelper.CreatePanel("CatalogPanel", safeGo.transform, UIThemeHelper.PanelDark, panelSp);
            var rRt = rightPanel.rectTransform;
            rRt.anchorMin = new Vector2(0.42f, 0.03f);
            rRt.anchorMax = new Vector2(0.98f, 0.89f);
            rRt.offsetMin = Vector2.zero;
            rRt.offsetMax = Vector2.zero;

            var rVlg = rightPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            rVlg.padding = new RectOffset(18, 18, 16, 16);
            rVlg.spacing = 10f;
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = true;
            rVlg.childForceExpandWidth = true;
            rVlg.childForceExpandHeight = false;

            var catRow = UIThemeHelper.CreateUIObject("CategoryTabs", rightPanel.transform);
            catRow.AddComponent<LayoutElement>().preferredHeight = 54f;
            var cHlg = catRow.AddComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 10f;
            cHlg.childControlWidth = true;
            cHlg.childControlHeight = true;

            string[] catNames = { "PARTS & FRAMES (180+)", "PRE-MADE BOTS", "PAINT & FINISH", "SKILL LAB" };
            garageUI.categoryTabButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                garageUI.categoryTabButtons[i] = UIThemeHelper.CreateButton("Cat_" + i, catRow.transform, catNames[i], UIThemeHelper.MutedSlate, 18, btnSecondary);
            }

            var slotRow = UIThemeHelper.CreateUIObject("SlotFilters", rightPanel.transform);
            slotRow.AddComponent<LayoutElement>().preferredHeight = 44f;
            var sHlg = slotRow.AddComponent<HorizontalLayoutGroup>();
            sHlg.spacing = 6f;
            sHlg.childControlWidth = true;
            sHlg.childControlHeight = true;
            garageUI.slotFilterRow = slotRow;

            string[] slotNames = { "FRAME", "HEAD", "TORSO", "L-ARM", "R-ARM", "LEGS", "CORE" };
            garageUI.slotFilterButtons = new Button[7];
            for (int i = 0; i < 7; i++)
            {
                garageUI.slotFilterButtons[i] = UIThemeHelper.CreateButton("Slot_" + i, slotRow.transform, slotNames[i], UIThemeHelper.MutedSlate, 16, btnSecondary);
            }

            var seriesRow = UIThemeHelper.CreateUIObject("SeriesFilters", rightPanel.transform);
            seriesRow.AddComponent<LayoutElement>().preferredHeight = 36f;
            var serHlg = seriesRow.AddComponent<HorizontalLayoutGroup>();
            serHlg.spacing = 6f;
            serHlg.childControlWidth = true;
            serHlg.childControlHeight = true;
            string[] seriesNames = { "ALL", "SERI A", "SERI B", "CONTRABAND" };
            garageUI.seriesFilterButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                garageUI.seriesFilterButtons[i] = UIThemeHelper.CreateButton("Series_" + i, seriesRow.transform, seriesNames[i], UIThemeHelper.MutedSlate, 15, btnSecondary);
            }

            // 3D Icon Grid ScrollView (Tab 0: Parts & Frames)
            var gridScrollGo = UIThemeHelper.CreatePanel("GridScrollView", rightPanel.transform, new Color(0.05f, 0.07f, 0.11f, 0.72f), panelSp);
            var gscLe = gridScrollGo.gameObject.AddComponent<LayoutElement>();
            gscLe.flexibleHeight = 1f;
            gscLe.minHeight = 260f;
            gscLe.preferredHeight = 460f;
            var gScroll = gridScrollGo.gameObject.AddComponent<ScrollRect>();
            gScroll.horizontal = false;
            gScroll.vertical = true;
            gScroll.scrollSensitivity = 35f;
            gScroll.movementType = ScrollRect.MovementType.Clamped;

            var gViewport = UIThemeHelper.CreateUIObject("Viewport", gridScrollGo.transform);
            UIThemeHelper.StretchFull(gViewport.GetComponent<RectTransform>(), 8f);
            gViewport.AddComponent<RectMask2D>();
            gScroll.viewport = gViewport.GetComponent<RectTransform>();

            var gContent = UIThemeHelper.CreateUIObject("GridContent", gViewport.transform);
            var gcRt = gContent.GetComponent<RectTransform>();
            gcRt.anchorMin = new Vector2(0f, 1f);
            gcRt.anchorMax = new Vector2(1f, 1f);
            gcRt.pivot = new Vector2(0.5f, 1f);
            gcRt.sizeDelta = new Vector2(0f, 0f);
            var glg = gContent.AddComponent<GridLayoutGroup>();
            glg.padding = new RectOffset(8, 8, 8, 8);
            glg.cellSize = new Vector2(316f, 196f);
            glg.spacing = new Vector2(12f, 12f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            glg.childAlignment = TextAnchor.UpperCenter;
            var gFitter = gContent.AddComponent<ContentSizeFitter>();
            gFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            gScroll.content = gcRt;
            garageUI.gridScrollRect = gScroll;
            garageUI.gridContainer = gContent.transform;

            // Pinned Bottom Inspector Bar for selected Visual Grid Item
            var inspPanel = UIThemeHelper.CreatePanel("InspectorBar", rightPanel.transform, UIThemeHelper.PanelCard, panelSp);
            inspPanel.gameObject.AddComponent<LayoutElement>().preferredHeight = 166f;
            var inspHlg = inspPanel.gameObject.AddComponent<HorizontalLayoutGroup>();
            inspHlg.padding = new RectOffset(14, 14, 10, 10);
            inspHlg.spacing = 14f;
            inspHlg.childControlWidth = true;
            inspHlg.childControlHeight = true;
            inspHlg.childForceExpandWidth = false;
            inspHlg.childForceExpandHeight = true;
            garageUI.inspectorBar = inspPanel.gameObject;

            var iconFrame = UIThemeHelper.CreatePanel("IconFrame", inspPanel.transform, new Color(0.06f, 0.08f, 0.14f, 1f), panelSp);
            iconFrame.gameObject.AddComponent<LayoutElement>().preferredWidth = 144f;
            var inspIcGo = UIThemeHelper.CreateUIObject("Icon", iconFrame.transform);
            UIThemeHelper.StretchFull(inspIcGo.GetComponent<RectTransform>(), 8f);
            var inspIc = inspIcGo.AddComponent<Image>();
            inspIc.preserveAspect = true;
            garageUI.inspectorIcon = inspIc;

            var midCol = UIThemeHelper.CreateUIObject("InspectorInfo", inspPanel.transform);
            midCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var midVlg = midCol.AddComponent<VerticalLayoutGroup>();
            midVlg.spacing = 4f;
            midVlg.childControlWidth = true;
            midVlg.childControlHeight = true;
            midVlg.childForceExpandWidth = true;
            midVlg.childForceExpandHeight = false;

            garageUI.inspectorTitle = UIThemeHelper.CreateText("Title", midCol.transform, "SELECT A PART", 22, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(garageUI.inspectorTitle, 14, 22);
            garageUI.inspectorTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            garageUI.inspectorStats = UIThemeHelper.CreateText("Stats", midCol.transform, "Stats & Perk Details", 16, TextAnchor.UpperLeft, new Color(0.84f, 0.90f, 0.98f));
            UIThemeHelper.ConfigureTextBestFit(garageUI.inspectorStats, 11, 16);
            garageUI.inspectorStats.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var btnCol = UIThemeHelper.CreateUIObject("InspectorActions", inspPanel.transform);
            btnCol.AddComponent<LayoutElement>().preferredWidth = 236f;
            var bVlg = btnCol.AddComponent<VerticalLayoutGroup>();
            bVlg.spacing = 8f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;
            bVlg.childForceExpandWidth = true;
            bVlg.childForceExpandHeight = true;
            garageUI.inspectorButtonsRow = btnCol.transform;

            // Vertical List ScrollView (Tabs 1-3: Presets, Paint, Skills)
            var scrollGo = UIThemeHelper.CreatePanel("ScrollView", rightPanel.transform, new Color(0.05f, 0.07f, 0.11f, 0.72f), panelSp);
            var scLe = scrollGo.gameObject.AddComponent<LayoutElement>();
            scLe.flexibleHeight = 1f;
            scLe.minHeight = 320f;
            scLe.preferredHeight = 620f;
            var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 35f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var viewport = UIThemeHelper.CreateUIObject("Viewport", scrollGo.transform);
            UIThemeHelper.StretchFull(viewport.GetComponent<RectTransform>(), 8f);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = viewport.GetComponent<RectTransform>();

            var content = UIThemeHelper.CreateUIObject("Content", viewport.transform);
            var cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = new Vector2(0f, 0f);
            var contentVlg = content.AddComponent<VerticalLayoutGroup>();
            contentVlg.spacing = 12f;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = cRt;
            garageUI.catalogScrollRect = scroll;
            garageUI.listContainer = content.transform;

            garageUI.graphicsModal = BuildGraphicsModal(safeGo.transform, panelSp, btnPrimary, btnSecondary);
            garageUI.skillTreeModal = SkillTreeUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSecondary);
            garageUI.blackMarketModal = BlackMarketUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSecondary);

            EditorSceneManager.SaveScene(scene, ScenesRoot + "/Garage.unity");
        }

        // ======================================================================
        // SCENE 3: BOXING ARENA (360° STADIUM + SPOTLIGHTS + FREE ROAMING)
        // ======================================================================
        private static void BuildArenaScene(GameDatabase db, VolumeProfile volProfile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLightingAndBackdrop(new Color(0.16f, 0.10f, 0.06f, 1f), new Vector3(-1.8f, 2.55f, -4.6f), new Vector3(0f, 1.2f, 0.6f), volProfile);
            EnsureEventSystem();

            var camCtrl = Camera.main.gameObject.AddComponent<CombatCameraController>();

            var stadiumFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            stadiumFloor.name = "StadiumFloor";
            stadiumFloor.transform.position = new Vector3(0f, -0.72f, 0f);
            stadiumFloor.transform.localScale = new Vector3(8.5f, 1f, 8.5f);
            stadiumFloor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaRustpit.mat");

            var ringPlat = SpawnArenaMesh("RingPlatform", "Assets/Art/Models/Arena/ring_platform.obj", MaterialsRoot + "/Mat_ArenaRustpit.mat",
                Vector3.zero, Vector3.zero, new Vector3(1.38f, 1f, 1.38f));

            // Glowing wasteland thunderdome apron edge ring beneath cage
            var apronGlow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apronGlow.name = "RingApronGlow";
            var col = apronGlow.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            apronGlow.transform.position = new Vector3(0f, -0.36f, 0f);
            apronGlow.transform.localScale = new Vector3(13.85f, 0.08f, 13.85f);
            apronGlow.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_RingGlow.mat");

            Vector3[] postPositions =
            {
                new Vector3(-6.2f, 0f, -6.2f),
                new Vector3(6.2f, 0f, -6.2f),
                new Vector3(-6.2f, 0f, 6.2f),
                new Vector3(6.2f, 0f, 6.2f)
            };
            for (int i = 0; i < 4; i++)
            {
                SpawnArenaMesh("RingPost_" + i, "Assets/Art/Models/Arena/ring_post.obj", MaterialsRoot + "/Mat_Hazard.mat",
                    postPositions[i], Vector3.zero, new Vector3(1.1f, 1.15f, 1.1f));
                SpawnArenaMesh("StadiumPillar_" + i, "Assets/Art/Models/Arena/arena_pillar.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                    new Vector3(postPositions[i].x * 1.30f, -0.4f, postPositions[i].z * 1.30f), Vector3.zero, Vector3.one);
            }

            float[] ropeHeights = { 0.48f, 0.88f, 1.28f };
            string[] ropeMats = { "/Mat_RingRopeBlue.mat", "/Mat_RingRopeWhite.mat", "/Mat_RingRopeRed.mat" };
            Vector3 ropeScale = new Vector3(1.38f, 1f, 1f);
            for (int r = 0; r < 3; r++)
            {
                SpawnArenaMesh($"Rope_Back_{r}", "Assets/Art/Models/Arena/ring_rope.obj", MaterialsRoot + ropeMats[r],
                    new Vector3(0f, ropeHeights[r], 6.2f), Vector3.zero, ropeScale);
                SpawnArenaMesh($"Rope_Front_{r}", "Assets/Art/Models/Arena/ring_rope.obj", MaterialsRoot + ropeMats[r],
                    new Vector3(0f, ropeHeights[r], -6.2f), Vector3.zero, ropeScale);
                SpawnArenaMesh($"Rope_Left_{r}", "Assets/Art/Models/Arena/ring_rope.obj", MaterialsRoot + ropeMats[r],
                    new Vector3(-6.2f, ropeHeights[r], 0f), new Vector3(0f, 90f, 0f), ropeScale);
                SpawnArenaMesh($"Rope_Right_{r}", "Assets/Art/Models/Arena/ring_rope.obj", MaterialsRoot + ropeMats[r],
                    new Vector3(6.2f, ropeHeights[r], 0f), new Vector3(0f, 90f, 0f), ropeScale);
            }

            Vector3 trussScale = new Vector3(1.35f, 1f, 1f);
            SpawnArenaMesh("ArenaTruss_Back", "Assets/Art/Models/Arena/arena_truss.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                new Vector3(0f, 5.2f, 6.9f), Vector3.zero, trussScale);
            SpawnArenaMesh("ArenaTruss_Front", "Assets/Art/Models/Arena/arena_truss.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                new Vector3(0f, 5.2f, -6.9f), Vector3.zero, trussScale);
            SpawnArenaMesh("ArenaTruss_Left", "Assets/Art/Models/Arena/arena_truss.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                new Vector3(-6.9f, 5.2f, 0f), new Vector3(0f, 90f, 0f), trussScale);
            SpawnArenaMesh("ArenaTruss_Right", "Assets/Art/Models/Arena/arena_truss.obj", MaterialsRoot + "/Mat_ArenaMetal.mat",
                new Vector3(6.9f, 5.2f, 0f), new Vector3(0f, 90f, 0f), trussScale);

            SpawnArenaMesh("Billboard_Back", "Assets/Art/Models/Arena/arena_billboard.obj", MaterialsRoot + "/Mat_Billboard.mat",
                new Vector3(0f, 4.1f, 7.8f), Vector3.zero, Vector3.one);
            SpawnArenaMesh("Billboard_Front", "Assets/Art/Models/Arena/arena_billboard.obj", MaterialsRoot + "/Mat_Billboard.mat",
                new Vector3(0f, 4.1f, -7.8f), new Vector3(0f, 180f, 0f), Vector3.one);
            SpawnArenaMesh("Billboard_Left", "Assets/Art/Models/Arena/arena_billboard.obj", MaterialsRoot + "/Mat_Billboard.mat",
                new Vector3(-7.8f, 4.1f, 0f), new Vector3(0f, 90f, 0f), Vector3.one);
            SpawnArenaMesh("Billboard_Right", "Assets/Art/Models/Arena/arena_billboard.obj", MaterialsRoot + "/Mat_Billboard.mat",
                new Vector3(7.8f, 4.1f, 0f), new Vector3(0f, -90f, 0f), Vector3.one);

            SpawnArenaMesh("SpotBeam_FL", "Assets/Art/Models/Arena/light_cone.obj", MaterialsRoot + "/Mat_LightCone.mat",
                new Vector3(-3.4f, 2.9f, -3.4f), new Vector3(-16f, 0f, -16f), new Vector3(1.25f, 1.3f, 1.25f));
            SpawnArenaMesh("SpotBeam_FR", "Assets/Art/Models/Arena/light_cone.obj", MaterialsRoot + "/Mat_LightCone.mat",
                new Vector3(3.4f, 2.9f, -3.4f), new Vector3(-16f, 0f, 16f), new Vector3(1.25f, 1.3f, 1.25f));
            SpawnArenaMesh("SpotBeam_BL", "Assets/Art/Models/Arena/light_cone.obj", MaterialsRoot + "/Mat_LightCone.mat",
                new Vector3(-3.4f, 2.9f, 3.4f), new Vector3(16f, 0f, -16f), new Vector3(1.25f, 1.3f, 1.25f));
            SpawnArenaMesh("SpotBeam_BR", "Assets/Art/Models/Arena/light_cone.obj", MaterialsRoot + "/Mat_LightCone.mat",
                new Vector3(3.4f, 2.9f, 3.4f), new Vector3(16f, 0f, 16f), new Vector3(1.25f, 1.3f, 1.25f));

            // 7 Distinct ArenaTheme Stage Groups
            var stageGo = new GameObject("[ArenaStageController]");
            var stageCtrl = stageGo.AddComponent<ArenaStageController>();
            stageCtrl.ringFloorRenderer = ringPlat.GetComponentInChildren<Renderer>();
            stageCtrl.themeFloorMaterials = new Material[]
            {
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaRustpit.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaRefinery.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaCanyon.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaCitadel.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaSaltFlats.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaSubway.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaUnderground.mat")
            };
            stageCtrl.keyLight = GameObject.Find("Key Light")?.GetComponent<Light>();
            stageCtrl.rimLight = GameObject.Find("Rim Light")?.GetComponent<Light>();
            stageCtrl.themeStageGroups = new GameObject[7];
            string[] stageNames =
            {
                "Stage_Rustpit",
                "Stage_Gasworks",
                "Stage_RedCanyon",
                "Stage_Citadel",
                "Stage_SolarSaltFlats",
                "Stage_SunkenSubway",
                "Stage_UndergroundBloodRing"
            };
            string[] stagePropMats =
            {
                "/Mat_Hazard.mat",
                "/Mat_RingGlow.mat",
                "/Mat_WastelandTerrain.mat",
                "/Mat_EmissiveBase.mat",
                "/Mat_CrowdOchre.mat",
                "/Mat_ArenaMetal.mat",
                "/Mat_BrazierFlame.mat"
            };
            for (int st = 0; st < 7; st++)
            {
                var grp = new GameObject(stageNames[st]);
                grp.transform.SetParent(stageGo.transform, false);
                Material propMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + stagePropMats[st]);
                int propCount = st >= 4 ? 8 : 6;
                for (int p = 0; p < propCount; p++)
                {
                    float ang = p * (360f / propCount) * Mathf.Deg2Rad;
                    float rad = 10.5f + (p % 2) * 2.2f;
                    PrimitiveType shape = (st == 1 || st == 5) ? PrimitiveType.Cylinder : (st == 4 || st == 6 ? PrimitiveType.Capsule : PrimitiveType.Cube);
                    var prop = GameObject.CreatePrimitive(shape);
                    prop.name = stageNames[st] + "_Prop_" + p;
                    var pc = prop.GetComponent<Collider>();
                    if (pc != null) UnityEngine.Object.DestroyImmediate(pc);
                    prop.transform.SetParent(grp.transform, false);
                    float heightScale = 2.0f + (st % 4) * 0.75f + (p % 2) * 0.45f;
                    float widthScale = st == 4 ? 2.1f : (st == 6 ? 1.25f : 1.6f);
                    prop.transform.position = new Vector3(Mathf.Cos(ang) * rad, heightScale * 0.5f, Mathf.Sin(ang) * rad);
                    prop.transform.localScale = new Vector3(widthScale, heightScale, widthScale);
                    prop.GetComponent<Renderer>().sharedMaterial = propMat;
                }
                grp.SetActive(st == 0);
                stageCtrl.themeStageGroups[st] = grp;
            }

            var pGo = new GameObject("PlayerFighter");
            pGo.transform.position = new Vector3(0f, 0f, -0.75f);
            pGo.transform.rotation = Quaternion.identity;
            pGo.AddComponent<RobotBuilder>();
            pGo.AddComponent<RobotVisualController>();
            var playerCtrl = pGo.AddComponent<FighterController>();

            var oGo = new GameObject("OpponentFighter");
            oGo.transform.position = new Vector3(0f, 0f, 1.15f);
            oGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            oGo.AddComponent<RobotBuilder>();
            oGo.AddComponent<RobotVisualController>();
            var oppCtrl = oGo.AddComponent<FighterController>();

            camCtrl.playerTarget = pGo.transform;
            camCtrl.opponentTarget = oGo.transform;

            var sysGo = new GameObject("[CombatSystems]");
            var combatMgr = sysGo.AddComponent<CombatManager>();
            var inputCtrl = sysGo.AddComponent<PlayerInputController>();
            var aiCtrl = sysGo.AddComponent<EnemyAIController>();
            var vfxMgr = sysGo.AddComponent<CombatVFXManager>();
            var crowdCtrl = BuildArenaSpectatorsAndBraziers();
            combatMgr.crowdController = crowdCtrl;

            inputCtrl.playerFighter = playerCtrl;
            aiCtrl.aiFighter = oppCtrl;

            combatMgr.playerSpawn = pGo.transform;
            combatMgr.opponentSpawn = oGo.transform;
            combatMgr.playerFighter = playerCtrl;
            combatMgr.opponentFighter = oppCtrl;
            combatMgr.playerInput = inputCtrl;
            combatMgr.enemyAI = aiCtrl;
            combatMgr.vfxManager = vfxMgr;
            combatMgr.cameraController = camCtrl;
            combatMgr.stageController = stageCtrl;

            var popupCanvas = CreateCanvas("PopupCanvas");
            popupCanvas.sortingOrder = 5;
            vfxMgr.worldPopupCanvas = popupCanvas;
            vfxMgr.sparkSprite = LoadUISprite("ui_spark_burst.png");

            var hudCanvas = CreateCanvas("ArenaHUDCanvas");
            hudCanvas.sortingOrder = 10;
            var safeGo = UIThemeHelper.CreateUIObject("SafeArea", hudCanvas.transform);
            UIThemeHelper.StretchFull(safeGo.GetComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            var hud = hudCanvas.gameObject.AddComponent<FightHUD>();
            hud.combatManager = combatMgr;
            hud.playerInput = inputCtrl;
            combatMgr.fightHUD = hud;

            BuildArenaHUDLayout(safeGo.transform, hud, inputCtrl);

            EditorSceneManager.SaveScene(scene, ScenesRoot + "/Arena.unity");
        }

        private static void BuildArenaHUDLayout(Transform safeRoot, FightHUD hud, PlayerInputController inputCtrl)
        {
            var panelSp = LoadUISprite("ui_panel_rounded.png");
            var panelAcc = LoadUISprite("ui_panel_accent.png");
            var joyRing = LoadUISprite("ui_joystick_ring.png");
            var joyKnob = LoadUISprite("ui_joystick_knob.png");
            var btnPrimary = LoadUISprite("ui_button_primary.png");
            var btnSecondary = LoadUISprite("ui_button_secondary.png");
            var barBg = LoadUISprite("ui_bar_bg.png");
            var barFill = LoadUISprite("ui_bar_fill.png");

            // Non-blocking Low-HP Danger Vignette Frame
            var vigImg = UIThemeHelper.CreatePanel("DangerVignette", safeRoot, new Color(0.95f, 0.08f, 0.12f, 0f), panelSp);
            UIThemeHelper.StretchFull(vigImg.rectTransform);
            vigImg.fillCenter = false;
            vigImg.raycastTarget = false;
            hud.dangerVignette = vigImg;

            var topArea = UIThemeHelper.CreateUIObject("TopHUD", safeRoot);
            var topRt = topArea.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.02f, 0.80f);
            topRt.anchorMax = new Vector2(0.98f, 0.98f);
            topRt.offsetMin = Vector2.zero;
            topRt.offsetMax = Vector2.zero;

            hud.playerNameText = UIThemeHelper.CreateText("PlayerName", topArea.transform, "IRON CHALLENGER", 22, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            SetRect(hud.playerNameText.rectTransform, 0f, 0.74f, 0.38f, 1f);
            CreateMeterBar("PlayerHP", topArea.transform, 0f, 0.48f, 0.38f, 0.73f, UIThemeHelper.AccentGreen, barBg, barFill, out hud.playerHpFill, out hud.playerHpTrailFill);
            CreateMeterBar("PlayerStamina", topArea.transform, 0f, 0.30f, 0.32f, 0.45f, UIThemeHelper.AccentGold, barBg, barFill, out hud.playerStaminaFill, out _);
            CreateMeterBar("PlayerOD", topArea.transform, 0f, 0.14f, 0.24f, 0.27f, UIThemeHelper.PrimaryCyan, barBg, barFill, out hud.playerOverdriveFill, out _);
            CreateMeterBar("PlayerGuard", topArea.transform, 0.25f, 0.14f, 0.38f, 0.27f, new Color(0.85f, 0.72f, 0.45f), barBg, barFill, out hud.playerGuardFill, out _);
            hud.armorIntegrityText = UIThemeHelper.CreateText("ArmorIntegrity", topArea.transform, "HEAD 100%  |  CHEST 100%  |  ARMS 100%", 12, TextAnchor.MiddleLeft, new Color(0.92f, 0.85f, 0.74f));
            UIThemeHelper.ConfigureTextBestFit(hud.armorIntegrityText, 9, 12);
            SetRect(hud.armorIntegrityText.rectTransform, 0f, 0f, 0.38f, 0.13f);

            hud.opponentNameText = UIThemeHelper.CreateText("OpponentName", topArea.transform, "OPPONENT", 22, TextAnchor.MiddleRight, UIThemeHelper.AccentOrange);
            SetRect(hud.opponentNameText.rectTransform, 0.62f, 0.72f, 1f, 1f);
            CreateMeterBar("OpponentHP", topArea.transform, 0.62f, 0.42f, 1f, 0.70f, UIThemeHelper.AccentRed, barBg, barFill, out hud.opponentHpFill, out hud.opponentHpTrailFill);
            CreateMeterBar("OpponentStamina", topArea.transform, 0.68f, 0.22f, 1f, 0.38f, UIThemeHelper.AccentGold, barBg, barFill, out hud.opponentStaminaFill, out _);
            CreateMeterBar("OpponentOD", topArea.transform, 0.74f, 0.03f, 1f, 0.18f, UIThemeHelper.AccentOrange, barBg, barFill, out hud.opponentOverdriveFill, out _);

            var clockPanel = UIThemeHelper.CreatePanel("ClockPanel", topArea.transform, UIThemeHelper.PanelDark, panelAcc);
            SetRect(clockPanel.rectTransform, 0.43f, 0.16f, 0.57f, 0.96f);
            hud.roundText = UIThemeHelper.CreateText("Round", clockPanel.transform, "ROUND 1/3", 18, TextAnchor.UpperCenter, UIThemeHelper.AccentGold);
            SetRect(hud.roundText.rectTransform, 0f, 0.58f, 1f, 0.94f);
            hud.timerText = UIThemeHelper.CreateText("Timer", clockPanel.transform, "60", 40, TextAnchor.LowerCenter, Color.white);
            SetRect(hud.timerText.rectTransform, 0f, 0.06f, 1f, 0.62f);

            hud.pauseButton = UIThemeHelper.CreateButton("PauseBtn", topArea.transform, "II", UIThemeHelper.MutedSlate, 22, btnSecondary);
            SetRect(hud.pauseButton.GetComponent<RectTransform>(), 0.385f, 0.46f, 0.425f, 0.94f);

            // Live Crowd Hype Momentum Bar & Sweet-Spot Spacing Badge
            CreateMeterBar("CrowdHypeBar", safeRoot, 0.38f, 0.775f, 0.62f, 0.815f, UIThemeHelper.PrimaryCyan, barBg, barFill, out hud.crowdHypeFill, out _);
            hud.crowdHypeFill.fillAmount = 0f;
            hud.crowdHypeText = UIThemeHelper.CreateText("HypeText", hud.crowdHypeFill.transform.parent, "CROWD HYPE 0%", 13, TextAnchor.MiddleCenter, Color.white);
            UIThemeHelper.ConfigureTextBestFit(hud.crowdHypeText, 9, 13);
            UIThemeHelper.StretchFull(hud.crowdHypeText.rectTransform, 2f);

            var rangeBadge = UIThemeHelper.CreatePanel("RangeBadge", safeRoot, new Color(0.06f, 0.09f, 0.16f, 0.88f), panelAcc);
            SetRect(rangeBadge.rectTransform, 0.38f, 0.725f, 0.62f, 0.770f);
            hud.rangeBadgeBg = rangeBadge;
            hud.rangeBadgeText = UIThemeHelper.CreateText("RangeTxt", rangeBadge.transform, "STRIKE RANGE", 14, TextAnchor.MiddleCenter, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(hud.rangeBadgeText, 9, 14);
            UIThemeHelper.StretchFull(hud.rangeBadgeText.rectTransform, 2f);

            hud.comboText = UIThemeHelper.CreateText("ComboText", safeRoot, "3x COMBO!", 42, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            SetRect(hud.comboText.rectTransform, 0.04f, 0.58f, 0.32f, 0.72f);
            hud.comboText.gameObject.SetActive(false);

            hud.bannerText = UIThemeHelper.CreateText("BannerText", safeRoot, "FIGHT!", 76, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            SetRect(hud.bannerText.rectTransform, 0.15f, 0.42f, 0.85f, 0.61f);
            var bOut = hud.bannerText.gameObject.AddComponent<Outline>();
            bOut.effectColor = Color.black;
            bOut.effectDistance = new Vector2(4f, -4f);

            // Dedicated Left-Thumb Circular Tactical Reticle Joystick (bottom-left)
            var joyBg = UIThemeHelper.CreatePanel("MoveJoystick", safeRoot, Color.white, joyRing);
            joyBg.type = Image.Type.Simple;
            joyBg.preserveAspect = true;
            SetRect(joyBg.rectTransform, 0.025f, 0.04f, 0.195f, 0.34f);
            var joyLbl = UIThemeHelper.CreateText("MoveLbl", joyBg.transform, "MOVE", 14, TextAnchor.LowerCenter, new Color(0.75f, 0.92f, 1f, 0.85f));
            SetRect(joyLbl.rectTransform, 0.15f, 0.05f, 0.85f, 0.24f);

            var joyHandle = UIThemeHelper.CreatePanel("Handle", joyBg.transform, Color.white, joyKnob);
            joyHandle.type = Image.Type.Simple;
            joyHandle.preserveAspect = true;
            joyHandle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            joyHandle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            joyHandle.rectTransform.sizeDelta = new Vector2(86f, 86f);
            joyHandle.rectTransform.anchoredPosition = Vector2.zero;

            var joystick = joyBg.gameObject.AddComponent<VirtualJoystick>();
            var joyGlow = UIThemeHelper.CreatePanel("DirectionGlow", joyBg.transform, new Color(1f, 0.62f, 0.16f, 0f), LoadUISprite("ui_joystick_glow.png"));
            joyGlow.type = Image.Type.Simple;
            joyGlow.preserveAspect = true;
            joyGlow.raycastTarget = false;
            UIThemeHelper.StretchFull(joyGlow.rectTransform, 4f);
            joyGlow.transform.SetAsFirstSibling();

            joystick.background = joyBg.rectTransform;
            joystick.handle = joyHandle.rectTransform;
            joystick.directionGlow = joyGlow;
            joystick.outerRing = joyBg;
            joystick.maxRadius = 72f;
            if (inputCtrl != null) inputCtrl.movementJoystick = joystick;

            Sprite btnCombat = LoadUISprite("ui_btn_combat_round.png") ?? btnPrimary;
            hud.lockOnButton = UIThemeHelper.CreateButton("LockOnBtn", safeRoot, "FREE ROAM", UIThemeHelper.MutedSlate, 15, btnSecondary);
            SetRect(hud.lockOnButton.GetComponent<RectTransform>(), 0.025f, 0.36f, 0.185f, 0.44f);
            hud.lockOnLabel = hud.lockOnButton.GetComponentInChildren<Text>();
            AttachActionIcon(hud.lockOnButton, LoadUISprite("ui_icon_lockon.png"), false);

            // Unified Right-Side Wasteland Industrial Combat Cluster
            var combatCluster = UIThemeHelper.CreateUIObject("CombatCluster", safeRoot);
            SetRect(combatCluster.GetComponent<RectTransform>(), 0.50f, 0.03f, 0.98f, 0.43f);

            hud.special1Button = UIThemeHelper.CreateButton("Special1", combatCluster.transform, "SPECIAL 1", UIThemeHelper.AccentOrange, 16, btnPrimary);
            SetRect(hud.special1Button.GetComponent<RectTransform>(), 0f, 0.70f, 0.32f, 1f);
            hud.special1Label = hud.special1Button.GetComponentInChildren<Text>();

            hud.partSignatureButton = UIThemeHelper.CreateButton("PartSignatureBtn", combatCluster.transform, "PART SKILL", new Color(0.18f, 0.72f, 0.78f), 16, btnPrimary);
            SetRect(hud.partSignatureButton.GetComponent<RectTransform>(), 0.34f, 0.70f, 0.66f, 1f);
            var sigCd = UIThemeHelper.CreatePanel("CooldownFill", hud.partSignatureButton.transform, new Color(1f, 0.85f, 0.22f, 0.28f), barFill);
            sigCd.type = Image.Type.Filled;
            sigCd.fillMethod = Image.FillMethod.Horizontal;
            sigCd.fillAmount = 1f;
            sigCd.raycastTarget = false;
            UIThemeHelper.StretchFull(sigCd.rectTransform, 4f);
            sigCd.transform.SetAsFirstSibling();
            hud.partSignatureCooldownFill = sigCd;
            hud.partSignatureLabel = hud.partSignatureButton.GetComponentInChildren<Text>();
            AttachActionIcon(hud.partSignatureButton, LoadUISprite("ui_icon_partskill.png"), true);

            hud.special2Button = UIThemeHelper.CreateButton("Special2", combatCluster.transform, "SPECIAL 2", new Color(0.72f, 0.28f, 0.22f), 16, btnPrimary);
            SetRect(hud.special2Button.GetComponent<RectTransform>(), 0.68f, 0.70f, 1f, 1f);
            hud.special2Label = hud.special2Button.GetComponentInChildren<Text>();

            hud.slipLeftButton = UIThemeHelper.CreateButton("SlipL", combatCluster.transform, "SLIP L", UIThemeHelper.PanelCard, 15, btnCombat);
            SetRect(hud.slipLeftButton.GetComponent<RectTransform>(), 0f, 0.36f, 0.23f, 0.66f);
            AttachActionIcon(hud.slipLeftButton, LoadUISprite("ui_icon_slip_l.png"), true);

            var guardBtn = UIThemeHelper.CreateButton("GuardHold", combatCluster.transform, "GUARD", UIThemeHelper.PrimaryCyan, 15, btnCombat);
            SetRect(guardBtn.GetComponent<RectTransform>(), 0.25f, 0.36f, 0.52f, 0.66f);
            AttachActionIcon(guardBtn, LoadUISprite("ui_icon_guard.png"), true);
            hud.guardHoldTrigger = guardBtn.gameObject.AddComponent<EventTrigger>();

            hud.slipRightButton = UIThemeHelper.CreateButton("SlipR", combatCluster.transform, "SLIP R", UIThemeHelper.PanelCard, 15, btnCombat);
            SetRect(hud.slipRightButton.GetComponent<RectTransform>(), 0.54f, 0.36f, 0.77f, 0.66f);
            AttachActionIcon(hud.slipRightButton, LoadUISprite("ui_icon_slip_r.png"), true);

            hud.dashButton = UIThemeHelper.CreateButton("DashBtn", combatCluster.transform, "DASH", UIThemeHelper.AccentGold, 15, btnCombat);
            SetRect(hud.dashButton.GetComponent<RectTransform>(), 0.79f, 0.36f, 1f, 0.66f);
            AttachActionIcon(hud.dashButton, LoadUISprite("ui_icon_dash.png"), true);

            hud.jabButton = UIThemeHelper.CreateButton("JabBtn", combatCluster.transform, "JAB", UIThemeHelper.AccentGold, 18, btnCombat);
            SetRect(hud.jabButton.GetComponent<RectTransform>(), 0f, 0f, 0.31f, 0.32f);
            AttachActionIcon(hud.jabButton, LoadUISprite("ui_icon_jab.png"), true);

            hud.hookButton = UIThemeHelper.CreateButton("HookBtn", combatCluster.transform, "HOOK (HOLD)", UIThemeHelper.AccentOrange, 16, btnCombat);
            SetRect(hud.hookButton.GetComponent<RectTransform>(), 0.335f, 0f, 0.665f, 0.32f);
            AttachActionIcon(hud.hookButton, LoadUISprite("ui_icon_hook.png"), true);
            hud.hookHoldTrigger = hud.hookButton.gameObject.AddComponent<EventTrigger>();

            hud.uppercutButton = UIThemeHelper.CreateButton("UpperBtn", combatCluster.transform, "UPPER (HOLD)", UIThemeHelper.AccentRed, 16, btnCombat);
            SetRect(hud.uppercutButton.GetComponent<RectTransform>(), 0.69f, 0f, 1f, 0.32f);
            AttachActionIcon(hud.uppercutButton, LoadUISprite("ui_icon_upper.png"), true);
            hud.upperHoldTrigger = hud.uppercutButton.gameObject.AddComponent<EventTrigger>();

            var tutPanel = UIThemeHelper.CreatePanel("TutorialBanner", safeRoot, new Color(0.06f, 0.10f, 0.18f, 0.92f), panelSp);
            SetRect(tutPanel.rectTransform, 0.22f, 0.62f, 0.78f, 0.71f);
            hud.tutorialBanner = tutPanel.gameObject;
            hud.tutorialHintText = UIThemeHelper.CreateText("Hint", tutPanel.transform, "TIP 1/3: TAP to throw fast Jabs!", 21, TextAnchor.MiddleLeft, Color.white);
            SetRect(hud.tutorialHintText.rectTransform, 0.03f, 0.08f, 0.80f, 0.92f);
            hud.skipTutorialButton = UIThemeHelper.CreateButton("Skip", tutPanel.transform, "SKIP", UIThemeHelper.MutedSlate, 18, btnSecondary);
            SetRect(hud.skipTutorialButton.GetComponent<RectTransform>(), 0.82f, 0.14f, 0.97f, 0.86f);

            var rebPanel = UIThemeHelper.CreatePanel("RebootPanel", safeRoot, new Color(0.14f, 0.05f, 0.08f, 0.94f), panelSp);
            SetRect(rebPanel.rectTransform, 0.28f, 0.32f, 0.72f, 0.64f);
            hud.rebootPanel = rebPanel.gameObject;
            hud.rebootTimerText = UIThemeHelper.CreateText("TimerTxt", rebPanel.transform, "SYSTEM DOWN! TAP REBOOT!", 28, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            SetRect(hud.rebootTimerText.rectTransform, 0.05f, 0.68f, 0.95f, 0.92f);
            CreateMeterBar("RebootBar", rebPanel.transform, 0.08f, 0.48f, 0.92f, 0.62f, UIThemeHelper.AccentGreen, barBg, barFill, out hud.rebootProgressFill, out _);
            hud.rebootTapButton = UIThemeHelper.CreateButton("RebootTap", rebPanel.transform, "TAP REBOOT!", UIThemeHelper.AccentOrange, 32, btnPrimary);
            SetRect(hud.rebootTapButton.GetComponent<RectTransform>(), 0.16f, 0.08f, 0.84f, 0.42f);

            // Pause Modal with Graphics Settings
            var pauseP = UIThemeHelper.CreatePanel("PausePanel", safeRoot, new Color(0.05f, 0.07f, 0.12f, 0.95f), panelSp);
            SetRect(pauseP.rectTransform, 0.30f, 0.22f, 0.70f, 0.78f);
            hud.pausePanel = pauseP.gameObject;
            var pTitle = UIThemeHelper.CreateText("Title", pauseP.transform, "MATCH PAUSED", 34, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            SetRect(pTitle.rectTransform, 0.08f, 0.74f, 0.92f, 0.94f);
            hud.resumeButton = UIThemeHelper.CreateButton("Resume", pauseP.transform, "RESUME FIGHT", UIThemeHelper.AccentGreen, 25, btnPrimary);
            SetRect(hud.resumeButton.GetComponent<RectTransform>(), 0.12f, 0.52f, 0.88f, 0.70f);
            hud.graphicsButton = UIThemeHelper.CreateButton("Graphics", pauseP.transform, "GRAPHICS & AUDIO", UIThemeHelper.PrimaryCyan, 24, btnSecondary);
            SetRect(hud.graphicsButton.GetComponent<RectTransform>(), 0.12f, 0.30f, 0.88f, 0.48f);
            hud.quitToMenuButton = UIThemeHelper.CreateButton("Quit", pauseP.transform, "RETIRE TO MENU", UIThemeHelper.AccentRed, 24, btnSecondary);
            SetRect(hud.quitToMenuButton.GetComponent<RectTransform>(), 0.12f, 0.08f, 0.88f, 0.26f);

            hud.graphicsModal = BuildGraphicsModal(safeRoot, panelSp, btnPrimary, btnSecondary);

            // Between-Rounds Cornerman Tactical Pit-Stop Modal
            var cornP = UIThemeHelper.CreatePanel("CornermanPanel", safeRoot, new Color(0.05f, 0.08f, 0.15f, 0.96f), panelAcc);
            SetRect(cornP.rectTransform, 0.14f, 0.18f, 0.86f, 0.82f);
            hud.cornermanPanel = cornP.gameObject;
            hud.cornermanTitleText = UIThemeHelper.CreateText("Title", cornP.transform, "ROUND 1 CORNERMAN PIT-STOP", 28, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hud.cornermanTitleText, 16, 28);
            SetRect(hud.cornermanTitleText.rectTransform, 0.04f, 0.76f, 0.96f, 0.94f);

            hud.cornermanTipText = UIThemeHelper.CreateText("CoachTip", cornP.transform, "COACH TIP", 20, TextAnchor.MiddleCenter, Color.white);
            UIThemeHelper.ConfigureTextBestFit(hud.cornermanTipText, 13, 20);
            SetRect(hud.cornermanTipText.rectTransform, 0.05f, 0.50f, 0.95f, 0.74f);

            hud.cornermanTimerText = UIThemeHelper.CreateText("TimerTxt", cornP.transform, "NEXT ROUND IN 7s", 19, TextAnchor.MiddleCenter, UIThemeHelper.PrimaryCyan);
            SetRect(hud.cornermanTimerText.rectTransform, 0.05f, 0.37f, 0.95f, 0.49f);

            var cBtnRow = UIThemeHelper.CreateUIObject("TacticButtons", cornP.transform);
            SetRect(cBtnRow.GetComponent<RectTransform>(), 0.04f, 0.08f, 0.96f, 0.35f);
            var cHlg = cBtnRow.AddComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 14f;
            cHlg.childControlWidth = true;
            cHlg.childControlHeight = true;

            hud.cornerRepairButton = UIThemeHelper.CreateButton("RepairBtn", cBtnRow.transform, "REPAIR CHASSIS\n+28% HP & GUARD", UIThemeHelper.AccentGreen, 20, btnPrimary);
            hud.cornerOverclockButton = UIThemeHelper.CreateButton("OverclockBtn", cBtnRow.transform, "OVERCLOCK CORE\n+45% OD & +STAM", UIThemeHelper.PrimaryCyan, 20, btnPrimary);
            hud.cornerTuneButton = UIThemeHelper.CreateButton("TuneBtn", cBtnRow.transform, "TACTICAL TUNE\n+15% PUNCH ATK", UIThemeHelper.AccentOrange, 20, btnPrimary);

            var resP = UIThemeHelper.CreatePanel("ResultPanel", safeRoot, new Color(0.06f, 0.08f, 0.14f, 0.96f), panelAcc);
            SetRect(resP.rectTransform, 0.18f, 0.10f, 0.82f, 0.90f);
            hud.resultPanel = resP.gameObject;
            hud.resultTitleText = UIThemeHelper.CreateText("ResultTitle", resP.transform, "KNOCKOUT VICTORY!", 42, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hud.resultTitleText, 24, 42);
            SetRect(hud.resultTitleText.rectTransform, 0.05f, 0.77f, 0.95f, 0.95f);

            hud.resultStars = new Image[3];
            var starRow = UIThemeHelper.CreateUIObject("Stars", resP.transform);
            SetRect(starRow.GetComponent<RectTransform>(), 0.25f, 0.59f, 0.75f, 0.75f);
            var sHlg = starRow.AddComponent<HorizontalLayoutGroup>();
            sHlg.spacing = 24f;
            sHlg.childAlignment = TextAnchor.MiddleCenter;
            sHlg.childControlWidth = false;
            sHlg.childControlHeight = false;
            hud.starFilled = LoadUISprite("ui_star_filled.png");
            hud.starEmpty = LoadUISprite("ui_star_empty.png");
            for (int i = 0; i < 3; i++)
            {
                var st = UIThemeHelper.CreatePanel("Star_" + i, starRow.transform, Color.white, hud.starFilled);
                st.rectTransform.sizeDelta = new Vector2(80f, 80f);
                hud.resultStars[i] = st;
            }

            hud.resultStatsText = UIThemeHelper.CreateText("Scorecard", resP.transform, "PUNCHES 0/0", 18, TextAnchor.MiddleCenter, new Color(0.80f, 0.92f, 1f));
            UIThemeHelper.ConfigureTextBestFit(hud.resultStatsText, 12, 18);
            SetRect(hud.resultStatsText.rectTransform, 0.05f, 0.42f, 0.95f, 0.57f);

            hud.resultRewardsText = UIThemeHelper.CreateText("Rewards", resP.transform, "+150 SCRAP | +8 SHARDS", 22, TextAnchor.MiddleCenter, UIThemeHelper.AccentGreen);
            UIThemeHelper.ConfigureTextBestFit(hud.resultRewardsText, 13, 22);
            SetRect(hud.resultRewardsText.rectTransform, 0.05f, 0.24f, 0.95f, 0.41f);

            var rBtns = UIThemeHelper.CreateUIObject("ResultButtons", resP.transform);
            SetRect(rBtns.GetComponent<RectTransform>(), 0.06f, 0.06f, 0.94f, 0.21f);
            var rbHlg = rBtns.AddComponent<HorizontalLayoutGroup>();
            rbHlg.spacing = 18f;
            rbHlg.childControlWidth = true;
            rbHlg.childControlHeight = true;

            hud.rematchButton = UIThemeHelper.CreateButton("Rematch", rBtns.transform, "REMATCH", UIThemeHelper.AccentOrange, 24, btnPrimary);
            hud.workshopButton = UIThemeHelper.CreateButton("Workshop", rBtns.transform, "WORKSHOP", UIThemeHelper.PrimaryCyan, 24, btnPrimary);
            hud.menuButton = UIThemeHelper.CreateButton("Menu", rBtns.transform, "MAIN MENU", UIThemeHelper.MutedSlate, 24, btnSecondary);
        }

        private static void AttachActionIcon(Button btn, Sprite iconSprite, bool stackAboveLabel)
        {
            if (btn == null || iconSprite == null) return;
            var icGo = UIThemeHelper.CreateUIObject("Icon", btn.transform);
            var icRt = icGo.GetComponent<RectTransform>();
            if (stackAboveLabel)
            {
                icRt.anchorMin = new Vector2(0.18f, 0.40f);
                icRt.anchorMax = new Vector2(0.82f, 0.90f);
            }
            else
            {
                icRt.anchorMin = new Vector2(0.06f, 0.16f);
                icRt.anchorMax = new Vector2(0.26f, 0.84f);
            }
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            var ic = icGo.AddComponent<Image>();
            ic.sprite = iconSprite;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            ic.color = new Color(1f, 0.96f, 0.88f, 0.95f);

            var lbl = btn.GetComponentInChildren<Text>();
            if (lbl != null)
            {
                var lRt = lbl.rectTransform;
                if (stackAboveLabel)
                {
                    lRt.anchorMin = new Vector2(0.04f, 0.04f);
                    lRt.anchorMax = new Vector2(0.96f, 0.40f);
                }
                else
                {
                    lRt.anchorMin = new Vector2(0.28f, 0.06f);
                    lRt.anchorMax = new Vector2(0.96f, 0.94f);
                }
                lRt.offsetMin = Vector2.zero;
                lRt.offsetMax = Vector2.zero;
            }
        }

        private static ArenaCrowdController BuildArenaSpectatorsAndBraziers()
        {
            var root = new GameObject("[ArenaCrowdAndProps]");
            var ctrl = root.AddComponent<ArenaCrowdController>();

            Material metalMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaMetal.mat");
            Material hazardMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_Hazard.mat");
            Material[] crowdMats =
            {
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_CrowdRust.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_CrowdScrap.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_CrowdOchre.mat")
            };
            Material visorMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_EmissiveBase.mat");
            Material flameMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_BrazierFlame.mat");

            GameObject MakeDeco(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 rot, Vector3 scale, Material mat)
            {
                var g = GameObject.CreatePrimitive(type);
                g.name = name;
                var c = g.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
                g.transform.SetParent(parent, false);
                g.transform.position = pos;
                g.transform.rotation = Quaternion.Euler(rot);
                g.transform.localScale = scale;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                return g;
            }

            // 4-sided Tiered Wasteland Steel Bleachers + Safety Barriers
            Vector3[] sideDirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            for (int s = 0; s < 4; s++)
            {
                Vector3 fwd = sideDirs[s];
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                // Row 1 & Row 2 Bleacher Decks
                MakeDeco(PrimitiveType.Cube, $"Bleacher_{s}_R1", root.transform, fwd * 9.6f + Vector3.up * -0.15f, new Vector3(0f, yaw, 0f), new Vector3(16.8f, 0.9f, 1.8f), metalMat);
                MakeDeco(PrimitiveType.Cube, $"Bleacher_{s}_R2", root.transform, fwd * 11.4f + Vector3.up * 0.65f, new Vector3(0f, yaw, 0f), new Vector3(18.6f, 1.5f, 1.9f), metalMat);
                MakeDeco(PrimitiveType.Cube, $"Rail_{s}", root.transform, fwd * 8.6f + Vector3.up * 0.48f, new Vector3(0f, yaw, 0f), new Vector3(16.4f, 0.16f, 0.16f), hazardMat);
            }

            // 56 Stylized Wasteland & Scrap-Bot Spectators (14 per side across 2 tiered rows)
            int totalSpec = 56;
            ctrl.spectatorBodies = new Transform[totalSpec];
            ctrl.leftArms = new Transform[totalSpec];
            ctrl.rightArms = new Transform[totalSpec];
            ctrl.baseBodyPositions = new Vector3[totalSpec];
            ctrl.phaseOffsets = new float[totalSpec];
            ctrl.speedMults = new float[totalSpec];

            int idx = 0;
            for (int s = 0; s < 4; s++)
            {
                Vector3 fwd = sideDirs[s];
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                for (int row = 0; row < 2; row++)
                {
                    int cols = 7;
                    float distOut = row == 0 ? 9.5f : 11.3f;
                    float deckY = row == 0 ? 0.35f : 1.45f;
                    for (int c = 0; c < cols; c++)
                    {
                        float lateral = Mathf.Lerp(-6.6f, 6.6f, c / (float)(cols - 1)) + ((idx % 2 == 0) ? 0.18f : -0.18f);
                        Vector3 pos = fwd * distOut + right * lateral + Vector3.up * deckY;
                        Quaternion lookRing = Quaternion.LookRotation((Vector3.up * 1.1f - pos).normalized);
                        float eulerY = lookRing.eulerAngles.y;

                        var bodyGo = MakeDeco(PrimitiveType.Cube, $"Spectator_{idx}", root.transform, pos, new Vector3(0f, eulerY, 0f), new Vector3(0.46f, 0.64f, 0.32f), crowdMats[idx % crowdMats.Length]);
                        Transform bt = bodyGo.transform;

                        // Head (some wearing glowing scrap-bot optics!)
                        var headMat = (idx % 3 == 0) ? visorMat : crowdMats[(idx + 1) % crowdMats.Length];
                        var head = MakeDeco(PrimitiveType.Cube, "Head", bt, Vector3.zero, Vector3.zero, new Vector3(0.65f, 0.48f, 0.68f), headMat);
                        head.transform.localPosition = new Vector3(0f, 0.72f, 0f);

                        // Left & Right Cheering Arm Pivots
                        var lPivot = new GameObject("LArmPivot").transform;
                        lPivot.SetParent(bt, false);
                        lPivot.localPosition = new Vector3(-0.62f, 0.35f, 0f);
                        var lArm = MakeDeco(PrimitiveType.Cube, "Arm", lPivot, Vector3.zero, Vector3.zero, new Vector3(0.24f, 0.65f, 0.24f), crowdMats[(idx + 2) % crowdMats.Length]);
                        lArm.transform.localPosition = new Vector3(0f, 0.30f, 0f);

                        var rPivot = new GameObject("RArmPivot").transform;
                        rPivot.SetParent(bt, false);
                        rPivot.localPosition = new Vector3(0.62f, 0.35f, 0f);
                        var rArm = MakeDeco(PrimitiveType.Cube, "Arm", rPivot, Vector3.zero, Vector3.zero, new Vector3(0.24f, 0.65f, 0.24f), crowdMats[(idx + 1) % crowdMats.Length]);
                        rArm.transform.localPosition = new Vector3(0f, 0.30f, 0f);

                        ctrl.spectatorBodies[idx] = bt;
                        ctrl.leftArms[idx] = lPivot;
                        ctrl.rightArms[idx] = rPivot;
                        ctrl.baseBodyPositions[idx] = bt.localPosition;
                        ctrl.phaseOffsets[idx] = idx * 0.87f;
                        ctrl.speedMults[idx] = 0.88f + (idx % 5) * 0.08f;
                        idx++;
                    }
                }
            }

            // 8 Flaming Oil-Barrel Braziers around perimeter + 4 Corner Flickering Point Lights
            Vector3[] brazierPos =
            {
                new Vector3(-7.6f, 0f, -7.6f), new Vector3(7.6f, 0f, -7.6f),
                new Vector3(-7.6f, 0f,  7.6f), new Vector3(7.6f, 0f,  7.6f),
                new Vector3(-8.2f, 0f,  0f),   new Vector3(8.2f, 0f,  0f),
                new Vector3(0f,    0f, -8.2f), new Vector3(0f,   0f,  8.2f)
            };
            ctrl.flameCores = new Transform[brazierPos.Length];
            ctrl.flameBaseScales = new Vector3[brazierPos.Length];
            ctrl.brazierLights = new Light[4];
            ctrl.brazierBaseIntensities = new float[4];

            for (int b = 0; b < brazierPos.Length; b++)
            {
                Vector3 bp = brazierPos[b];
                MakeDeco(PrimitiveType.Cylinder, $"OilBrazier_{b}", root.transform, bp + Vector3.up * 0.45f, Vector3.zero, new Vector3(0.76f, 0.55f, 0.76f), metalMat);
                var flame = MakeDeco(PrimitiveType.Sphere, $"Flame_{b}", root.transform, bp + Vector3.up * 1.15f, Vector3.zero, new Vector3(0.48f, 0.78f, 0.48f), flameMat);
                ctrl.flameCores[b] = flame.transform;
                ctrl.flameBaseScales[b] = flame.transform.localScale;

                if (b < 4)
                {
                    var lg = new GameObject($"BrazierLight_{b}");
                    lg.transform.SetParent(root.transform, false);
                    lg.transform.position = bp + Vector3.up * 1.75f;
                    var pt = lg.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.52f, 0.14f);
                    pt.range = 10.5f;
                    pt.intensity = 3.6f;
                    pt.shadows = LightShadows.None;
                    ctrl.brazierLights[b] = pt;
                    ctrl.brazierBaseIntensities[b] = 3.6f;
                }
            }

            return ctrl;
        }

        private static void CreateMeterBar(string name, Transform parent, float x0, float y0, float x1, float y1,
            Color fillCol, Sprite bgSprite, Sprite fillSprite, out Image mainFill, out Image trailFill)
        {
            var bg = UIThemeHelper.CreatePanel(name, parent, Color.white, bgSprite);
            SetRect(bg.rectTransform, x0, y0, x1, y1);

            var trail = UIThemeHelper.CreatePanel("Trail", bg.transform, new Color(1f, 1f, 1f, 0.65f), fillSprite);
            UIThemeHelper.StretchFull(trail.rectTransform, 3f);
            trail.type = Image.Type.Filled;
            trail.fillMethod = Image.FillMethod.Horizontal;
            trail.fillAmount = 1f;
            trailFill = trail;

            var fill = UIThemeHelper.CreatePanel("Fill", bg.transform, fillCol, fillSprite);
            UIThemeHelper.StretchFull(fill.rectTransform, 3f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            mainFill = fill;
        }

        private static void SetRect(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.companyName = "IronKnuckleStudio";
            PlayerSettings.productName = "Iron Knuckle: Wasteland Thunderdome";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesRoot + "/MainMenu.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/WastelandHub.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/Garage.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/Arena.unity", true)
            };
        }
    }
}

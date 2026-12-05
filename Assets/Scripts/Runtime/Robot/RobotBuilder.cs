using System.Collections.Generic;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Robot
{
    /// <summary>
    /// Assembles Seri A modular wasteland boxing mechs from a canonical skeleton frame and 6 interchangeable part slots.
    /// </summary>
    public class RobotBuilder : MonoBehaviour
    {
        public Transform PelvisPivot { get; private set; }
        public Transform TorsoPivot { get; private set; }
        public Transform HeadPivot { get; private set; }
        public Transform LeftShoulderPivot { get; private set; }
        public Transform LeftElbowPivot { get; private set; }
        public Transform RightShoulderPivot { get; private set; }
        public Transform RightElbowPivot { get; private set; }
        public Transform LeftLegPivot { get; private set; }
        public Transform RightLegPivot { get; private set; }
        public Transform CorePivot { get; private set; }
        public Transform LeftGloveTip { get; private set; }
        public Transform RightGloveTip { get; private set; }

        public VisorFaceController VisorController { get; private set; }
        public TrailRenderer LeftGloveTrail { get; private set; }
        public TrailRenderer RightGloveTrail { get; private set; }
        public float BasePelvisHeight { get; private set; } = 0.96f;
        public float BaseRigScale { get; private set; } = 1.0f;

        public class KineticPartInstance
        {
            public Transform transform;
            public MeshRenderer renderer;
            public KineticPartSpec spec;
            public PartSlot slot;
            public bool isMirrored;
            public Vector3 baseLocalPos;
            public Quaternion baseLocalRot;
            public Vector3 baseLocalScale;
            public float spinAngle;
            public float smoothedDrive;
        }

        private readonly List<Renderer> partRenderers = new List<Renderer>();
        private readonly List<KineticPartInstance> activeKineticParts = new List<KineticPartInstance>();
        private readonly Dictionary<MeshFilter, List<KineticPartInstance>> slotKineticMap = new Dictionary<MeshFilter, List<KineticPartInstance>>();
        private readonly Dictionary<MeshRenderer, Material[]> rendererDefaultMats = new Dictionary<MeshRenderer, Material[]>();
        private readonly Dictionary<MeshRenderer, int[]> rendererBuckets = new Dictionary<MeshRenderer, int[]>();
        private readonly Dictionary<MeshRenderer, Mesh> rendererMeshes = new Dictionary<MeshRenderer, Mesh>();
        private readonly Dictionary<Material, Material> defaultFinishMatCache = new Dictionary<Material, Material>();
        private bool usingDefaultAssetMaterials = true;
        private int activeFinishIndex;

        public IReadOnlyList<KineticPartInstance> ActiveKineticParts => activeKineticParts;

        private MeshFilter pelvisFilter;
        private MeshFilter leftShoulderPadFilter;
        private MeshFilter rightShoulderPadFilter;
        private MeshFilter leftUpperArmFilter;
        private MeshFilter rightUpperArmFilter;
        private MeshFilter headFilter;
        private MeshFilter torsoFilter;
        private MeshFilter leftGloveFilter;
        private MeshFilter rightGloveFilter;
        private MeshFilter leftLegFilter;
        private MeshFilter rightLegFilter;
        private MeshFilter coreFilter;

        private Material primaryMat;
        private Material gunmetalMat;
        private Material emissiveMat;
        private Material trimMat;
        private Color baseEmissiveColor = new Color(1.0f, 0.52f, 0.12f, 1f);

        private ParticleSystem swapSparkPs;
        private bool isBuilt;

        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int MaskMapId = Shader.PropertyToID("_MaskMap");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int PatternEmissionColorId = Shader.PropertyToID("_PatternEmissionColor");
        private static readonly int SpecSmoothnessId = Shader.PropertyToID("_SpecSmoothness");
        private static readonly int MetallicSpecId = Shader.PropertyToID("_MetallicSpec");
        private static readonly int EdgeWearBoostId = Shader.PropertyToID("_EdgeWearBoost");
        private static readonly int UseTriplanarId = Shader.PropertyToID("_UseTriplanar");
        private static readonly int FinishTilingId = Shader.PropertyToID("_FinishTiling");
        private static readonly int RustAmountId = Shader.PropertyToID("_RustAmount");
        private static readonly int OriginalMapId = Shader.PropertyToID("_OriginalMap");
        private static readonly int OriginalColorId = Shader.PropertyToID("_OriginalColor");
        private static readonly int OriginalBlendId = Shader.PropertyToID("_OriginalBlend");
        private static readonly int ShadeTintId = Shader.PropertyToID("_ShadeTint");
        private static readonly int TopTintId = Shader.PropertyToID("_TopTint");
        private static readonly int BottomTintId = Shader.PropertyToID("_BottomTint");
        private static readonly int GradStrengthId = Shader.PropertyToID("_GradStrength");
        private MaterialPropertyBlock flashMpb;

        private void OnDestroy()
        {
            void SafeDestroyMat(Material m)
            {
                if (m == null) return;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            SafeDestroyMat(primaryMat);
            SafeDestroyMat(gunmetalMat);
            SafeDestroyMat(emissiveMat);
            SafeDestroyMat(trimMat);
            foreach (var m in defaultFinishMatCache.Values) SafeDestroyMat(m);
            defaultFinishMatCache.Clear();
            if (LeftGloveTrail != null) SafeDestroyMat(LeftGloveTrail.sharedMaterial);
            if (RightGloveTrail != null) SafeDestroyMat(RightGloveTrail.sharedMaterial);
            if (swapSparkPs != null)
            {
                var r = swapSparkPs.GetComponent<ParticleSystemRenderer>();
                if (r != null) SafeDestroyMat(r.sharedMaterial);
            }
        }

        private void ClearChildrenImmediate()
        {
            partRenderers.Clear();
            activeKineticParts.Clear();
            slotKineticMap.Clear();
            rendererDefaultMats.Clear();
            rendererBuckets.Clear();
            rendererMeshes.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            swapSparkPs = null;
            LeftGloveTrail = null;
            RightGloveTrail = null;
            LeftGloveTip = null;
            RightGloveTip = null;
        }

        private void EnsureMaterials(GameDatabase db)
        {
            if (primaryMat != null) return;
            Shader fallback = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            primaryMat = db != null && db.robotBaseMaterial != null ? new Material(db.robotBaseMaterial) : new Material(fallback);
            gunmetalMat = db != null && db.gunmetalBaseMaterial != null ? new Material(db.gunmetalBaseMaterial) : new Material(primaryMat);
            emissiveMat = db != null && db.emissiveBaseMaterial != null ? new Material(db.emissiveBaseMaterial) : new Material(primaryMat);
            trimMat = db != null && db.trimBaseMaterial != null ? new Material(db.trimBaseMaterial) : new Material(primaryMat);
        }

        public void EnsureSkeleton(GameDatabase db)
        {
            if (isBuilt && PelvisPivot != null) return;
            isBuilt = true;
            EnsureMaterials(db);
            ClearChildrenImmediate();
            BuildSeriASkeleton(db);
        }

        private void BuildSeriASkeleton(GameDatabase db)
        {
            BasePelvisHeight = 0.96f;
            PelvisPivot = CreateNode("Pelvis", transform, new Vector3(0f, BasePelvisHeight, 0f));
            pelvisFilter = AddMeshPart("PelvisMesh", PelvisPivot, db != null ? db.pelvisMesh : null, Vector3.zero, Vector3.one);

            LeftLegPivot = CreateNode("LeftLeg", PelvisPivot, new Vector3(-0.24f, -0.02f, 0f));
            leftLegFilter = AddMeshPart("LeftLegMesh", LeftLegPivot, null, Vector3.zero, Vector3.one);

            RightLegPivot = CreateNode("RightLeg", PelvisPivot, new Vector3(0.24f, -0.02f, 0f));
            rightLegFilter = AddMeshPart("RightLegMesh", RightLegPivot, null, Vector3.zero, new Vector3(-1f, 1f, 1f));

            TorsoPivot = CreateNode("Torso", PelvisPivot, new Vector3(0f, 0.12f, 0f));
            torsoFilter = AddMeshPart("TorsoMesh", TorsoPivot, null, Vector3.zero, Vector3.one);

            CorePivot = CreateNode("Core", TorsoPivot, new Vector3(0f, 0.44f, -0.22f));
            coreFilter = AddMeshPart("CoreMesh", CorePivot, null, Vector3.zero, Vector3.one);

            HeadPivot = CreateNode("Head", TorsoPivot, new Vector3(0f, 0.68f, 0.02f));
            headFilter = AddMeshPart("HeadMesh", HeadPivot, null, Vector3.zero, Vector3.one);
            VisorController = gameObject.GetComponent<VisorFaceController>();

            LeftShoulderPivot = CreateNode("LeftShoulder", TorsoPivot, new Vector3(-0.44f, 0.52f, 0f));
            leftShoulderPadFilter = AddMeshPart("LShoulderPad", LeftShoulderPivot, db != null ? db.shoulderPadMesh : null, Vector3.zero, Vector3.one);
            leftUpperArmFilter = AddMeshPart("LUpperArm", LeftShoulderPivot, db != null ? db.upperArmMesh : null, Vector3.zero, Vector3.one);
            LeftElbowPivot = CreateNode("LeftElbow", LeftShoulderPivot, new Vector3(0f, -0.34f, 0f));
            leftGloveFilter = AddMeshPart("LeftGloveMesh", LeftElbowPivot, null, Vector3.zero, Vector3.one);
            LeftGloveTip = CreateNode("LeftGloveTip", LeftElbowPivot, new Vector3(0f, 0f, 0.52f));
            LeftGloveTrail = CreateGloveTrail(LeftGloveTip);

            RightShoulderPivot = CreateNode("RightShoulder", TorsoPivot, new Vector3(0.44f, 0.52f, 0f));
            rightShoulderPadFilter = AddMeshPart("RShoulderPad", RightShoulderPivot, db != null ? db.shoulderPadMesh : null, Vector3.zero, new Vector3(-1f, 1f, 1f));
            rightUpperArmFilter = AddMeshPart("RUpperArm", RightShoulderPivot, db != null ? db.upperArmMesh : null, Vector3.zero, new Vector3(-1f, 1f, 1f));
            RightElbowPivot = CreateNode("RightElbow", RightShoulderPivot, new Vector3(0f, -0.34f, 0f));
            // Native Right-hand GLB geometry does not mirror on X
            rightGloveFilter = AddMeshPart("RightGloveMesh", RightElbowPivot, null, Vector3.zero, Vector3.one);
            RightGloveTip = CreateNode("RightGloveTip", RightElbowPivot, new Vector3(0f, 0f, 0.52f));
            RightGloveTrail = CreateGloveTrail(RightGloveTip);
        }

        public void ApplyLoadout(
            GameDatabase db,
            string headId,
            string torsoId,
            string leftArmId,
            string rightArmId,
            string legsId,
            string coreId,
            string colorSchemeId,
            int finishIndex = 0,
            string skeletonId = null)
        {
            if (db == null) return;
            EnsureSkeleton(db);

            ApplySkeleton(db.GetSkeleton(skeletonId));
            ApplyPart(db.GetPart(headId), headFilter, Vector3.one);
            ApplyPart(db.GetPart(torsoId), torsoFilter, Vector3.one);
            ApplyPart(db.GetPart(leftArmId), leftGloveFilter, Vector3.one);
            ApplyPart(db.GetPart(rightArmId), rightGloveFilter, Vector3.one);
            ApplyPart(db.GetPart(legsId), leftLegFilter, Vector3.one);
            ApplyPart(db.GetPart(legsId), rightLegFilter, new Vector3(-1f, 1f, 1f));
            ApplyPart(db.GetPart(coreId), coreFilter, Vector3.one);

            var scheme = db.GetColorScheme(colorSchemeId);
            activeFinishIndex = Mathf.Clamp(finishIndex, 0, 9);
            usingDefaultAssetMaterials = (scheme != null && scheme.useAssetDefaultMaterials)
                || string.IsNullOrEmpty(colorSchemeId)
                || colorSchemeId == "color_asset_default";
            ApplyColorScheme(scheme);
            ApplySurfaceFinish(db, activeFinishIndex, scheme);
            RebindAllRendererMaterials();
        }

        public void ApplySkeleton(RobotSkeletonData skel)
        {
            if (skel == null) return;
            if (PelvisPivot == null) BuildSeriASkeleton(null);

            ApplySkeletonMesh(skel.pelvisMesh, pelvisFilter, Vector3.one, skel.pelvisDefaultMaterials, skel.pelvisSubmeshBuckets);
            ApplySkeletonMesh(skel.shoulderMesh, leftShoulderPadFilter, Vector3.one, skel.shoulderDefaultMaterials, skel.shoulderSubmeshBuckets);
            ApplySkeletonMesh(skel.shoulderMesh, rightShoulderPadFilter, new Vector3(-1f, 1f, 1f), skel.shoulderDefaultMaterials, skel.shoulderSubmeshBuckets);
            ApplySkeletonMesh(skel.upperArmMesh, leftUpperArmFilter, Vector3.one, skel.upperArmDefaultMaterials, skel.upperArmSubmeshBuckets);
            ApplySkeletonMesh(skel.upperArmMesh, rightUpperArmFilter, new Vector3(-1f, 1f, 1f), skel.upperArmDefaultMaterials, skel.upperArmSubmeshBuckets);

            BasePelvisHeight = skel.pelvisHeight > 0.1f ? skel.pelvisHeight : 0.96f;
            BaseRigScale = skel.overallScale > 0.1f ? skel.overallScale : 1.0f;

            if (PelvisPivot != null) PelvisPivot.localPosition = new Vector3(0f, BasePelvisHeight, 0f);
            if (LeftLegPivot != null) LeftLegPivot.localPosition = new Vector3(-skel.legSpacing, -0.02f, 0f);
            if (RightLegPivot != null) RightLegPivot.localPosition = new Vector3(skel.legSpacing, -0.02f, 0f);
            if (HeadPivot != null) HeadPivot.localPosition = new Vector3(0f, skel.headHeight, 0.02f);
            if (LeftShoulderPivot != null) LeftShoulderPivot.localPosition = new Vector3(-skel.shoulderWidth, skel.shoulderHeight, 0f);
            if (RightShoulderPivot != null) RightShoulderPivot.localPosition = new Vector3(skel.shoulderWidth, skel.shoulderHeight, 0f);
            if (LeftElbowPivot != null) LeftElbowPivot.localPosition = new Vector3(0f, -skel.upperArmLength, 0f);
            if (RightElbowPivot != null) RightElbowPivot.localPosition = new Vector3(0f, -skel.upperArmLength, 0f);

            transform.localScale = Vector3.one * BaseRigScale;
        }

        private void ApplySkeletonMesh(Mesh mesh, MeshFilter filter, Vector3 mirror, Material[] defaultMats = null, int[] buckets = null)
        {
            if (filter == null || mesh == null) return;
            filter.sharedMesh = mesh;
            filter.transform.localScale = mirror;
            var mr = filter.GetComponent<MeshRenderer>();
            CacheAndBindMaterials(mr, mesh, defaultMats, buckets);
        }

        public void ApplyColorScheme(ColorSchemeData scheme)
        {
            if (scheme == null) return;
            Color shadeNeutral = new Color(0.48f, 0.48f, 0.52f, 1f);
            Color topNeutral = new Color(1.06f, 1.04f, 1.02f, 1f);
            Color botNeutral = new Color(0.74f, 0.74f, 0.78f, 1f);

            if (primaryMat != null)
            {
                primaryMat.SetColor(BaseColorId, scheme.primaryColor);
                primaryMat.SetColor(RimColorId, scheme.visorColor);
                primaryMat.SetColor(ShadeTintId, shadeNeutral);
                primaryMat.SetColor(TopTintId, topNeutral);
                primaryMat.SetColor(BottomTintId, botNeutral);
                primaryMat.SetFloat(GradStrengthId, 0.25f);
                primaryMat.SetFloat(OriginalBlendId, 0f);
            }
            if (gunmetalMat != null)
            {
                gunmetalMat.SetColor(BaseColorId, scheme.secondaryColor);
                gunmetalMat.SetColor(RimColorId, scheme.visorColor * 0.55f);
                gunmetalMat.SetColor(ShadeTintId, shadeNeutral);
                gunmetalMat.SetColor(TopTintId, topNeutral);
                gunmetalMat.SetColor(BottomTintId, botNeutral);
                gunmetalMat.SetFloat(GradStrengthId, 0.25f);
                gunmetalMat.SetFloat(UseTriplanarId, 1f);
                gunmetalMat.SetFloat(FinishTilingId, 2.4f);
                gunmetalMat.SetFloat(RustAmountId, 0.10f);
                gunmetalMat.SetFloat(OriginalBlendId, 0f);
            }
            baseEmissiveColor = scheme.visorColor;
            if (emissiveMat != null)
            {
                emissiveMat.SetColor(BaseColorId, scheme.accentColor);
                emissiveMat.SetColor(RimColorId, Color.white);
                emissiveMat.SetColor(EmissionColorId, baseEmissiveColor * 1.65f);
                emissiveMat.SetFloat(OriginalBlendId, 0f);
            }
            if (trimMat != null)
            {
                trimMat.SetColor(BaseColorId, Color.Lerp(scheme.accentColor, Color.white, 0.22f));
                trimMat.SetColor(RimColorId, scheme.visorColor);
                trimMat.SetColor(ShadeTintId, shadeNeutral);
                trimMat.SetColor(TopTintId, topNeutral);
                trimMat.SetColor(BottomTintId, botNeutral);
                trimMat.SetFloat(GradStrengthId, 0.22f);
                trimMat.SetFloat(MetallicSpecId, 1.35f);
                trimMat.SetFloat(SpecSmoothnessId, 0.78f);
                trimMat.SetFloat(UseTriplanarId, 1f);
                trimMat.SetFloat(FinishTilingId, 2.6f);
                trimMat.SetFloat(RustAmountId, 0.08f);
                trimMat.SetFloat(OriginalBlendId, 0f);
            }

            UpdateTrailColor(LeftGloveTrail, scheme.accentColor);
            UpdateTrailColor(RightGloveTrail, scheme.accentColor);
        }

        public void SetVisorExpressionColor(Color exprColor, float intensity = 1.85f)
        {
            if (emissiveMat != null)
            {
                emissiveMat.SetColor(BaseColorId, exprColor);
                emissiveMat.SetColor(EmissionColorId, exprColor * intensity);
            }
            if (usingDefaultAssetMaterials)
            {
                if (flashMpb == null) flashMpb = new MaterialPropertyBlock();
                flashMpb.SetColor(EmissionColorId, exprColor * intensity);
                for (int i = 0; i < partRenderers.Count; i++)
                {
                    var mr = partRenderers[i] as MeshRenderer;
                    if (mr == null || !rendererBuckets.TryGetValue(mr, out var buckets)) continue;
                    for (int s = 0; s < buckets.Length && s < mr.sharedMaterials.Length; s++)
                    {
                        if (buckets[s] == 2) mr.SetPropertyBlock(flashMpb, s);
                    }
                }
            }
        }

        public void RestoreBaseVisorColor()
        {
            if (emissiveMat != null)
            {
                emissiveMat.SetColor(BaseColorId, baseEmissiveColor);
                emissiveMat.SetColor(EmissionColorId, baseEmissiveColor * 1.65f);
            }
            if (usingDefaultAssetMaterials)
            {
                for (int i = 0; i < partRenderers.Count; i++)
                {
                    var mr = partRenderers[i] as MeshRenderer;
                    if (mr == null || !rendererBuckets.TryGetValue(mr, out var buckets)) continue;
                    for (int s = 0; s < buckets.Length && s < mr.sharedMaterials.Length; s++)
                    {
                        if (buckets[s] == 2) mr.SetPropertyBlock(null, s);
                    }
                }
            }
        }

        public void ApplySurfaceFinish(GameDatabase db, int finishIndex, ColorSchemeData scheme)
        {
            if (db == null || primaryMat == null) return;
            activeFinishIndex = Mathf.Clamp(finishIndex, 0, 9);
            ConfigureFinishProperties(primaryMat, db, activeFinishIndex, scheme, false);

            foreach (var overlayMat in defaultFinishMatCache.Values)
            {
                if (overlayMat == null) continue;
                ConfigureFinishProperties(overlayMat, db, activeFinishIndex, scheme, true);
            }
        }

        private void ConfigureFinishProperties(Material target, GameDatabase db, int finishIndex, ColorSchemeData scheme, bool isDefaultOverlay)
        {
            if (target == null || db == null) return;
            var tex = db.GetFinishTexture(finishIndex);
            var norm = db.GetFinishNormalMap(finishIndex);
            var mask = db.GetFinishMaskMap(finishIndex);
            if (tex != null) target.SetTexture(BaseMapId, tex);
            if (norm != null) target.SetTexture(BumpMapId, norm);
            if (mask != null) target.SetTexture(MaskMapId, mask);

            Color glow = scheme != null ? scheme.visorColor : new Color(1.0f, 0.55f, 0.14f);
            target.SetFloat(UseTriplanarId, 1f);
            target.SetColor(EmissionColorId, Color.black);
            target.SetColor(PatternEmissionColorId, Color.black);
            target.SetFloat(EdgeWearBoostId, 0.45f);
            target.SetFloat(RustAmountId, 0.08f);
            target.SetColor(ShadeTintId, new Color(0.48f, 0.48f, 0.52f, 1f));
            target.SetColor(TopTintId, new Color(1.06f, 1.04f, 1.02f, 1f));
            target.SetColor(BottomTintId, new Color(0.74f, 0.74f, 0.78f, 1f));
            target.SetFloat(GradStrengthId, 0.25f);

            if (isDefaultOverlay)
            {
                target.SetColor(BaseColorId, Color.white);
                target.SetFloat(OriginalBlendId, 1f);
            }
            else
            {
                target.SetFloat(OriginalBlendId, 0f);
            }

            switch ((SurfaceFinish)finishIndex)
            {
                case SurfaceFinish.BrushedChrome:
                    target.SetFloat(FinishTilingId, 2.4f);
                    target.SetFloat(RustAmountId, 0.04f);
                    target.SetFloat(MetallicSpecId, 1.95f);
                    target.SetFloat(SpecSmoothnessId, 0.76f);
                    target.SetFloat(EdgeWearBoostId, 0.58f);
                    break;
                case SurfaceFinish.CarbonFiber:
                    target.SetFloat(FinishTilingId, 3.2f);
                    target.SetFloat(RustAmountId, 0.04f);
                    target.SetFloat(MetallicSpecId, 1.25f);
                    target.SetFloat(SpecSmoothnessId, 0.87f);
                    break;
                case SurfaceFinish.HazardIndustrial:
                    target.SetFloat(FinishTilingId, 2.2f);
                    target.SetFloat(RustAmountId, 0.10f);
                    target.SetFloat(MetallicSpecId, 0.75f);
                    target.SetFloat(SpecSmoothnessId, 0.86f);
                    target.SetFloat(EdgeWearBoostId, 0.50f);
                    break;
                case SurfaceFinish.NeonCircuit:
                    target.SetFloat(FinishTilingId, 2.4f);
                    target.SetFloat(RustAmountId, 0.05f);
                    target.SetFloat(MetallicSpecId, 1.15f);
                    target.SetFloat(SpecSmoothnessId, 0.84f);
                    target.SetColor(PatternEmissionColorId, glow * 1.85f);
                    break;
                case SurfaceFinish.BattleScarred:
                    target.SetFloat(FinishTilingId, 2.2f);
                    target.SetFloat(RustAmountId, 0.34f);
                    target.SetFloat(MetallicSpecId, 1.40f);
                    target.SetFloat(SpecSmoothnessId, 0.82f);
                    target.SetFloat(EdgeWearBoostId, 0.78f);
                    break;
                case SurfaceFinish.HexStealth:
                    target.SetFloat(FinishTilingId, 3.0f);
                    target.SetFloat(RustAmountId, 0.06f);
                    target.SetFloat(MetallicSpecId, 1.35f);
                    target.SetFloat(SpecSmoothnessId, 0.84f);
                    break;
                case SurfaceFinish.DamascusShogun:
                    target.SetFloat(FinishTilingId, 2.4f);
                    target.SetFloat(RustAmountId, 0.05f);
                    target.SetFloat(MetallicSpecId, 1.65f);
                    target.SetFloat(SpecSmoothnessId, 0.80f);
                    target.SetFloat(EdgeWearBoostId, 0.45f);
                    break;
                case SurfaceFinish.MagmaCracked:
                    target.SetFloat(FinishTilingId, 2.2f);
                    target.SetFloat(RustAmountId, 0.12f);
                    target.SetFloat(MetallicSpecId, 0.80f);
                    target.SetFloat(SpecSmoothnessId, 0.86f);
                    target.SetColor(PatternEmissionColorId, new Color(1.0f, 0.34f, 0.05f) * 2.5f);
                    break;
                case SurfaceFinish.ChampCarbonGold:
                    target.SetFloat(FinishTilingId, 3.0f);
                    target.SetFloat(RustAmountId, 0.04f);
                    target.SetFloat(MetallicSpecId, 1.80f);
                    target.SetFloat(SpecSmoothnessId, 0.78f);
                    target.SetFloat(EdgeWearBoostId, 0.55f);
                    target.SetColor(PatternEmissionColorId, new Color(1.0f, 0.80f, 0.22f) * 1.35f);
                    break;
                default: // PaintedMatte
                    target.SetFloat(FinishTilingId, 2.0f);
                    target.SetFloat(RustAmountId, 0.06f);
                    target.SetFloat(MetallicSpecId, 0.85f);
                    target.SetFloat(SpecSmoothnessId, 0.86f);
                    break;
            }
        }

        private Material GetOrCreateDefaultFinishMaterial(Material defMat)
        {
            if (defMat == null || primaryMat == null) return defMat;
            if (!defaultFinishMatCache.TryGetValue(defMat, out var overlayMat) || overlayMat == null)
            {
                overlayMat = new Material(primaryMat);
                overlayMat.name = defMat.name + "_FinishOverlay";
                overlayMat.SetColor(BaseColorId, Color.white);
                overlayMat.SetFloat(OriginalBlendId, 1f);
                Texture origTex = defMat.HasProperty(BaseMapId) ? defMat.GetTexture(BaseMapId) : null;
                overlayMat.SetTexture(OriginalMapId, origTex != null ? origTex : Texture2D.whiteTexture);
                Color origCol = defMat.HasProperty(BaseColorId) ? defMat.GetColor(BaseColorId) : Color.white;
                overlayMat.SetColor(OriginalColorId, origCol);
                defaultFinishMatCache[defMat] = overlayMat;
            }
            return overlayMat;
        }

        public void PlaySwapSparks(PartSlot? slot = null)
        {
            if (!Application.isPlaying) return;
            if (swapSparkPs == null)
            {
                var go = new GameObject("SwapSparks");
                go.transform.SetParent(transform, false);
                swapSparkPs = go.AddComponent<ParticleSystem>();
                var main = swapSparkPs.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.35f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                main.startColor = new Color(1.0f, 0.58f, 0.14f);
                main.gravityModifier = 0.8f;
                var em = swapSparkPs.emission;
                em.rateOverTime = 0;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
                var sh = swapSparkPs.shape;
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 0.22f;
                var rend = go.GetComponent<ParticleSystemRenderer>();
                rend.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
            }

            Transform target = TorsoPivot;
            if (slot.HasValue)
            {
                switch (slot.Value)
                {
                    case PartSlot.Head: target = HeadPivot; break;
                    case PartSlot.Torso: target = TorsoPivot; break;
                    case PartSlot.LeftArm: target = LeftElbowPivot; break;
                    case PartSlot.RightArm: target = RightElbowPivot; break;
                    case PartSlot.Legs: target = PelvisPivot; break;
                    case PartSlot.Core: target = CorePivot; break;
                }
            }
            if (target != null) swapSparkPs.transform.position = target.position;
            swapSparkPs.Play();
        }

        public void SetHitFlash(float amount)
        {
            if (flashMpb == null) flashMpb = new MaterialPropertyBlock();
            for (int i = 0; i < partRenderers.Count; i++)
            {
                var r = partRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(flashMpb);
                flashMpb.SetFloat(HitFlashId, amount);
                if (usingDefaultAssetMaterials && activeFinishIndex == 0)
                {
                    if (amount > 0.01f)
                        flashMpb.SetColor(EmissionColorId, new Color(1.0f, 0.90f, 0.72f) * (amount * 1.15f));
                    else
                        r.SetPropertyBlock(null);
                    if (amount <= 0.01f) continue;
                }
                r.SetPropertyBlock(flashMpb);
            }
        }

        public void SetTrailsEmitting(bool left, bool right)
        {
            if (LeftGloveTrail != null) LeftGloveTrail.emitting = left;
            if (RightGloveTrail != null) RightGloveTrail.emitting = right;
        }

        private void ClearKineticPartsForFilter(MeshFilter filter)
        {
            if (filter == null) return;
            if (!slotKineticMap.TryGetValue(filter, out var list) || list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var inst = list[i];
                if (inst == null) continue;
                activeKineticParts.Remove(inst);
                if (inst.renderer != null)
                {
                    partRenderers.Remove(inst.renderer);
                    rendererMeshes.Remove(inst.renderer);
                    rendererDefaultMats.Remove(inst.renderer);
                    rendererBuckets.Remove(inst.renderer);
                }
                if (inst.transform != null)
                {
                    var go = inst.transform.gameObject;
                    go.SetActive(false);
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
            list.Clear();
        }

        private void ApplyPart(RobotPartData part, MeshFilter filter, Vector3 mirror)
        {
            if (filter == null || part == null) return;
            ClearKineticPartsForFilter(filter);
            if (part.mesh != null)
            {
                filter.sharedMesh = part.mesh;
                var mr = filter.GetComponent<MeshRenderer>();
                CacheAndBindMaterials(mr, part.mesh, part.defaultMaterials, part.submeshBuckets);
            }
            Vector3 s = part.meshScale == Vector3.zero ? Vector3.one : part.meshScale;
            filter.transform.localScale = Vector3.Scale(s, mirror);

            if (part.kineticParts != null && part.kineticParts.Length > 0)
            {
                if (!slotKineticMap.TryGetValue(filter, out var slotList))
                {
                    slotList = new List<KineticPartInstance>();
                    slotKineticMap[filter] = slotList;
                }
                bool isMirrored = mirror.x < 0f;
                for (int i = 0; i < part.kineticParts.Length; i++)
                {
                    var spec = part.kineticParts[i];
                    if (spec == null || spec.mesh == null) continue;

                    var kGo = new GameObject($"Kin_{spec.id}");
                    kGo.transform.SetParent(filter.transform, false);
                    kGo.transform.localPosition = spec.localPosition;
                    kGo.transform.localRotation = Quaternion.identity;
                    kGo.transform.localScale = Vector3.one;

                    var kmf = kGo.AddComponent<MeshFilter>();
                    kmf.sharedMesh = spec.mesh;
                    var kmr = kGo.AddComponent<MeshRenderer>();
                    kmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    kmr.receiveShadows = true;
                    partRenderers.Add(kmr);
                    CacheAndBindMaterials(kmr, spec.mesh, spec.defaultMaterials, spec.submeshBuckets);

                    var inst = new KineticPartInstance
                    {
                        transform = kGo.transform,
                        renderer = kmr,
                        spec = spec,
                        slot = part.slot,
                        isMirrored = isMirrored,
                        baseLocalPos = spec.localPosition,
                        baseLocalRot = Quaternion.identity,
                        baseLocalScale = Vector3.one,
                        spinAngle = (spec.phaseOffset * 57.29578f) % 360f,
                        smoothedDrive = 0f
                    };
                    activeKineticParts.Add(inst);
                    slotList.Add(inst);
                }
            }
        }

        private void CacheAndBindMaterials(MeshRenderer mr, Mesh mesh, Material[] defaultMats, int[] buckets)
        {
            if (mr == null) return;
            rendererMeshes[mr] = mesh;
            if (defaultMats != null && defaultMats.Length > 0) rendererDefaultMats[mr] = defaultMats;
            if (buckets != null && buckets.Length > 0) rendererBuckets[mr] = buckets;
            BindSubmeshMaterials(mr, mesh);
        }

        private void RebindAllRendererMaterials()
        {
            for (int i = 0; i < partRenderers.Count; i++)
            {
                var mr = partRenderers[i] as MeshRenderer;
                if (mr == null) continue;
                rendererMeshes.TryGetValue(mr, out var mesh);
                BindSubmeshMaterials(mr, mesh);
            }
        }

        private void BindSubmeshMaterials(MeshRenderer mr, Mesh mesh)
        {
            if (mr == null) return;
            int subCount = mesh != null ? Mathf.Max(1, mesh.subMeshCount) : 4;
            rendererBuckets.TryGetValue(mr, out var buckets);

            if (usingDefaultAssetMaterials &&
                rendererDefaultMats.TryGetValue(mr, out var defMats) &&
                defMats != null && defMats.Length > 0)
            {
                if (activeFinishIndex == 0 && defMats.Length == subCount)
                {
                    mr.sharedMaterials = defMats;
                    return;
                }
                var sized = new Material[subCount];
                for (int i = 0; i < subCount; i++)
                {
                    Material dm = i < defMats.Length ? defMats[i] : defMats[0];
                    if (activeFinishIndex > 0)
                    {
                        int bIdx = (buckets != null && i < buckets.Length) ? Mathf.Clamp(buckets[i], 0, 3) : (i % 4);
                        if (bIdx == 0 || bIdx == 3)
                            dm = GetOrCreateDefaultFinishMaterial(dm);
                    }
                    sized[i] = dm != null ? dm : primaryMat;
                }
                mr.sharedMaterials = sized;
                return;
            }

            Material[] palette = { primaryMat, gunmetalMat, emissiveMat, trimMat };
            var mats = new Material[subCount];
            for (int i = 0; i < subCount; i++)
            {
                int bIdx = (buckets != null && i < buckets.Length) ? Mathf.Clamp(buckets[i], 0, 3) : (i % 4);
                mats[i] = palette[bIdx];
            }
            mr.sharedMaterials = mats;
        }

        private Transform CreateNode(string nodeName, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(nodeName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            return go.transform;
        }

        private MeshFilter AddMeshPart(string partName, Transform parent, Mesh mesh, Vector3 localPos, Vector3 localScale)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            if (mesh != null) mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            BindSubmeshMaterials(mr, mesh);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            partRenderers.Add(mr);
            return mf;
        }

        private TrailRenderer CreateGloveTrail(Transform parent)
        {
            var go = new GameObject("GloveTrail");
            go.transform.SetParent(parent, false);
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = 0.22f;
            tr.endWidth = 0.02f;
            tr.emitting = false;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            tr.sharedMaterial = new Material(shader);
            return tr;
        }

        private void UpdateTrailColor(TrailRenderer tr, Color c)
        {
            if (tr == null) return;
            tr.startColor = new Color(c.r, c.g, c.b, 0.85f);
            tr.endColor = new Color(c.r, c.g, c.b, 0f);
            if (tr.sharedMaterial != null) tr.sharedMaterial.color = c;
        }
    }
}

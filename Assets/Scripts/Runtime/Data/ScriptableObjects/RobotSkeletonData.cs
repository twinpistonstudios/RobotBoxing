using UnityEngine;

namespace IronKnuckle.Data
{
    [CreateAssetMenu(menuName = "IronKnuckle/Robot Skeleton Data", fileName = "Skeleton_")]
    public class RobotSkeletonData : ScriptableObject
    {
        public string id;
        public string displayName;
        public string archetype;
        [TextArea] public string description;
        public PartRarity rarity;
        public RobotBrand brand;
        public RobotSeries series = RobotSeries.SeriA;
        public bool isBlackMarket;
        public int requiredPilotLevel = 1;
        public int requiredWins = 0;
        public string contrabandPerk = "";
        public string contrabandDrawback = "";

        [Header("Endoskeleton Frame Meshes")]
        public Mesh pelvisMesh;
        public Mesh shoulderMesh;
        public Mesh upperArmMesh;
        public Sprite icon;
        public Material[] pelvisDefaultMaterials;
        public int[] pelvisSubmeshBuckets;
        public Material[] shoulderDefaultMaterials;
        public int[] shoulderSubmeshBuckets;
        public Material[] upperArmDefaultMaterials;
        public int[] upperArmSubmeshBuckets;

        [Header("Skeletal Rig Proportions (Canonical Seri A)")]
        public float pelvisHeight = 0.96f;
        public float shoulderWidth = 0.44f;
        public float shoulderHeight = 0.52f;
        public float upperArmLength = 0.34f;
        public float legSpacing = 0.24f;
        public float headHeight = 0.68f;
        public float overallScale = 1.0f;

        [Header("Frame Stats & Economy")]
        public RobotStats baseStats;
        public int buyCostScrap = 200;
        public int upgradeBaseScrap = 90;
        public int upgradeBaseShards = 6;

        public int GetUpgradeScrapCost(int currentLevel)
        {
            return Mathf.RoundToInt(upgradeBaseScrap * Mathf.Pow(1.68f, Mathf.Max(0, currentLevel - 1)));
        }

        public int GetUpgradeShardsCost(int currentLevel)
        {
            return Mathf.RoundToInt(upgradeBaseShards * Mathf.Pow(1.55f, Mathf.Max(0, currentLevel - 1)));
        }
    }
}

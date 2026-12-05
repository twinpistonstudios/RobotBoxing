using UnityEngine;

namespace IronKnuckle.Data
{
    [System.Serializable]
    public class KineticPartSpec
    {
        public string id;
        public Mesh mesh;
        public Material[] defaultMaterials;
        public int[] submeshBuckets;
        public Vector3 localPosition;
        public KineticMotionType motionType;
        public Vector3 localAxis = Vector3.forward;
        public float idleSpeed = 45f;
        public float idleAmplitude = 1f;
        public float combatAmplitude = 180f;
        public float phaseOffset;
        public KineticReactTrigger reactTrigger;
        public bool clampPositive;
    }

    [CreateAssetMenu(menuName = "IronKnuckle/Robot Part Data", fileName = "Part_")]
    public class RobotPartData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public PartSlot slot;
        public PartRarity rarity;
        public RobotBrand brand;
        public RobotSeries series = RobotSeries.SeriA;
        public bool isBlackMarket;
        public int requiredPilotLevel = 1;
        public int requiredWins = 0;
        public string contrabandPerk = "";
        public string contrabandDrawback = "";
        public Mesh mesh;
        public Sprite icon;
        public RobotStats baseStats;
        public int buyCostScrap = 100;
        public int upgradeBaseScrap = 80;
        public int upgradeBaseShards = 5;
        public Vector3 meshScale = Vector3.one;
        public Material[] defaultMaterials;
        public int[] submeshBuckets;
        public KineticPartSpec[] kineticParts;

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

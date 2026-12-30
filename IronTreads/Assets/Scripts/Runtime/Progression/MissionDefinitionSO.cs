using UnityEngine;

namespace IronTreads.Runtime.Progression
{
    /// <summary>
    /// ScriptableObject describing one tactical skirmish mission, its target scene, enemy count, and War Bond payout.
    /// </summary>
    [CreateAssetMenu(fileName = "MissionDefinition", menuName = "Iron Treads/Progression/Mission Definition")]
    public sealed class MissionDefinitionSO : ScriptableObject
    {
        public int missionIndex;
        public string missionTitle = "Mission 01: Outpost Crossroads";
        public string sceneName = "Mission01_Outpost";
        [TextArea(2, 4)]
        public string briefing = "Eliminate enemy recon armor patrolling the wooden depot and sandbag trenches.";
        public string difficultyLabel = "STANDARD";
        public int enemyCount = 3;
        public int baseRewardBonds = 350;
        public int bondsPerKill = 45;
    }
}

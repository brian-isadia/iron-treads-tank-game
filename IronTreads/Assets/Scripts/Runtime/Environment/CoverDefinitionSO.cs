using IronTreads.Core.Destructibles;
using UnityEngine;

namespace IronTreads.Runtime.Environment
{
    /// <summary>
    /// ScriptableObject defining destructible cover durability and appearance (Wooden Crate, Sandbags, Brick Wall).
    /// </summary>
    [CreateAssetMenu(fileName = "CoverDefinition", menuName = "Iron Treads/Environment/Cover Definition")]
    public sealed class CoverDefinitionSO : ScriptableObject
    {
        public string coverName = "Brick Wall";
        public CoverMaterialKind materialKind = CoverMaterialKind.BrickWall;
        public float maxHealth = 280f;
        public float apDamageMultiplier = 0.85f;
        public float heDamageMultiplier = 2.2f;
        public Color debrisTint = new Color(0.62f, 0.34f, 0.25f, 1f);
    }
}

using UnityEngine;

namespace CyberCrickets.Battle
{
    [CreateAssetMenu(fileName = "UnitDefinition", menuName = "Cyber Crickets/Unit Definition")]
    public sealed class UnitDefinition : ScriptableObject
    {
        public UnitParameters parameters = new UnitParameters();
        public Sprite sprite;
        public UnitParameters CreateRuntimeParameters() { parameters.Validate(); return parameters.Copy(); }
    }
}

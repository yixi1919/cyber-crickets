using System;
using UnityEngine;

namespace CyberCrickets.Battle
{
    [CreateAssetMenu(fileName = "UnitCatalog", menuName = "Cyber Crickets/Unit Catalog")]
    public sealed class UnitCatalog : ScriptableObject
    {
        public UnitDefinition[] units = Array.Empty<UnitDefinition>();
        public UnitDefinition Get(string unitId)
        {
            foreach (var unit in units)
                if (unit != null && unit.parameters.unitId == unitId) return unit;
            throw new ArgumentException("Unknown unit ID: " + unitId);
        }
    }
}

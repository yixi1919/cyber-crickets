using System;
using System.Collections.Generic;

namespace CyberCrickets.Battle
{
    public readonly struct UnitSpawn
    {
        public readonly UnitParameters Definition;
        public readonly int Side, Lane;
        public readonly float X;
        public readonly float? InitialHp;
        public UnitSpawn(UnitParameters definition, int side, int lane, float x, float? initialHp = null)
        { Definition = definition; Side = side; Lane = lane; X = x; InitialHp = initialHp; }
    }

    public static class FormationService
    {
        public const int LaneCount = 6;
        public const float LaneSpacing = 1.2f;
        public static List<UnitSpawn> Build(IReadOnlyList<UnitParameters> sequence, int side)
        {
            if (side != 0 && side != 1) throw new ArgumentOutOfRangeException(nameof(side));
            var result = new List<UnitSpawn>(sequence.Count);
            var lastX = new float[LaneCount, 2];
            var lastRadius = new float[LaneCount, 2];
            var occupied = new bool[LaneCount, 2];
            var direction = side == 0 ? 1 : -1;
            for (var i = 0; i < sequence.Count; i++)
            {
                var definition = sequence[i]; definition.Validate();
                var lane = i % LaneCount;
                var layer = (int)definition.layer;
                var x = side == 0 ? -6f : 6f;
                if (occupied[lane, layer])
                    x = lastX[lane, layer] - direction * (lastRadius[lane, layer] + definition.radius + 0.12f);
                result.Add(new UnitSpawn(definition, side, lane, x));
                lastX[lane, layer] = x; lastRadius[lane, layer] = definition.radius; occupied[lane, layer] = true;
            }
            return result;
        }
    }
}

using System;
using System.Globalization;

namespace CyberCrickets.Battle
{
    public enum MovementLayer { Ground, Air }
    public enum ArmorKind { Light, Heavy }
    public enum TargetMask { None, Ground, Air, Both }
    public enum AttackDelivery { Melee, Projectile, Special }
    public enum SkillId { None, SelfDestruct, Flame, Mortar, Chain, Slow, Heal, Rally, Corrosion, Bombing, Pierce, Reflect, Execute }

    [Serializable]
    public sealed class SkillParameter
    {
        public string field;
        public float value;
    }

    [Serializable]
    public sealed class UnitParameters
    {
        public string unitId;
        public string displayName;
        public MovementLayer layer;
        public ArmorKind armorKind;
        public TargetMask targets;
        public AttackDelivery delivery;
        public SkillId skill;
        public float hp, armor, damage, period, range, speed, radius;
        public float critChance, critMultiplier, bonusLight, bonusHeavy, penetration;
        public float aoeRadius, estimatedHits, hps, functionScore;
        public SkillParameter[] skillParameters = Array.Empty<SkillParameter>();

        public float GetSkillValue(string field, float fallback)
        {
            foreach (var parameter in skillParameters)
                if (parameter.field == field) return parameter.value;
            return fallback;
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(unitId) || string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("Unit ID and name are required.");
            if (!Enum.IsDefined(typeof(MovementLayer), layer) || !Enum.IsDefined(typeof(ArmorKind), armorKind) ||
                !Enum.IsDefined(typeof(TargetMask), targets) || !Enum.IsDefined(typeof(AttackDelivery), delivery) ||
                !Enum.IsDefined(typeof(SkillId), skill)) throw new ArgumentException(unitId + ": invalid enum.");
            var numbers = new[] { hp, armor, damage, period, range, speed, radius, critChance,
                critMultiplier, bonusLight, bonusHeavy, penetration, aoeRadius, estimatedHits, hps, functionScore };
            foreach (var number in numbers)
                if (float.IsNaN(number) || float.IsInfinity(number) || number < 0)
                    throw new ArgumentException(unitId + ": numbers must be finite and nonnegative.");
            if (hp <= 0 || period <= 0 || radius < 0.18f || radius > 0.32f ||
                critChance > 1 || critMultiplier < 1 || estimatedHits < 1)
                throw new ArgumentException(unitId + ": invalid HP, period, radius, critical or hit estimate.");
            if (skillParameters == null) throw new ArgumentException(unitId + ": missing skill parameters.");
            var fields = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var parameter in skillParameters)
                if (parameter == null || string.IsNullOrWhiteSpace(parameter.field) || !fields.Add(parameter.field) ||
                    float.IsNaN(parameter.value) || float.IsInfinity(parameter.value) || parameter.value < 0)
                    throw new ArgumentException(unitId + ": invalid or duplicate skill parameter.");
        }

        public UnitParameters Copy()
        {
            var copy = (UnitParameters)MemberwiseClone();
            copy.skillParameters = new SkillParameter[skillParameters.Length];
            for (var i = 0; i < skillParameters.Length; i++)
                copy.skillParameters[i] = new SkillParameter { field = skillParameters[i].field, value = skillParameters[i].value };
            return copy;
        }

        public int EstimatedPower()
        {
            var hit = damage == 0 ? 0 : Math.Max(1, (damage + (bonusLight + bonusHeavy) * 0.5) *
                (1 + critChance * (critMultiplier - 1)) - Math.Max(0, 2 - penetration));
            var ehp = hp * 12 / Math.Max(1, 12 - armor);
            if (skill == SkillId.SelfDestruct)
                return (int)Math.Round((0.2 * ehp + 0.6 * hit * estimatedHits) * 0.95, MidpointRounding.AwayFromZero);
            var eligibility = targets == TargetMask.Ground ? 0.95 : targets == TargetMask.Air ? 0.75 : 1;
            return (int)Math.Round((0.2 * ehp + 3 * hit / period * estimatedHits *
                (1 + Math.Min(range, 6) * 0.06) + 2 * hps + functionScore) *
                (layer == MovementLayer.Air ? 1.15 : 1) * eligibility, MidpointRounding.AwayFromZero);
        }

        internal string Canonical()
        {
            var culture = CultureInfo.InvariantCulture;
            var text = new System.Text.StringBuilder(unitId).Append('|').Append(displayName).Append('|')
                .Append((int)layer).Append('|').Append((int)armorKind).Append('|').Append((int)targets)
                .Append('|').Append((int)delivery).Append('|').Append((int)skill);
            foreach (var value in new[] { hp, armor, damage, period, range, speed, radius, critChance,
                critMultiplier, bonusLight, bonusHeavy, penetration, aoeRadius, estimatedHits, hps, functionScore })
                text.Append('|').Append(value.ToString("R", culture));
            var parameters = (SkillParameter[])skillParameters.Clone();
            Array.Sort(parameters, (a, b) => string.CompareOrdinal(a.field, b.field));
            foreach (var parameter in parameters) text.Append('|').Append(parameter.field).Append('=')
                .Append(parameter.value.ToString("R", culture));
            return text.ToString();
        }
    }
}

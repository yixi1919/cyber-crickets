using System;
using System.Collections.Generic;

namespace CyberCrickets.Battle
{
    public sealed partial class BattleSim
    {
        private float[] healingRequests, pendingSlow, pendingArmor;
        private int[] healSources, pendingSlowUntil, pendingArmorUntil, chainMarks;
        private int chainEpoch;
        private List<int> query;
        private readonly int[] piercingTargets = new int[3];
        private readonly float[] piercingDistances = new float[3];
        private void InitializeSkills()
        {
            var n = entities.Length; healingRequests = new float[n]; pendingSlow = new float[n]; pendingArmor = new float[n];
            healSources = new int[n]; pendingSlowUntil = new int[n]; pendingArmorUntil = new int[n]; chainMarks = new int[n];
            query = new List<int>(n);
        }
        private static float CenterDistanceSquared(Entity a, Entity b)
        { var dx = a.X - b.X; var dy = a.Y - b.Y; return dx * dx + dy * dy; }
        private List<int> Query(float x, float y, float radius)
        {
            query.Clear(); var first = Bucket(x - radius); var last = Bucket(x + radius);
            for (var lane = 0; lane < 6; lane++)
            {
                if (Math.Abs(lane * FormationService.LaneSpacing - y) > radius + FormationService.LaneSpacing / 2 + Epsilon) continue;
                for (var layer = 0; layer < 2; layer++)
                    for (var bucket = first; bucket <= last; bucket++)
                        if (buckets[lane * 2 + layer].TryGetValue(bucket, out var candidates))
                            foreach (var id in candidates) query.Add(id);
            }
            return query;
        }
        private void BeginSkillStep()
        {
            Array.Clear(healingRequests, 0, healingRequests.Length); Array.Clear(pendingArmor, 0, pendingArmor.Length);
            Array.Clear(pendingSlowUntil, 0, pendingSlowUntil.Length); Array.Clear(pendingArmorUntil, 0, pendingArmorUntil.Length);
            foreach (var e in entities)
            {
                pendingSlow[e.Id] = 1; healSources[e.Id] = -1; e.AttackRate = 1;
                if (e.SlowUntil <= Tick && e.SlowFactor < 1) { e.SlowFactor = 1; Log("SlowEnd", e.Id, e.Id); }
                if (e.ArmorUntil <= Tick && e.ArmorReduction > 0) { e.ArmorReduction = 0; Log("ArmorEnd", e.Id, e.Id); }
            }
            foreach (var e in entities)
            {
                if (!e.Alive || e.Definition.skill != SkillId.Rally) continue;
                var radius = e.Definition.GetSkillValue("auraRadius", 2.5f); var multiplier = e.Definition.GetSkillValue("attackRateMultiplier", 1.15f);
                foreach (var id in Query(e.X, e.Y, radius))
                {
                    var friend = entities[id];
                    if (friend.Alive && friend.Side == e.Side && friend.Id != e.Id && CenterDistanceSquared(e, friend) <= radius * radius + Epsilon)
                        friend.AttackRate = Math.Max(friend.AttackRate, multiplier);
                }
            }
        }
        private bool LegalHeal(Entity doctor, Entity friend)
        { return doctor.Alive && friend.Alive && doctor.Side == friend.Side && doctor.Id != friend.Id && friend.Hp < friend.Definition.hp && EdgeDistance(doctor, friend) <= doctor.Definition.range + Epsilon; }
        private int FindHeal(Entity doctor)
        {
            var best = -1; var hp = float.MaxValue; var distance = float.MaxValue;
            foreach (var id in Query(doctor.X, doctor.Y, doctor.Definition.range + doctor.Definition.radius + 0.32f))
            {
                var friend = entities[id]; if (!LegalHeal(doctor, friend)) continue;
                var ratio = friend.Hp / friend.Definition.hp; var d = EdgeDistance(doctor, friend);
                if (ratio < hp || (ratio == hp && (d < distance || (d == distance && id < best))))
                { best = id; hp = ratio; distance = d; }
            }
            return best;
        }
        private void RequestHeal(Entity doctor, Entity friend)
        { healingRequests[friend.Id] += doctor.Definition.hps * doctor.Definition.GetSkillValue("healPeriod", 1); if (healSources[friend.Id] < 0) healSources[friend.Id] = doctor.Id; }
        private void HitStatus(Entity source, Entity target)
        {
            if (source.Definition.skill == SkillId.Slow)
            {
                pendingSlow[target.Id] = Math.Min(pendingSlow[target.Id], source.Definition.GetSkillValue("slowFactor", 0.6f));
                pendingSlowUntil[target.Id] = Math.Max(pendingSlowUntil[target.Id], Tick + 1 + SecondsToTicks(source.Definition.GetSkillValue("slowDuration", 2)));
            }
            if (source.Definition.skill == SkillId.Corrosion)
            {
                pendingArmor[target.Id] = Math.Max(pendingArmor[target.Id], source.Definition.GetSkillValue("armorReduction", 2));
                pendingArmorUntil[target.Id] = Math.Max(pendingArmorUntil[target.Id], Tick + 1 + SecondsToTicks(source.Definition.GetSkillValue("armorReductionDuration", 3)));
            }
        }
        private void ApplyPendingStatuses(Entity target)
        {
            if (pendingSlowUntil[target.Id] > 0)
            { target.SlowFactor = Math.Min(target.SlowFactor, pendingSlow[target.Id]); target.SlowUntil = Math.Max(target.SlowUntil, pendingSlowUntil[target.Id]); Log("Slow", target.Id, target.Id, target.SlowFactor); }
            if (pendingArmorUntil[target.Id] > 0)
            { target.ArmorReduction = Math.Max(target.ArmorReduction, pendingArmor[target.Id]); target.ArmorUntil = Math.Max(target.ArmorUntil, pendingArmorUntil[target.Id]); Log("ArmorBreak", target.Id, target.Id, target.ArmorReduction); }
        }
        private void ChainHit(Entity source, Entity first, bool critical)
        {
            if (++chainEpoch == int.MaxValue) { Array.Clear(chainMarks, 0, chainMarks.Length); chainEpoch = 1; }
            var current = first; var factor = 1f; var max = Math.Min(entities.Length - 1, (int)source.Definition.GetSkillValue("maxJumps", 2));
            var radius = source.Definition.GetSkillValue("jumpRadius", 1.2f);
            for (var jump = 0; jump <= max; jump++)
            {
                chainMarks[current.Id] = chainEpoch; RequestHit(source, current, critical, factor, false);
                if (jump == max) break;
                var next = -1; var distance = float.MaxValue;
                foreach (var id in Query(current.X, current.Y, radius))
                {
                    var candidate = entities[id]; if (chainMarks[id] == chainEpoch || !Eligible(source, candidate)) continue;
                    var d = CenterDistanceSquared(current, candidate);
                    if (d <= radius * radius + Epsilon && (d < distance || (d == distance && id < next))) { next = id; distance = d; }
                }
                if (next < 0) break;
                if (recordEvents) events.Add(new BattleEvent(Tick, "Chain", source.Id, next, 0, current.X, current.Y));
                current = entities[next]; factor *= source.Definition.GetSkillValue("jumpFactor", 0.6f);
            }
        }
        private void PierceHit(Entity source, Entity aim, bool critical)
        {
            var dx = aim.X - source.X; var dy = aim.Y - source.Y;
            var length = (float)Math.Sqrt(dx * dx + dy * dy); if (length <= 0.00001f) return; dx /= length; dy /= length;
            var width = source.Definition.aoeRadius; var range = source.Definition.range;
            var count = 0; var max = Math.Max(1, Math.Min(3, (int)source.Definition.GetSkillValue("maxTargets", 3)));
            foreach (var id in Query(source.X, source.Y, range))
            {
                var candidate = entities[id]; if (!Eligible(source, candidate) || candidate.Definition.layer != MovementLayer.Ground) continue;
                var x = candidate.X - source.X; var y = candidate.Y - source.Y;
                var d = x * x + y * y; var forward = x * dx + y * dy;
                if (forward < 0 || d > range * range + Epsilon || Math.Abs(x * dy - y * dx) > width + Epsilon) continue;
                var slot = 0; while (slot < count && (piercingDistances[slot] < d || (piercingDistances[slot] == d && piercingTargets[slot] < id))) slot++;
                if (slot >= max) continue;
                if (count < max) count++;
                for (var j = count - 1; j > slot; j--) { piercingTargets[j] = piercingTargets[j - 1]; piercingDistances[j] = piercingDistances[j - 1]; }
                piercingTargets[slot] = id; piercingDistances[slot] = d;
            }
            for (var i = 0; i < count; i++)
            {
                var target = entities[piercingTargets[i]];
                Log("Pierce", source.Id, target.Id);
                RequestHit(source, target, critical, i == 0 ? 1 : source.Definition.GetSkillValue(i == 1 ? "secondFactor" : "thirdFactor", i == 1 ? 0.7f : 0.5f), false);
            }
        }
    }
}

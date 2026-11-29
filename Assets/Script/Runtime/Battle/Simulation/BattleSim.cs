using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CyberCrickets.Battle
{
    public enum BattleOutcome { Running, LeftWin, RightWin, MutualDestruction, Stalemate, Timeout, NoTargets }

    public readonly struct UnitSnapshot
    {
        public readonly int Id, Side, Lane, TargetId, BlockedTicks;
        public readonly string UnitId;
        public readonly MovementLayer Layer;
        public readonly bool Fusing;
        public readonly float X, Y, Hp, MaxHp, Radius;
        public readonly float SlowFactor, ArmorReduction, AttackRate;
        public bool Alive => Hp > 0;
        internal UnitSnapshot(BattleSim.Entity entity)
        {
            Id = entity.Id; Side = entity.Side; Lane = entity.Lane; TargetId = entity.TargetId;
            BlockedTicks = entity.BlockedTicks; UnitId = entity.Definition.unitId; Layer = entity.Definition.layer;
            X = entity.X; Y = entity.Y; Hp = entity.Hp;
            MaxHp = entity.Definition.hp; Radius = entity.Definition.radius;
            Fusing = entity.Definition.skill == SkillId.SelfDestruct && entity.WindupEndTick >= 0;
            SlowFactor = entity.SlowFactor; ArmorReduction = entity.ArmorReduction; AttackRate = entity.AttackRate;
        }
    }

    public readonly struct BattleEvent
    {
        public readonly int Tick, SourceId, TargetId;
        public readonly string Kind;
        public readonly float Amount;
        public readonly float X, Y;
        public BattleEvent(int tick, string kind, int sourceId, int targetId, float amount = 0, float x = 0, float y = 0)
        { Tick = tick; Kind = kind; SourceId = sourceId; TargetId = targetId; Amount = amount; X = x; Y = y; }
    }

    // Pure managed simulation: no GameObjects, physics, Time or Unity random state.
    public sealed partial class BattleSim
    {
        public const int Hz = 30;
        public const double StepSeconds = 1.0 / Hz;
        public const string BuildVersion = "pursuit-v4";
        private const float Epsilon = 0.001f;
        internal sealed class Entity
        {
            public int Id, Side, Lane, TargetId = -1, NextSearchTick, NextAttackTick, WindupEndTick = -1, BlockedTicks;
            public float X, Y, Hp, Move, MoveY, DesiredMove, DesiredMoveY, Boundary;
            public int PursuitId = -1;
            public UnitParameters Definition;
            public bool Sacrifice;
            public int SlowUntil, ArmorUntil;
            public float SlowFactor = 1, ArmorReduction, AttackRate = 1;
            public bool Alive => Hp > 0;
        }
        private readonly Entity[] entities;
        private readonly List<int>[] lanes = new List<int>[12];
        private readonly Dictionary<int, List<int>>[] buckets = new Dictionary<int, List<int>>[12];
        private readonly float[] damageRequests;
        private struct BodyPair { public int A, B; }
        private readonly List<BodyPair> movementPairs = new List<BodyPair>();
        private readonly List<BattleEvent> events = new List<BattleEvent>();
        private readonly bool recordEvents;
        private uint randomState;
        private int lastDamageTick;
        private int drainStarted = -1;
        private struct Shot
        {
            public int Source, Target, Due; public float X, Y; public bool Fixed, Critical;
        }
        private readonly List<Shot> shots = new List<Shot>();
        public int PendingProjectileCount => shots.Count;
        public int Tick { get; private set; }
        public int Seed { get; }
        public string ParametersHash { get; }
        public BattleOutcome Outcome { get; private set; } = BattleOutcome.Running;
        public IReadOnlyList<BattleEvent> Events => events;
        public int UnitCount => entities.Length;
        public float EffectiveDamageLeft { get; private set; }
        public float EffectiveDamageRight { get; private set; }
        public float EffectiveHealingLeft { get; private set; }
        public float EffectiveHealingRight { get; private set; }
        public int EndTick { get; private set; } = -1;

        public BattleSim(IReadOnlyList<UnitSpawn> spawns, int seed, bool recordEvents = true)
        {
            Seed = seed; randomState = unchecked((uint)seed); if (randomState == 0) randomState = 0x9E3779B9;
            this.recordEvents = recordEvents;
            entities = new Entity[spawns.Count]; damageRequests = new float[spawns.Count];
            for (var i = 0; i < lanes.Length; i++) { lanes[i] = new List<int>(); buckets[i] = new Dictionary<int, List<int>>(); }
            var definitions = new SortedDictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < spawns.Count; i++)
            {
                var spawn = spawns[i]; spawn.Definition.Validate();
                if (spawn.Side < 0 || spawn.Side > 1 || spawn.Lane < 0 || spawn.Lane >= 6 ||
                    float.IsNaN(spawn.X) || float.IsInfinity(spawn.X)) throw new ArgumentException("Invalid spawn.");
                var definition = spawn.Definition.Copy();
                if (spawn.InitialHp.HasValue && (float.IsNaN(spawn.InitialHp.Value) || spawn.InitialHp.Value <= 0 || spawn.InitialHp.Value > definition.hp)) throw new ArgumentException("Invalid initial HP.");
                var canonical = definition.Canonical();
                if (definitions.TryGetValue(definition.unitId, out var existing) && existing != canonical)
                    throw new ArgumentException("Conflicting definitions: " + definition.unitId);
                definitions[definition.unitId] = canonical;
                entities[i] = new Entity { Id = i, Side = spawn.Side, Lane = spawn.Lane, X = spawn.X, Y = spawn.Lane * FormationService.LaneSpacing,
                    Hp = spawn.InitialHp ?? definition.hp, Definition = definition, Boundary = spawn.Side == 0 ? 8 : -8 };
                lanes[Group(entities[i])].Add(i);
            }
            foreach (var group in lanes)
            {
                group.Sort((a, b) => { var order = entities[a].X.CompareTo(entities[b].X); return order != 0 ? order : a.CompareTo(b); });
                for (var i = 1; i < group.Count; i++)
                {
                    var left = entities[group[i - 1]]; var right = entities[group[i]];
                    if (right.X - left.X + Epsilon < left.Definition.radius + right.Definition.radius)
                        throw new ArgumentException("Initial bodies overlap in the same lane and layer.");
                }
            }
            foreach (var entity in entities)
                foreach (var opponent in entities)
                    if (entity.Side != opponent.Side && entity.Lane == opponent.Lane)
                        entity.Boundary = entity.Side == 0 ? Math.Max(entity.Boundary, opponent.X + 2) : Math.Min(entity.Boundary, opponent.X - 2);
            using (var sha = SHA256.Create())
                ParametersHash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", definitions.Values)))).Replace("-", "").ToLowerInvariant();
            InitializeSkills();
            shots.Capacity = Math.Max(16, entities.Length * 16);
            movementPairs.Capacity = Math.Max(16, entities.Length * 16);
            if (recordEvents) events.Capacity = Math.Max(64, entities.Length * 1024);
            var min = -9f; var max = 9f;
            foreach (var entity in entities) { min = Math.Min(min, Math.Min(entity.X, entity.Boundary) - 1); max = Math.Max(max, Math.Max(entity.X, entity.Boundary) + 1); }
            foreach (var dictionary in buckets) for (var x = Bucket(min); x <= Bucket(max); x++) dictionary[x] = new List<int>(8);
            CheckOutcome(false);
        }

        public UnitSnapshot GetUnit(int index) => new UnitSnapshot(entities[index]);
        public int AliveCount(int side)
        { var count = 0; foreach (var entity in entities) if (entity.Side == side && entity.Alive) count++; return count; }
        public static int SecondsToTicks(float seconds) => Math.Max(0, (int)Math.Ceiling((double)seconds * Hz - 0.000001));
        private static int Group(Entity entity) => Math.Max(0, Math.Min(5, (int)Math.Round(entity.Y / FormationService.LaneSpacing))) * 2 + (int)entity.Definition.layer;
        private static int Bucket(float x) => (int)Math.Floor(x);
        private static bool Eligible(Entity source, Entity target)
        {
            var mask = source.Definition.targets;
            return source.Alive && target.Alive && source.Side != target.Side &&
                (mask == TargetMask.Both || (mask == TargetMask.Ground && target.Definition.layer == MovementLayer.Ground) ||
                 (mask == TargetMask.Air && target.Definition.layer == MovementLayer.Air));
        }
        private static float EdgeDistance(Entity a, Entity b)
        {
            var dx = a.X - b.X; var dy = a.Y - b.Y;
            return Math.Max(0, (float)Math.Sqrt(dx * dx + dy * dy) - a.Definition.radius - b.Definition.radius);
        }
        private bool LegalTarget(Entity source, int id)
        {
            if (id < 0 || id >= entities.Length) return false;
            if (source.Definition.skill == SkillId.Heal) return LegalHeal(source, entities[id]);
            if (!Eligible(source, entities[id])) return false;
            var distance = EdgeDistance(source, entities[id]);
            return distance <= source.Definition.range + Epsilon && distance + Epsilon >= source.Definition.GetSkillValue("minRange", 0);
        }
        private void RebuildBuckets()
        {
            foreach (var dictionary in buckets) foreach (var bucket in dictionary.Values) bucket.Clear();
            foreach (var entity in entities)
            {
                if (!entity.Alive) continue;
                var dictionary = buckets[Group(entity)]; var key = Bucket(entity.X);
                if (!dictionary.TryGetValue(key, out var bucket)) dictionary[key] = bucket = new List<int>();
                bucket.Add(entity.Id);
            }
        }
        private int FindTarget(Entity source)
        {
            if (source.Definition.skill == SkillId.Heal) return FindHeal(source);
            var best = -1; var bestDistance = float.MaxValue; var bestHp = float.MaxValue;
            foreach (var id in Query(source.X, source.Y, source.Definition.range + source.Definition.radius + 0.32f))
            {
                if (!LegalTarget(source, id)) continue;
                var target = entities[id]; var distance = EdgeDistance(source, target); var hp = target.Hp / target.Definition.hp;
                if (distance < bestDistance || (distance == bestDistance &&
                    (hp < bestHp || (hp == bestHp && (best < 0 || id < best)))))
                { best = id; bestDistance = distance; bestHp = hp; }
            }
            return best;
        }

        private int FindPursuit(Entity source)
        {
            // Scan the entire forward vertical front, independent of starting lane.
            // If opponents have already passed, turn back rather than walking to the boundary.
            var best = -1; var bestForward = false; var bestDistance = float.MaxValue;
            var direction = source.Side == 0 ? 1 : -1;
            foreach (var target in entities)
            {
                if (!target.Alive || target.Side == source.Side) continue;
                if (source.Definition.skill != SkillId.Heal && !Eligible(source, target)) continue;
                var forward = direction * (target.X - source.X) >= -Epsilon;
                var distance = CenterDistanceSquared(source, target);
                if (best < 0 || (forward && !bestForward) || (forward == bestForward &&
                    (distance < bestDistance || (distance == bestDistance && target.Id < best))))
                { best = target.Id; bestForward = forward; bestDistance = distance; }
            }
            return best;
        }

        private void PlanMovement(Entity entity)
        {
            if (entity.PursuitId < 0 || !entities[entity.PursuitId].Alive ||
                (entity.Definition.skill != SkillId.Heal && !Eligible(entity, entities[entity.PursuitId])))
                entity.PursuitId = FindPursuit(entity);
            var speed = entity.Definition.speed * entity.SlowFactor / Hz;
            if (entity.PursuitId < 0)
            {
                var direction = entity.Side == 0 ? 1 : -1;
                entity.Move = entity.DesiredMove = direction * Math.Min(speed, Math.Max(0, direction * (entity.Boundary - entity.X)));
                return;
            }
            var target = entities[entity.PursuitId];
            var dx = target.X - entity.X; var dy = target.Y - entity.Y;
            var distance = (float)Math.Sqrt(dx * dx + dy * dy);
            if (distance <= Epsilon) return;
            // Stop before contact; support units approach the battle without attacking enemies.
            var reach = entity.Definition.range;
            var stop = entity.Definition.radius + target.Definition.radius + reach;
            var travel = Math.Min(speed, Math.Max(0, distance - stop));
            // Mortars inside their minimum range retreat instead of crossing through the target.
            var minimum = entity.Definition.GetSkillValue("minRange", 0);
            if (minimum > 0 && distance < entity.Definition.radius + target.Definition.radius + minimum)
                travel = -Math.Min(speed, entity.Definition.radius + target.Definition.radius + minimum - distance + Epsilon);
            entity.Move = entity.DesiredMove = dx / distance * travel;
            entity.MoveY = entity.DesiredMoveY = Math.Max(0, Math.Min(5 * FormationService.LaneSpacing, entity.Y + dy / distance * travel)) - entity.Y;
        }

        public void Step()
        {
            if (Outcome != BattleOutcome.Running) return;
            Array.Clear(damageRequests, 0, damageRequests.Length);
            RebuildBuckets();
            BeginSkillStep();
            foreach (var entity in entities)
            {
                entity.Move = entity.DesiredMove = entity.MoveY = entity.DesiredMoveY = 0;
                if (!entity.Alive) continue;
                if (drainStarted >= 0 || (entity.Definition.skill == SkillId.SelfDestruct && entity.WindupEndTick >= 0)) continue;
                if (entity.Definition.skill == SkillId.Heal && entity.WindupEndTick < 0 && Tick >= entity.NextAttackTick && Tick >= entity.NextSearchTick)
                { var next = FindHeal(entity); if (next != entity.TargetId && entity.WindupEndTick >= 0) { entity.WindupEndTick = -1; Log("Cancel", entity.Id, entity.TargetId); } entity.TargetId = next; entity.NextSearchTick = Tick + 3; }
                if (!LegalTarget(entity, entity.TargetId))
                {
                    var hadTarget = entity.TargetId >= 0;
                    if (entity.WindupEndTick >= 0) { entity.WindupEndTick = -1; Log("Cancel", entity.Id, entity.TargetId); }
                    entity.TargetId = -1;
                    if (hadTarget || Tick >= entity.NextSearchTick)
                    { entity.TargetId = FindTarget(entity); entity.NextSearchTick = Tick + 3; }
                }
                if (entity.TargetId < 0) PlanMovement(entity);
            }
            ResolveMovement();
            var moved = false;
            foreach (var entity in entities)
            {
                if (!entity.Alive) continue;
                entity.X += entity.Move; entity.Y += entity.MoveY;
                moved |= Math.Abs(entity.Move) + Math.Abs(entity.MoveY) > 0.00001f;
                if (Math.Abs(entity.DesiredMove) + Math.Abs(entity.DesiredMoveY) > Math.Abs(entity.Move) + Math.Abs(entity.MoveY) + 0.00001f) entity.BlockedTicks++;
            }
            // Stable source-ID order. HP changes only after every hit has been generated.
            RebuildBuckets();
            if (drainStarted < 0)
                foreach (var entity in entities)
                {
                    if (!entity.Alive || entity.WindupEndTick >= 0 || LegalTarget(entity, entity.TargetId)) continue;
                    // A moving target can enter range between scheduled searches.
                    entity.TargetId = FindTarget(entity);
                }
            for (var i = 0; i < shots.Count;)
            {
                var shot = shots[i]; if (shot.Due > Tick) { i++; continue; }
                shots.RemoveAt(i);
                var source = entities[shot.Source];
                if (shot.Fixed) AreaHit(source, shot.X, shot.Y, shot.Critical);
                else if (entities[shot.Target].Alive)
                {
                    if (source.Definition.skill == SkillId.Bombing) AreaHit(source, entities[shot.Target].X, entities[shot.Target].Y, shot.Critical);
                    else RequestHit(source, entities[shot.Target], shot.Critical, 1, false);
                }
                else Log("Miss", shot.Source, shot.Target);
            }
            foreach (var entity in entities)
            {
                if (!entity.Alive) continue;
                if (entity.Definition.skill == SkillId.SelfDestruct)
                {
                    if (entity.WindupEndTick < 0 && drainStarted < 0 && LegalTarget(entity, entity.TargetId))
                    { entity.WindupEndTick = Tick + SecondsToTicks(entity.Definition.GetSkillValue("fuse", 0.2f)); Log("Fuse", entity.Id, entity.TargetId); }
                    if (entity.WindupEndTick >= 0 && Tick >= entity.WindupEndTick)
                    { AreaHit(entity, entity.X, entity.Y, false); entity.Sacrifice = true; entity.WindupEndTick = -1; Log("SelfDestruct", entity.Id, -1); }
                    continue;
                }
                if (drainStarted >= 0 || !LegalTarget(entity, entity.TargetId)) continue;
                if (entity.WindupEndTick < 0 && Tick >= entity.NextAttackTick)
                {
                    entity.WindupEndTick = Tick + SecondsToTicks(Math.Min(entity.Definition.GetSkillValue("windup", 0.12f), entity.Definition.period / 2));
                    var period = entity.Definition.skill == SkillId.Heal ? entity.Definition.GetSkillValue("healPeriod", 1) : entity.Definition.period / entity.AttackRate;
                    entity.NextAttackTick = Tick + Math.Max(1, SecondsToTicks(period));
                    Log("Attack", entity.Id, entity.TargetId);
                }
                if (entity.WindupEndTick < 0 || Tick < entity.WindupEndTick) continue;
                var target = entities[entity.TargetId]; var definition = entity.Definition;
                if (definition.skill == SkillId.Heal)
                { RequestHeal(entity, target); entity.WindupEndTick = -1; continue; }
                var critical = definition.critChance > 0 && NextRandom() < definition.critChance;
                if (definition.delivery == AttackDelivery.Projectile)
                {
                    var dx = entity.X - target.X; var dy = entity.Y - target.Y;
                    var delay = definition.skill == SkillId.Mortar ? definition.GetSkillValue("flightTime", 1) :
                        (float)Math.Sqrt(dx * dx + dy * dy) / Math.Max(0.01f, definition.GetSkillValue("projectileSpeed", 12));
                    shots.Add(new Shot { Source = entity.Id, Target = target.Id, Due = Tick + Math.Max(1, SecondsToTicks(delay)),
                        Fixed = definition.skill == SkillId.Mortar, X = target.X, Y = target.Y, Critical = critical });
                    Log(definition.skill == SkillId.Mortar ? "MortarLaunch" : "Launch", entity.Id, target.Id);
                }
                else if (definition.skill == SkillId.Flame) AreaHit(entity, target.X, target.Y, critical);
                else if (definition.skill == SkillId.Chain) ChainHit(entity, target, critical);
                else if (definition.skill == SkillId.Pierce) PierceHit(entity, target, critical);
                else RequestHit(entity, target, critical);
                entity.WindupEndTick = -1;
            }
            var damaged = false;
            foreach (var entity in entities)
            {
                if (!entity.Alive) continue;
                ApplyPendingStatuses(entity);
                var heal = Math.Min(entity.Definition.hp - entity.Hp, healingRequests[entity.Id]);
                var before = entity.Hp;
                entity.Hp = Math.Max(0, Math.Min(entity.Definition.hp, before - damageRequests[entity.Id] + heal));
                var loss = Math.Max(0, before - entity.Hp);
                if (loss > 0 || heal > 0) damaged = true;
                if (entity.Sacrifice) entity.Hp = 0;
                if (entity.Side == 1) EffectiveDamageLeft += loss; else EffectiveDamageRight += loss;
                if (heal > 0)
                { if (entity.Side == 0) EffectiveHealingLeft += heal; else EffectiveHealingRight += heal; Log("Heal", healSources[entity.Id], entity.Id, heal); }
                if (!entity.Alive) { entity.WindupEndTick = -1; Log("Death", entity.Id, entity.Id); }
            }
            Tick++;
            if (damaged || moved) lastDamageTick = Tick;
            CheckOutcome(moved);
        }

        private void RequestHit(Entity source, Entity target, bool critical, float factor = 1, bool ordinary = true)
        {
            var d = source.Definition;
            var bonus = target.Definition.armorKind == ArmorKind.Light ? d.bonusLight : d.bonusHeavy;
            if (d.skill == SkillId.Execute && target.Hp <= target.Definition.hp * d.GetSkillValue("executeHpThreshold", 0.3f)) factor *= d.GetSkillValue("executeMultiplier", 2);
            var damage = Math.Max(1, (d.damage + bonus) * factor * (critical ? d.critMultiplier : 1) - Math.Max(0, target.Definition.armor - target.ArmorReduction - d.penetration));
            damageRequests[target.Id] += damage; Log(critical ? "Critical" : "Hit", source.Id, target.Id, damage);
            HitStatus(source, target);
            if (ordinary && d.delivery == AttackDelivery.Melee && target.Definition.skill == SkillId.Reflect)
            { var reflected = target.Definition.GetSkillValue("reflectDamage", 4); damageRequests[source.Id] += reflected; Log("Reflect", target.Id, source.Id, reflected); }
        }
        private void AreaHit(Entity source, float x, float y, bool critical)
        {
            if (recordEvents) events.Add(new BattleEvent(Tick, "Area", source.Id, -1, source.Definition.aoeRadius, x, y));
            foreach (var id in Query(x, y, source.Definition.aoeRadius))
            {
                var target = entities[id];
                if (!target.Alive || target.Side == source.Side || target.Definition.layer != MovementLayer.Ground) continue;
                var dx = target.X - x; var dy = target.Y - y;
                if (dx * dx + dy * dy <= source.Definition.aoeRadius * source.Definition.aoeRadius + Epsilon)
                    RequestHit(source, target, critical, 1, false);
            }
        }

        private void ResolveMovement()
        {
            // Continuous relative-motion circle sweep. Clip both paths at first contact,
            // including crossing lanes, reversed pursuit and stationary bodies.
            // Air and ground bodies remain independent.
            // Repeat because a stopped front unit can block a long queue behind it.
            movementPairs.Clear();
            for (var i = 0; i < entities.Length; i++)
            {
                var a = entities[i]; if (!a.Alive) continue;
                for (var j = i + 1; j < entities.Length; j++)
                {
                    var b = entities[j]; if (!b.Alive || a.Definition.layer != b.Definition.layer) continue;
                    var radius = a.Definition.radius + b.Definition.radius;
                    // Scaled paths stay inside their original swept bounds.
                    if (Math.Max(a.X, a.X+a.Move)+radius < Math.Min(b.X,b.X+b.Move) ||
                        Math.Max(b.X, b.X+b.Move)+radius < Math.Min(a.X,a.X+a.Move) ||
                        Math.Max(a.Y, a.Y+a.MoveY)+radius < Math.Min(b.Y,b.Y+b.MoveY) ||
                        Math.Max(b.Y, b.Y+b.MoveY)+radius < Math.Min(a.Y,a.Y+a.MoveY)) continue;
                    movementPairs.Add(new BodyPair { A=i, B=j });
                }
            }
            for (var pass = 0; pass < Math.Max(4, entities.Length); pass++)
            {
                var changed = false;
                foreach (var pair in movementPairs)
                {
                        var a=entities[pair.A]; var b=entities[pair.B];
                        var dx = b.X - a.X; var dy = b.Y - a.Y;
                        var vx = b.Move - a.Move; var vy = b.MoveY - a.MoveY;
                        var radius = a.Definition.radius + b.Definition.radius;
                        var dot = dx * vx + dy * vy; if (dot >= 0) continue;
                        var speed = vx * vx + vy * vy; if (speed < 1e-12f) continue;
                        var gap = dx * dx + dy * dy - radius * radius;
                        var discriminant = dot * dot - speed * gap; if (discriminant < 0) continue;
                        var time = gap <= 0 ? 0 : (-dot - (float)Math.Sqrt(discriminant)) / speed;
                        if (time >= 1 || time < 0 || (1-time) * (-dot) < 1e-8f) continue;
                        var distance = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (distance <= Epsilon) continue;
                        var approachA = Math.Max(0, (a.Move * dx + a.MoveY * dy) / distance);
                        var approachB = Math.Max(0, -(b.Move * dx + b.MoveY * dy) / distance);
                        var total = approachA + approachB;
                        if (total <= 1e-8f) continue;
                        var scale = Math.Max(0, 1 - (1 - time) * (-dot / distance) / total);
                        // A follower must never stop the body moving away in front of it.
                        if (approachA > 0) { a.Move *= scale; a.MoveY *= scale; }
                        if (approachB > 0) { b.Move *= scale; b.MoveY *= scale; }
                        changed = true;
                }
                if (!changed) break;
            }
        }
        private double NextRandom()
        { randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5; return randomState / 4294967296.0; }
        private void Log(string kind, int source, int target, float amount = 0)
        { if (recordEvents) events.Add(new BattleEvent(Tick, kind, source, target, amount)); }
        private bool HasPossibleEnemyAttack()
        {
            var groundLeft=0; var airLeft=0; var groundRight=0; var airRight=0;
            foreach(var entity in entities)
            {
                if(!entity.Alive) continue;
                if(entity.Side==0) { if(entity.Definition.layer==MovementLayer.Air) airLeft++; else groundLeft++; }
                else { if(entity.Definition.layer==MovementLayer.Air) airRight++; else groundRight++; }
            }
            foreach(var entity in entities)
            {
                if(!entity.Alive || entity.Definition.skill==SkillId.Heal) continue;
                var ground=entity.Side==0 ? groundRight : groundLeft;
                var air=entity.Side==0 ? airRight : airLeft;
                var mask=entity.Definition.targets;
                if((ground>0 && (mask==TargetMask.Ground || mask==TargetMask.Both)) ||
                   (air>0 && (mask==TargetMask.Air || mask==TargetMask.Both))) return true;
            }
            return false;
        }
        private bool HasPendingEffects()
        {
            if(shots.Count>0) return true;
            foreach(var entity in entities)
                if(entity.Alive && entity.Definition.skill==SkillId.SelfDestruct && entity.WindupEndTick>=0) return true;
            return false;
        }
        private void CheckOutcome(bool moved)
        {
            var left = AliveCount(0); var right = AliveCount(1);
            if (left == 0 || right == 0)
            {
                if (drainStarted < 0) drainStarted = Tick;
                if (HasPendingEffects()) return;
                Finish(left == 0 && right == 0 ? BattleOutcome.MutualDestruction : left > 0 ? BattleOutcome.LeftWin : BattleOutcome.RightWin);
            }
            else if (!HasPossibleEnemyAttack() && !HasPendingEffects()) Finish(BattleOutcome.NoTargets);
            else if (Tick >= 120 * Hz) Finish(BattleOutcome.Timeout);
            else if (!moved && Tick - lastDamageTick >= 10 * Hz)
            {
                if (shots.Count > 0) return;
                foreach (var entity in entities) if (entity.Alive && entity.WindupEndTick >= 0) return;
                Finish(BattleOutcome.Stalemate);
            }
        }
        private void Finish(BattleOutcome outcome)
        { Outcome = outcome; EndTick = Tick; Log("Result:" + outcome, -1, -1); }
        public string ExportEventsCsv()
        {
            var text = new StringBuilder("tick,kind,sourceId,targetId,amount,x,y\n");
            foreach (var entry in events) text.Append(entry.Tick).Append(',').Append(entry.Kind).Append(',')
                .Append(entry.SourceId).Append(',').Append(entry.TargetId).Append(',')
                .Append(entry.Amount.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(entry.X.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(entry.Y.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            return text.ToString();
        }
    }
}

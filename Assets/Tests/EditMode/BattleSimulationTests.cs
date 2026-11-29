using System;
using System.Collections.Generic;
using CyberCrickets.Battle;
using NUnit.Framework;

public sealed class BattleSimulationTests
{
    private static UnitParameters Unit(string id = "U01", float speed = 1.8f, float hp = 80, float damage = 10)
    {
        return new UnitParameters { unitId = id, displayName = id, hp = hp, damage = damage,
            period = 0.8f, speed = speed, radius = 0.2f, range = 0.15f,
            targets = TargetMask.Ground, critMultiplier = 1, estimatedHits = 1 };
    }
    private static BattleSim Duel(UnitParameters left, UnitParameters right, float lx = -0.2f, float rx = 0.2f, int seed = 1001)
        => new BattleSim(new[] { new UnitSpawn(left, 0, 0, lx), new UnitSpawn(right, 1, 0, rx) }, seed);
    private static void Run(BattleSim sim)
    {
        for (var i = 0; i < 3601 && sim.Outcome == BattleOutcome.Running; i++) sim.Step();
        Assert.That(sim.Outcome, Is.Not.EqualTo(BattleOutcome.Running));
    }

    [Test] public void FormationPreservesSequenceAndMirrorsSixLanes()
    {
        var sequence = new List<UnitParameters>(); for (var i = 0; i < 24; i++) sequence.Add(Unit());
        var left = FormationService.Build(sequence, 0); var right = FormationService.Build(sequence, 1);
        for (var i = 0; i < left.Count; i++)
        {
            Assert.That(left[i].Lane, Is.EqualTo(i % 6)); Assert.That(left[i].X, Is.EqualTo(-right[i].X));
            if (i >= 6) Assert.That(left[i - 6].X - left[i].X, Is.EqualTo(0.52f).Within(0.00001f));
        }
    }
    [Test] public void GroundAndAirHaveSeparateSpawnQueues()
    {
        var sequence = new List<UnitParameters>(); for (var i = 0; i < 13; i++) sequence.Add(Unit());
        sequence[6].layer = MovementLayer.Air;
        var formation = FormationService.Build(sequence, 0);
        Assert.That(formation[0].X, Is.EqualTo(-6)); Assert.That(formation[6].X, Is.EqualTo(-6));
        Assert.That(formation[12].X, Is.EqualTo(-6.52f).Within(0.00001f));
    }
    [Test] public void FastHeadOnMovementCannotTunnel()
    {
        var sim = Duel(Unit("U01", 300), Unit("U02", 150), -1, 1);
        sim.Step();
        Assert.That(sim.GetUnit(1).X - sim.GetUnit(0).X, Is.EqualTo(0.4f).Within(0.00001f));
        Assert.That(sim.GetUnit(0).X, Is.LessThan(sim.GetUnit(1).X));
    }
    [Test] public void StationaryFrontBlocksRearWithoutPushOrLaneChange()
    {
        var sim = new BattleSim(new[] { new UnitSpawn(Unit("U01", 0), 0, 0, 0),
            new UnitSpawn(Unit("U02", 60), 0, 0, -0.4f), new UnitSpawn(Unit("U03", 60), 0, 0, -0.8f),
            new UnitSpawn(Unit("U04", 0), 1, 0, 6) }, 1);
        for (var i = 0; i < 20; i++) sim.Step();
        Assert.That(sim.GetUnit(0).X, Is.EqualTo(0)); Assert.That(sim.GetUnit(1).X, Is.EqualTo(-0.4f).Within(0.00001f));
        Assert.That(sim.GetUnit(2).X, Is.EqualTo(-0.8f).Within(0.00001f)); Assert.That(sim.GetUnit(2).Y, Is.EqualTo(0));
    }
    [Test] public void HeadOnStopPropagatesBackThroughBothQueues()
    {
        var sim = new BattleSim(new[] { new UnitSpawn(Unit("U01", 300), 0, 0, -1), new UnitSpawn(Unit("U02", 300), 0, 0, -1.4f),
            new UnitSpawn(Unit("U03", 300), 1, 0, 1), new UnitSpawn(Unit("U04", 300), 1, 0, 1.4f) }, 1);
        sim.Step();
        Assert.That(sim.GetUnit(0).X - sim.GetUnit(1).X, Is.GreaterThanOrEqualTo(0.39999f));
        Assert.That(sim.GetUnit(2).X - sim.GetUnit(0).X, Is.GreaterThanOrEqualTo(0.39999f));
        Assert.That(sim.GetUnit(3).X - sim.GetUnit(2).X, Is.GreaterThanOrEqualTo(0.39999f));
    }
    [Test] public void SeparateLayersAndLanesDoNotBlockBodies()
    {
        var air = Unit("U02", 60); air.layer = MovementLayer.Air; air.targets = TargetMask.None;
        var ground = Unit("U01", 0); ground.targets = TargetMask.None;
        var sim = new BattleSim(new[] { new UnitSpawn(ground, 0, 0, 0), new UnitSpawn(air, 0, 0, -0.5f),
            new UnitSpawn(Unit("U03", 0), 1, 1, 6) }, 1);
        sim.Step(); Assert.That(sim.GetUnit(1).X, Is.GreaterThan(0));
    }
    [Test] public void SimultaneousLethalHitsProduceMutualDestruction()
    {
        var sim = Duel(Unit(hp: 10), Unit(hp: 10)); Run(sim);
        Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.MutualDestruction));
        Assert.That(sim.EffectiveDamageLeft, Is.EqualTo(10)); Assert.That(sim.EffectiveDamageRight, Is.EqualTo(10));
    }
    [Test] public void ArmorPenetrationAndHeavyBonusMatchSpecification()
    {
        var attacker = Unit("U04", 0, damage: 18); attacker.bonusHeavy = 12; attacker.penetration = 3;
        var defender = Unit("U02", 0, hp: 260, damage: 0); defender.armor = 5; defender.armorKind = ArmorKind.Heavy;
        var sim = Duel(attacker, defender); for (var i = 0; i < 5; i++) sim.Step();
        Assert.That(sim.GetUnit(1).Hp, Is.EqualTo(232));
    }
    [Test] public void EveryOrdinaryHitDealsAtLeastOneDamage()
    {
        var defender = Unit("U02", 0); defender.armor = 100;
        var sim = Duel(Unit("U01", 0, damage: 7), defender); for (var i = 0; i < 5; i++) sim.Step();
        Assert.That(sim.GetUnit(1).Hp, Is.EqualTo(79));
    }
    [Test] public void TargetTieBreakUsesHealthThenSpawnIdAndRetainsValidTarget()
    {
        var source = Unit("U01", 0); source.range = 2;
        var target = Unit("U02", 0); target.targets = TargetMask.None;
        var sim = new BattleSim(new[] { new UnitSpawn(source, 0, 0, 0), new UnitSpawn(target, 1, 1, 0), new UnitSpawn(target, 1, 0, 1.2f) }, 1);
        sim.Step(); Assert.That(sim.GetUnit(0).TargetId, Is.EqualTo(1));
        sim.Step(); Assert.That(sim.GetUnit(0).TargetId, Is.EqualTo(1));
    }
    [Test] public void DeadBodiesLeaveCollisionAndFollowingUnitAdvances()
    {
        var killer = Unit("U01", 0, damage: 1000);
        var weak = Unit("U02", 0, hp: 1); weak.targets = TargetMask.None;
        var rear = Unit("U03", 1); rear.targets = TargetMask.None;
        var sim = new BattleSim(new[] { new UnitSpawn(killer, 0, 0, -0.2f), new UnitSpawn(weak, 1, 0, 0.2f),
            new UnitSpawn(rear, 1, 0, 0.6f) }, 1);
        for (var i = 0; i < 6; i++) sim.Step();
        Assert.That(sim.GetUnit(1).Alive, Is.False); Assert.That(sim.GetUnit(2).X, Is.LessThan(0.6f));
    }
    [Test] public void NoAttackQualificationFinishesAsNoTargetsDraw()
    {
        var left = Unit("U01", 0); left.targets = TargetMask.Air;
        var right = Unit("U02", 0); right.targets = TargetMask.None;
        var sim = Duel(left, right); Run(sim); Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.NoTargets));
    }
    [Test] public void VeryLowDamageReachesTimeoutRatherThanInventingWinner()
    {
        var definition = Unit(hp: 1000000, damage: 1); var sim = Duel(definition, definition);
        Run(sim); Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.Timeout)); Assert.That(sim.EndTick, Is.EqualTo(3600));
    }
    [Test] public void DefinitionIsCopiedAndResultIsEmittedOnlyOnce()
    {
        var definition = Unit(hp: 10); var sim = Duel(definition, definition);
        definition.hp = 999; definition.skillParameters = new[] { new SkillParameter { field = "windup", value = 99 } };
        Assert.That(sim.GetUnit(0).MaxHp, Is.EqualTo(10)); Run(sim);
        var events = sim.Events.Count; var tick = sim.Tick;
        for (var i = 0; i < 10; i++) sim.Step();
        Assert.That(sim.Events.Count, Is.EqualTo(events)); Assert.That(sim.Tick, Is.EqualTo(tick));
    }
    [Test] public void SeededCriticalBattlesRepeatExactlyIncludingEventsAndHash()
    {
        var definition = Unit(); definition.critChance = 0.25f; definition.critMultiplier = 2.5f;
        var baseline = Duel(definition, definition, seed: 42); Run(baseline);
        for (var run = 0; run < 10; run++)
        {
            var replay = Duel(definition, definition, seed: 42); Run(replay);
            Assert.That(replay.Outcome, Is.EqualTo(baseline.Outcome)); Assert.That(replay.EndTick, Is.EqualTo(baseline.EndTick));
            Assert.That(replay.ExportEventsCsv(), Is.EqualTo(baseline.ExportEventsCsv()));
            Assert.That(replay.ParametersHash, Is.EqualTo(baseline.ParametersHash));
            for (var i = 0; i < replay.UnitCount; i++) Assert.That(replay.GetUnit(i).Hp, Is.EqualTo(baseline.GetUnit(i).Hp));
        }
    }
    [Test] public void ChainSkillIsNowSupported()
    {
        var special = Unit(); special.unitId = "CHAIN"; special.skill = SkillId.Chain;
        Assert.DoesNotThrow(() => Duel(special, Unit()));
    }
    [Test] public void TickRoundingAndPowerEstimateMatchWorkbookExamples()
    {
        Assert.That(BattleSim.SecondsToTicks(0.12f), Is.EqualTo(4)); Assert.That(BattleSim.SecondsToTicks(0.8f), Is.EqualTo(24));
        Assert.That(Unit().EstimatedPower(), Is.EqualTo(44));
    }
    [Test] public void MirrorTwentyUnitFormationsEndSimultaneouslyWithoutOverlap()
    {
        var sequence = new List<UnitParameters>(); for (var i = 0; i < 20; i++) sequence.Add(Unit());
        var spawns = FormationService.Build(sequence, 0); spawns.AddRange(FormationService.Build(sequence, 1));
        var sim = new BattleSim(spawns, 1001);
        while (sim.Outcome == BattleOutcome.Running)
        {
            sim.Step();
            for (var i = 0; i < sim.UnitCount; i++) for (var j = i + 1; j < sim.UnitCount; j++)
            {
                var a = sim.GetUnit(i); var b = sim.GetUnit(j);
                if (a.Alive && b.Alive && a.Layer == b.Layer)
                    Assert.That(Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)), Is.GreaterThanOrEqualTo(a.Radius + b.Radius - 0.001f));
            }
        }
        Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.MutualDestruction));
    }
    [Test] public void DifferentStartingLanesConvergeAndFightToElimination()
    {
        var sim = new BattleSim(new[] { new UnitSpawn(Unit("LEFT", hp:10),0,0,-6), new UnitSpawn(Unit("RIGHT",hp:10),1,5,6) }, 42);
        sim.Step(); Assert.That(sim.GetUnit(0).Y, Is.GreaterThan(0)); Assert.That(sim.GetUnit(1).Y, Is.LessThan(6));
        Run(sim); Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.MutualDestruction));
    }
    [Test] public void AlreadyPassedEnemiesAreChasedInsteadOfWalkingToBoundary()
    {
        var sim = new BattleSim(new[] { new UnitSpawn(Unit("LEFT",hp:10),0,0,5), new UnitSpawn(Unit("RIGHT",hp:10),1,5,-5) }, 42);
        sim.Step(); Assert.That(sim.GetUnit(0).X, Is.LessThan(5)); Assert.That(sim.GetUnit(1).X, Is.GreaterThan(-5));
        Run(sim); Assert.That(sim.Outcome, Is.EqualTo(BattleOutcome.MutualDestruction));
    }
    [Test] public void CrossingLanePursuitCannotOverlapOrPassThroughEnemies()
    {
        var sim = new BattleSim(new[] { new UnitSpawn(Unit("LEFT",300,hp:10),0,0,-1), new UnitSpawn(Unit("RIGHT",300,hp:10),1,1,1) }, 42);
        for(var tick=0; tick<300 && sim.Outcome==BattleOutcome.Running; tick++)
        {
            sim.Step(); var a=sim.GetUnit(0); var b=sim.GetUnit(1);
            if(a.Alive && b.Alive) Assert.That(Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)),Is.GreaterThanOrEqualTo(a.Radius+b.Radius-0.001f));
        }
        Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.MutualDestruction));
    }
    [Test] public void ActualHeavyGuardFindsEnemyAcrossEveryLane()
    {
        var data=UnitCsvReader.Read(System.IO.File.ReadAllText("Assets/GameData/Battle/units.csv"),System.IO.File.ReadAllText("Assets/GameData/Battle/skills.csv"));
        var guard=data.Find(u=>u.unitId=="U02"); var opponent=data.Find(u=>u.unitId=="U01");
        for(int lane=0; lane<6;lane++)
        {
            var sim=new BattleSim(new[]{new UnitSpawn(guard,0,0,-6),new UnitSpawn(opponent,1,lane,6)},lane);
            Run(sim); Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.LeftWin));
            Assert.That(System.Linq.Enumerable.Any(sim.Events,e=>e.Kind=="Hit"), Is.True);
        }
    }

}

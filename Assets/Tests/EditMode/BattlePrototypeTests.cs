using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CyberCrickets.Battle;
using NUnit.Framework;

public sealed class BattlePrototypeTests
{
    private static List<UnitParameters> Data() => UnitCsvReader.Read(File.ReadAllText("Assets/GameData/Battle/units.csv"), File.ReadAllText("Assets/GameData/Battle/skills.csv"));
    private static UnitParameters Unit(string id) => Data().Single(u => u.unitId == id);
    private static void Run(BattleSim sim) { while (sim.Outcome == BattleOutcome.Running && sim.Tick <= 3601) sim.Step(); Assert.That(sim.Outcome, Is.Not.EqualTo(BattleOutcome.Running)); }
    [Test] public void SelectionSequenceUndoAndRemoveDoNotAlterEnemy()
    {
        var s = new BattleSession(Data(), 1001); Assert.That(s.StartBattle(), Is.False); s.Begin(); var enemy = string.Join(";", s.Enemy);
        for (var i = 0; i < 100; i++) s.Add("U01"); s.Undo(); Assert.That(s.Selected.Count, Is.EqualTo(99)); Assert.That(s.Power(), Is.EqualTo(99 * Unit("U01").EstimatedPower()));
        s.Add("U02"); s.Add("U01"); s.Remove("U02"); Assert.That(s.Selected.Last(), Is.EqualTo("U01"));
        Assert.That(string.Join(";", s.Enemy), Is.EqualTo(enemy)); s.Clear(); Assert.That(s.StartBattle(), Is.False);
    }
    [Test] public void FullLoopLocksRosterRetryPreservesNextClears()
    {
        var s = new BattleSession(Data(), 1001); s.Begin(); foreach (var id in BattleSession.BasicIds) for (var i = 0; i < 4; i++) s.Add(id);
        var roster = string.Join(";", s.Selected); var enemy = string.Join(";", s.Enemy); s.StartBattle(); s.Add("U01"); s.Clear(); s.Undo(); s.Remove("U01"); Assert.That(string.Join(";", s.Selected), Is.EqualTo(roster));
        while (s.Phase == BattlePhase.Running) s.Step(); var events = s.Simulation.ExportEventsCsv();
        s.Retry(); Assert.That(s.Phase, Is.EqualTo(BattlePhase.Preparing)); Assert.That(string.Join(";", s.Enemy), Is.EqualTo(enemy)); s.StartBattle(); while (s.Phase == BattlePhase.Running) s.Step(); Assert.That(s.Simulation.ExportEventsCsv(), Is.EqualTo(events));
        s.Next(); Assert.That(s.Selected.Count, Is.Zero); Assert.That(s.RosterSeed, Is.EqualTo(1002)); Assert.That(s.Simulation, Is.Null);
    }
    [Test] public void HundredEnemySeedsAreDeterministicAndWithinPlanSize()
    {
        for (var seed = 0; seed < 100; seed++)
        { var a = new BattleSession(Data(), seed); var b = new BattleSession(Data(), seed); a.Begin(); b.Begin(); Assert.That(a.Enemy.Count, Is.InRange(24, 60)); Assert.That(string.Join(";", a.Enemy), Is.EqualTo(string.Join(";", b.Enemy))); Assert.That(a.Enemy.All(id => Array.IndexOf(BattleSession.AllIds, id) >= 0), Is.True); }
    }
    [Test] public void LaunchedProjectileSurvivesShooterDeathAndDefersResult()
    {
        var gun = Unit("U03"); gun.hp = 1; gun.damage = 100; gun.speed = 0; gun.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 }, new SkillParameter { field = "projectileSpeed", value = 1 } };
        var killer = Unit("U01"); killer.hp = 10; killer.damage = 10; killer.speed = 0; killer.range = 3; killer.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 } };
        var s = new BattleSim(new[] { new UnitSpawn(gun, 0, 0, -1), new UnitSpawn(killer, 1, 0, 1) }, 7);
        s.Step(); Assert.That(s.GetUnit(0).Alive, Is.False); Assert.That(s.PendingProjectileCount, Is.EqualTo(1)); Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.Running));
        Run(s); Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.MutualDestruction)); Assert.That(s.EndTick, Is.EqualTo(61));
    }
    [Test] public void ProjectileAgainstDeadTargetMisses()
    {
        var gun = Unit("U03"); gun.speed = 0; gun.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 } }; var blade = Unit("U01"); blade.damage = 100; blade.speed = 0; blade.range = 3; blade.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 } };
        var victim = Unit("U02"); victim.hp = 1; victim.speed = 0;
        var s = new BattleSim(new[] { new UnitSpawn(gun, 0, 0, -1), new UnitSpawn(blade, 0, 1, -1), new UnitSpawn(victim, 1, 0, 1) }, 3); Run(s);
        Assert.That(s.Events.Any(e => e.Kind == "Miss"), Is.True); Assert.That(s.EffectiveDamageLeft, Is.EqualTo(1));
    }
    [Test] public void BombDetonatesOnceGroundOnlyNoFriendlyDamageOrSelfCredit()
    {
        var bomb = Unit("U06"); bomb.speed = 0; var victim = Unit("U01"); victim.radius = 0.18f; victim.speed = 0; victim.targets = TargetMask.None;
        var friend = Unit("U02"); friend.speed = 0; friend.targets = TargetMask.None; var air = victim.Copy(); air.unitId = "U15"; air.layer = MovementLayer.Air;
        var s = new BattleSim(new[] { new UnitSpawn(bomb, 0, 0, 0), new UnitSpawn(friend, 0, 0, -0.62f), new UnitSpawn(victim, 1, 0, 0.36f), new UnitSpawn(victim, 1, 0, 0.72f), new UnitSpawn(victim, 1, 0, 1.08f), new UnitSpawn(air, 1, 0, 0.36f) }, 1);
        for (var i = 0; i < 8; i++) s.Step(); Assert.That(s.Events.Count(e => e.Kind == "SelfDestruct"), Is.EqualTo(1)); Assert.That(s.GetUnit(0).Alive, Is.False);
        Assert.That(s.GetUnit(1).Hp, Is.EqualTo(friend.hp)); Assert.That(s.GetUnit(5).Hp, Is.EqualTo(air.hp)); Assert.That(s.GetUnit(2).Hp, Is.EqualTo(15)); Assert.That(s.GetUnit(4).Hp, Is.EqualTo(15)); Assert.That(s.EffectiveDamageLeft, Is.EqualTo(195)); Assert.That(s.EffectiveDamageRight, Is.Zero);
    }
    [Test] public void KilledBombCannotExplode()
    {
        var bomb = Unit("U06"); var killer = Unit("U01"); killer.damage = 100; killer.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 } };
        var s = new BattleSim(new[] { new UnitSpawn(bomb, 0, 0, 0), new UnitSpawn(killer, 1, 0, 0.38f) }, 1); Run(s); Assert.That(s.Events.Any(e => e.Kind == "Area"), Is.False);
    }
    [Test] public void MortarFixedLandingCanMissMovingTarget()
    {
        var mortar = Unit("U08"); mortar.speed = 0; mortar.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 }, new SkillParameter { field = "minRange", value = 1.5f }, new SkillParameter { field = "flightTime", value = 1 } };
        var runner = Unit("U01"); runner.speed = 6; runner.targets = TargetMask.None;
        var s = new BattleSim(new[] { new UnitSpawn(mortar, 0, 0, -4), new UnitSpawn(runner, 1, 0, 1) }, 1);
        for (var i = 0; i < 32; i++) s.Step(); var area = s.Events.First(e => e.Kind == "Area"); Assert.That(area.X, Is.EqualTo(0.8f).Within(0.001)); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(runner.hp)); Assert.That(s.GetUnit(0).X, Is.EqualTo(-4));
    }
    [Test] public void MortarCannotShootInsideMinimumRange()
    {
        var mortar = Unit("U08"); mortar.speed = 0; var victim = Unit("U01"); victim.speed = 0; victim.targets = TargetMask.None;
        var s = new BattleSim(new[] { new UnitSpawn(mortar, 0, 0, 0), new UnitSpawn(victim, 1, 0, 1) }, 1); Run(s); Assert.That(s.Events.Any(e => e.Kind == "MortarLaunch"), Is.False); Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.Stalemate));
    }
    [Test] public void ArmedBombCannotCancelWhenTargetLeavesRange()
    {
        var bomb = Unit("U06"); bomb.range = 3; var runner = Unit("U01"); runner.speed = 60; runner.targets = TargetMask.None;
        var s = new BattleSim(new[] { new UnitSpawn(bomb, 0, 0, 0), new UnitSpawn(runner, 1, 1, 0) }, 1);
        for (var i = 0; i < 8; i++) s.Step(); Assert.That(s.Events.Count(e => e.Kind == "SelfDestruct"), Is.EqualTo(1)); Assert.That(s.GetUnit(0).X, Is.EqualTo(0)); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(runner.hp));
    }
    [Test] public void EndDrainWaitsForSlowProjectileBeyondTwoSeconds()
    {
        var gun = Unit("U03"); gun.hp = 1; gun.speed = 0; gun.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 }, new SkillParameter { field = "projectileSpeed", value = 0.1f } };
        var killer = Unit("U01"); killer.range = 3; killer.speed = 0; killer.skillParameters = new[] { new SkillParameter { field = "windup", value = 0 } };
        var s = new BattleSim(new[] { new UnitSpawn(gun, 0, 0, -1), new UnitSpawn(killer, 1, 0, 1) }, 1); Run(s); Assert.That(s.Outcome, Is.EqualTo(BattleOutcome.RightWin)); Assert.That(s.EndTick, Is.EqualTo(601));
    }
    [Test] public void RangedUnitsCanDrawAfterBothLethalProjectilesArrive()
    {
        var left=Unit("U03"); left.hp=7; left.speed=0; left.skillParameters=new[]{new SkillParameter{field="windup",value=0},new SkillParameter{field="projectileSpeed",value=12}};
        var right=left.Copy();right.unitId="RIGHT";right.skillParameters=new[]{new SkillParameter{field="windup",value=0},new SkillParameter{field="projectileSpeed",value=0.5f}};
        var sim=new BattleSim(new[]{new UnitSpawn(left,0,0,-1),new UnitSpawn(right,1,0,1)},7);
        for(int i=0;i<10;i++)sim.Step(); Assert.That(sim.AliveCount(1),Is.Zero); Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.Running));
        Run(sim);Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.MutualDestruction));Assert.That(sim.AliveCount(0),Is.Zero);Assert.That(sim.PendingProjectileCount,Is.Zero);
    }

    [Test] public void MixedTwentyUnitRosterConvergesWithoutLaneStalemates()
    {
        var data=Data();
        for(int seed=1001;seed<=1010;seed++)
        {
            var session=new BattleSession(data,seed);session.Begin();
            foreach(var unit in data) for(int count=0;count<3;count++)session.Add(unit.unitId);
            var spawns=session.Formation(false);spawns.AddRange(session.Formation(true));
            var sim=new BattleSim(spawns,session.CombatSeed,false);Run(sim);
            Assert.That(sim.Outcome,Is.Not.EqualTo(BattleOutcome.Stalemate),"Seed "+seed);
            Assert.That(sim.Outcome,Is.Not.EqualTo(BattleOutcome.Timeout),"Seed "+seed);
            Assert.That(sim.Outcome==BattleOutcome.NoTargets || Math.Min(sim.AliveCount(0),sim.AliveCount(1))==0,Is.True,"Seed "+seed);
        }
    }

    [Test] public void FlybladeCanReachEndpointWhenOnlyOpponentCanAttack()
    {
        var flyer=Unit("U15");var ground=Unit("U17");ground.speed=0;ground.range=0.01f;ground.damage=1;
        var sim=new BattleSim(new[]{new UnitSpawn(flyer,0,0,-6),new UnitSpawn(ground,1,0,6)},42);
        Run(sim);Assert.That(sim.GetUnit(0).X,Is.EqualTo(8).Within(0.001f));
        Assert.That(sim.Events.Any(e=>e.Kind=="Hit"&&e.SourceId==0),Is.False);
        Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.Stalemate));
    }
    [Test] public void FlybladeAndGroundOnlyUnitsDrawImmediatelyWithoutTargets()
    {
        var sim=new BattleSim(new[]{new UnitSpawn(Unit("U15"),0,0,-6),new UnitSpawn(Unit("U01"),1,0,6)},42);
        Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.NoTargets));Assert.That(sim.EndTick,Is.Zero);
        Assert.That(sim.AliveCount(0),Is.EqualTo(1));Assert.That(sim.AliveCount(1),Is.EqualTo(1));
    }
    [Test] public void OnlyOneSideUnableToAttackDoesNotCauseNoTargetsDraw()
    {
        var sim=new BattleSim(new[]{new UnitSpawn(Unit("U15"),0,0,-6),new UnitSpawn(Unit("U17"),1,5,6)},42);
        Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.Running));Run(sim);Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.RightWin));
    }
    [Test] public void LastTargetDeathCreatesNoTargetsDrawAfterProjectileDrain()
    {
        var gun=Unit("U17");gun.speed=0;gun.skillParameters=new[]{new SkillParameter{field="windup",value=0},new SkillParameter{field="projectileSpeed",value=1}};
        var flyer=Unit("U15");flyer.speed=0;flyer.targets=TargetMask.None;flyer.hp=1;
        var killer=Unit("U03");killer.speed=0;killer.damage=100;killer.delivery=AttackDelivery.Melee;killer.targets=TargetMask.Air;killer.skillParameters=new[]{new SkillParameter{field="windup",value=0}};
        var passive=Unit("U01");passive.speed=0;passive.targets=TargetMask.None;
        var sim=new BattleSim(new[]{new UnitSpawn(gun,0,0,-1),new UnitSpawn(killer,0,1,-1),new UnitSpawn(flyer,1,0,1),new UnitSpawn(passive,1,5,6)},42);
        sim.Step();Assert.That(sim.GetUnit(2).Alive,Is.False);Assert.That(sim.PendingProjectileCount,Is.GreaterThan(0));
        Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.Running));Run(sim);Assert.That(sim.Outcome,Is.EqualTo(BattleOutcome.NoTargets));
        Assert.That(sim.PendingProjectileCount,Is.Zero);Assert.That(sim.AliveCount(0),Is.EqualTo(2));Assert.That(sim.AliveCount(1),Is.EqualTo(1));
    }
    [Test] public void FlybladeEngagesAllAirTypesAcrossEveryLaneWithoutOverlapping()
    {
        foreach(var id in new[]{"U14","U15","U16"}) for(int lane=0;lane<6;lane++)
        {
            var sim=new BattleSim(new[]{new UnitSpawn(Unit("U15"),0,0,-6),new UnitSpawn(Unit(id),1,lane,6)},42);
            while(sim.Outcome==BattleOutcome.Running && sim.Tick<3601)
            {
                sim.Step();var a=sim.GetUnit(0);var b=sim.GetUnit(1);
                if(a.Alive&&b.Alive) Assert.That(Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)),Is.GreaterThanOrEqualTo(a.Radius+b.Radius-0.001f),id+" lane"+lane);
            }
            Assert.That(sim.Events.Any(e=>e.Kind=="Hit"&&e.SourceId==0),Is.True,id+" lane"+lane);
            Assert.That(Math.Min(sim.AliveCount(0),sim.AliveCount(1)),Is.Zero,id+" lane"+lane);
        }
    }

}

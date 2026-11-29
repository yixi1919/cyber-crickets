using System;
using System.IO;
using System.Linq;
using CyberCrickets.Battle;
using NUnit.Framework;

public sealed class BattleSkillTests
{
    private static UnitParameters U(string id)
    {
        var u = UnitCsvReader.Read(File.ReadAllText("Assets/GameData/Battle/units.csv"), File.ReadAllText("Assets/GameData/Battle/skills.csv")).Single(x => x.unitId == id);
        u.speed = 0; u.skillParameters = u.skillParameters.Select(x => new SkillParameter { field = x.field, value = x.field == "windup" ? 0 : x.value }).ToArray(); return u;
    }
    private static UnitParameters Passive(string id = "U01") { var u = U(id); u.hp = 100; u.armor = 0; u.targets = TargetMask.None; return u; }
    // Keep an eligible opposing attacker in healing fixtures so the new no-target rule does not end combat before healing.
    private static UnitParameters DistantEnemy() { var enemy=Passive(); enemy.unitId="DISTANT_ENEMY"; enemy.targets=TargetMask.Ground; return enemy; }
    [Test] public void ChainHasThreeDistinctHitsWithIndependentAttenuation()
    {
        var chain = U("U10"); var a = Passive(); var air = Passive("U15");
        var s = new BattleSim(new[] { new UnitSpawn(chain, 0, 0, 0), new UnitSpawn(a, 1, 0, 1), new UnitSpawn(air, 1, 0, 1.5f), new UnitSpawn(a, 1, 0, 2) }, 1); s.Step();
        Assert.That(s.GetUnit(1).Hp, Is.EqualTo(84)); Assert.That(s.GetUnit(2).Hp, Is.EqualTo(90.4f).Within(0.001)); Assert.That(s.GetUnit(3).Hp, Is.EqualTo(94.24f).Within(0.001)); Assert.That(s.Events.Count(e => e.Kind == "Hit"), Is.EqualTo(3));
    }
    [Test] public void PierceHitsOnlyFirstThreeGroundTargets()
    {
        var spear = U("U18"); var a = Passive(); var air = Passive("U15");
        var s = new BattleSim(new[] { new UnitSpawn(spear, 0, 0, 0), new UnitSpawn(a, 1, 0, 1), new UnitSpawn(a, 1, 0, 1.5f), new UnitSpawn(a, 1, 0, 2), new UnitSpawn(a, 1, 0, 2.5f), new UnitSpawn(air, 1, 0, 1) }, 1); s.Step();
        Assert.That(s.GetUnit(1).Hp, Is.EqualTo(76)); Assert.That(s.GetUnit(2).Hp, Is.EqualTo(83.2f).Within(0.001)); Assert.That(s.GetUnit(3).Hp, Is.EqualTo(88)); Assert.That(s.GetUnit(4).Hp, Is.EqualTo(100)); Assert.That(s.GetUnit(5).Hp, Is.EqualTo(100));
    }
    [Test] public void ReflectIsTrueDamageAndCannotRecurse()
    {
        var turtle = U("U19"); var s = new BattleSim(new[] { new UnitSpawn(turtle, 0, 0, -0.32f), new UnitSpawn(turtle, 1, 0, 0.32f) }, 1); s.Step();
        Assert.That(s.Events.Count(e => e.Kind == "Reflect"), Is.EqualTo(2)); Assert.That(s.GetUnit(0).Hp, Is.EqualTo(213)); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(213));
    }
    [Test] public void HealingCannotPreventDamageToPreviouslyFullUnit()
    {
        var doctor = U("U12"); var friend = Passive(); var enemy = U("U03"); enemy.delivery = AttackDelivery.Melee; enemy.damage = 35;
        var s = new BattleSim(new[] { new UnitSpawn(doctor, 0, 1, 0), new UnitSpawn(friend, 0, 0, 0), new UnitSpawn(enemy, 1, 0, 0.4f) }, 1); s.Step(); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(65)); Assert.That(s.EffectiveHealingLeft, Is.Zero);
    }
    [Test] public void SameTickLethalDamageAndHealingCanSaveWoundedUnit()
    {
        var doctor = U("U12"); var friend = Passive(); var enemy = U("U03"); enemy.delivery = AttackDelivery.Melee; enemy.damage = 35;
        var s = new BattleSim(new[] { new UnitSpawn(doctor, 0, 1, 0), new UnitSpawn(friend, 0, 0, 0, 30), new UnitSpawn(enemy, 1, 0, 0.4f) }, 1); s.Step(); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(7)); Assert.That(s.EffectiveHealingLeft, Is.EqualTo(12)); Assert.That(s.EffectiveDamageRight, Is.EqualTo(23));
    }
    [Test] public void MultipleDoctorsCannotOverheal()
    {
        var doctor = U("U12"); var friend = Passive();
        var s = new BattleSim(new[] { new UnitSpawn(doctor, 0, 1, 0), new UnitSpawn(doctor, 0, 2, 0), new UnitSpawn(friend, 0, 0, 0, 95), new UnitSpawn(DistantEnemy(), 1, 0, 7) }, 1); s.Step(); Assert.That(s.GetUnit(2).Hp, Is.EqualTo(100)); Assert.That(s.EffectiveHealingLeft, Is.EqualTo(5));
    }
    [Test] public void DoctorChoosesLowestHpRatioBeforeDistance()
    {
        var doctor = U("U12"); var friend = Passive();
        var s = new BattleSim(new[] { new UnitSpawn(doctor, 0, 0, 0), new UnitSpawn(friend, 0, 1, 0, 50), new UnitSpawn(friend, 0, 2, 0, 20), new UnitSpawn(DistantEnemy(), 1, 0, 7) }, 1); s.Step(); Assert.That(s.GetUnit(0).TargetId, Is.EqualTo(2)); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(50)); Assert.That(s.GetUnit(2).Hp, Is.EqualTo(32));
    }
    [Test] public void AuraDoesNotStackOrAccelerateHealing()
    {
        var drum = U("U13"); var doctor = U("U12"); var friend = Passive();
        var s = new BattleSim(new[] { new UnitSpawn(drum, 0, 0, 0), new UnitSpawn(drum, 0, 0, -0.6f), new UnitSpawn(doctor, 0, 1, 0), new UnitSpawn(friend, 0, 2, 0, 10), new UnitSpawn(DistantEnemy(), 1, 0, 7) }, 1);
        for (var i = 0; i < 61; i++) s.Step(); Assert.That(s.GetUnit(2).AttackRate, Is.EqualTo(1.15f)); Assert.That(s.Events.Where(e => e.Kind == "Heal").Select(e => e.Tick), Is.EqualTo(new[] { 0, 30, 60 }));
    }
    [Test] public void AuraExcludesItsSourceAndEndsAfterSourceDeath()
    {
        var drum = U("U13"); drum.hp = 1; var friend = Passive(); var killer = U("U01"); killer.unitId = "KILLER";
        var s = new BattleSim(new[] { new UnitSpawn(drum, 0, 0, 0), new UnitSpawn(friend, 0, 1, 0), new UnitSpawn(killer, 1, 0, 0.48f) }, 1); s.Step(); Assert.That(s.GetUnit(0).AttackRate, Is.EqualTo(1)); Assert.That(s.GetUnit(1).AttackRate, Is.EqualTo(1.15f)); s.Step(); Assert.That(s.GetUnit(1).AttackRate, Is.EqualTo(1));
    }
    [Test] public void SlowDoesNotStackAndExpires()
    {
        var slow = U("U11"); slow.delivery = AttackDelivery.Melee; slow.period = 100; var friend = Passive(); friend.hp = 1000;
        var s = new BattleSim(new[] { new UnitSpawn(slow, 0, 0, 0), new UnitSpawn(slow, 0, 1, 0), new UnitSpawn(friend, 1, 0, 1.5f) }, 1); s.Step(); Assert.That(s.GetUnit(2).SlowFactor, Is.EqualTo(0.6f)); for (var i = 0; i < 61; i++) s.Step(); Assert.That(s.GetUnit(2).SlowFactor, Is.EqualTo(1));
    }
    [Test] public void SlowAffectsMovementFromFollowingTick()
    {
        var slow = U("U11"); slow.delivery = AttackDelivery.Melee; var runner = Passive(); runner.speed = 3;
        var s = new BattleSim(new[] { new UnitSpawn(slow, 0, 0, 0), new UnitSpawn(runner, 1, 0, 3) }, 1); s.Step(); var x = s.GetUnit(1).X; s.Step(); Assert.That(x - s.GetUnit(1).X, Is.EqualTo(0.06f).Within(0.001));
    }
    [Test] public void CorrosionDoesNotStackAndOnlyChangesNextTickDamage()
    {
        var moth = U("U14"); moth.delivery = AttackDelivery.Melee; moth.period = 100; var gun = U("U03"); gun.delivery = AttackDelivery.Melee; gun.period = 1f / 30; var target = Passive("U02"); target.armor = 5;
        var s = new BattleSim(new[] { new UnitSpawn(moth, 0, 0, 0), new UnitSpawn(moth, 0, 1, 0), new UnitSpawn(gun, 0, 0, 0), new UnitSpawn(target, 1, 0, 2) }, 1); s.Step(); Assert.That(s.GetUnit(3).Hp, Is.EqualTo(96)); Assert.That(s.GetUnit(3).ArmorReduction, Is.EqualTo(2)); s.Step(); Assert.That(s.GetUnit(3).Hp, Is.EqualTo(92));
    }
    [Test] public void CorrosionExpiresAfterThreeSeconds()
    {
        var moth = U("U14"); moth.delivery = AttackDelivery.Melee; moth.period = 100; var target = Passive("U02");
        var s = new BattleSim(new[] { new UnitSpawn(moth, 0, 0, 0), new UnitSpawn(target, 1, 0, 2) }, 1); s.Step(); Assert.That(s.GetUnit(1).ArmorReduction, Is.EqualTo(2)); for (var i = 0; i < 91; i++) s.Step(); Assert.That(s.GetUnit(1).ArmorReduction, Is.Zero);
    }
    [TestCase(30f, 36f)] [TestCase(30.01f, 18f)]
    public void ExecuteThresholdIsInclusive(float hp, float expected)
    {
        var hook = U("U20"); hook.delivery = AttackDelivery.Melee; var target = Passive();
        var s = new BattleSim(new[] { new UnitSpawn(hook, 0, 0, 0), new UnitSpawn(target, 1, 0, 1, hp) }, 1); s.Step(); Assert.That(s.Events.Single(e => e.Kind == "Hit").Amount, Is.EqualTo(expected));
    }
    [Test] public void FlameFiltersFriendsAndAir()
    {
        var flame = U("U07"); var target = Passive(); var air = Passive("U15");
        var s = new BattleSim(new[] { new UnitSpawn(flame, 0, 0, 0), new UnitSpawn(target, 0, 0, 0.5f), new UnitSpawn(target, 1, 0, 1), new UnitSpawn(target, 1, 0, 1.4f), new UnitSpawn(air, 1, 0, 1) }, 1); s.Step(); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(100)); Assert.That(s.GetUnit(2).Hp, Is.EqualTo(86)); Assert.That(s.GetUnit(3).Hp, Is.EqualTo(86)); Assert.That(s.GetUnit(4).Hp, Is.EqualTo(100));
    }
    [Test] public void BombingUsesTargetsCurrentPositionAtImpact()
    {
        var bird = U("U16"); var runner = Passive(); runner.speed = 2.4f;
        var s = new BattleSim(new[] { new UnitSpawn(bird, 0, 0, 0), new UnitSpawn(runner, 1, 0, 2) }, 1); for (var i = 0; i < 6; i++) s.Step(); Assert.That(s.Events.Single(e => e.Kind == "Area").X, Is.EqualTo(s.GetUnit(1).X).Within(0.001)); Assert.That(s.GetUnit(1).Hp, Is.EqualTo(72));
    }
    [Test] public void AllTwentyUnitsReplayExactlyTenTimes()
    {
        var data = UnitCsvReader.Read(File.ReadAllText("Assets/GameData/Battle/units.csv"), File.ReadAllText("Assets/GameData/Battle/skills.csv")); var spawns = FormationService.Build(data, 0); spawns.AddRange(FormationService.Build(data, 1)); string baseline = null;
        for (var trial = 0; trial < 10; trial++) { var s = new BattleSim(spawns, 1234); while (s.Outcome == BattleOutcome.Running) s.Step(); var result = s.ExportEventsCsv(); if (baseline == null) baseline = result; else Assert.That(result, Is.EqualTo(baseline)); }
    }
}

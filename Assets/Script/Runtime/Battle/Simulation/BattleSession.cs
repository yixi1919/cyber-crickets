using System;
using System.Collections.Generic;

namespace CyberCrickets.Battle
{
    public enum BattlePhase { Title, Preparing, Running, Result }
    public sealed class BattleSession
    {
        public static readonly string[] BasicIds = { "U01", "U02", "U03", "U04", "U06", "U08" };
        public static readonly string[] AllIds = { "U01", "U02", "U03", "U04", "U05", "U06", "U07", "U08", "U09", "U10", "U11", "U12", "U13", "U14", "U15", "U16", "U17", "U18", "U19", "U20" };
        private readonly Dictionary<string, UnitParameters> definitions = new Dictionary<string, UnitParameters>();
        private readonly List<string> selected = new List<string>(), enemy = new List<string>();
        public IReadOnlyList<string> Selected { get; }
        public IReadOnlyList<string> Enemy { get; }
        public BattlePhase Phase { get; private set; } = BattlePhase.Title;
        public BattleSim Simulation { get; private set; }
        public int RosterSeed { get; private set; }
        public int CombatSeed => unchecked(RosterSeed * 397 ^ 0x63A71);
        public string Template { get; private set; }
        public BattleSession(IEnumerable<UnitParameters> units, int seed)
        {
            foreach (var unit in units) { unit.Validate(); definitions.Add(unit.unitId, unit.Copy()); }
            foreach (var id in AllIds) if (!definitions.ContainsKey(id)) throw new ArgumentException("Missing unit " + id);
            Selected = selected.AsReadOnly(); Enemy = enemy.AsReadOnly(); RosterSeed = seed;
        }
        public void Begin() { if (Phase == BattlePhase.Title) GenerateEnemy(); }
        private void GenerateEnemy()
        {
            selected.Clear(); enemy.Clear(); Simulation = null;
            var random = new Random(RosterSeed); var template = random.Next(4);
            string[][] cores = { new[] { "U01", "U05", "U06" }, new[] { "U02", "U03", "U09" }, new[] { "U16", "U14", "U15" }, new[] { "U07", "U08", "U02" } };
            string[] names = { "近战群", "重甲远程", "空袭混编", "AOE 防线" }; Template = names[template];
            for (var attempt = 0; attempt < 20; attempt++)
            {
                enemy.Clear(); var count = random.Next(24, 61); var coreCount = (int)(count * (0.6 + random.NextDouble() * 0.2));
                var supports = 0; var canGround = false;
                for (var i = 0; i < count; i++)
                {
                    var id = i < coreCount ? cores[template][random.Next(cores[template].Length)] : AllIds[random.Next(AllIds.Length)];
                    enemy.Add(id); var unit = definitions[id];
                    if (unit.skill == SkillId.Heal || unit.skill == SkillId.Rally) supports++;
                    if (unit.damage > 0 && (unit.targets == TargetMask.Ground || unit.targets == TargetMask.Both)) canGround = true;
                }
                if (supports > count / 4 || !canGround) continue;
                for (var i = enemy.Count - 1; i > 0; i--) { var j = random.Next(i + 1); var swap = enemy[i]; enemy[i] = enemy[j]; enemy[j] = swap; }
                break;
            }
            if (enemy.Count == 0 || !HasGroundAttack() || SupportCount() > enemy.Count / 4)
            {
                enemy.Clear(); for (var i = 0; i < 12; i++) enemy.Add("U01"); for (var i = 0; i < 8; i++) enemy.Add("U03"); for (var i = 0; i < 4; i++) enemy.Add("U02"); Template += "（重试失败，使用固定回退）";
            }
            Phase = BattlePhase.Preparing;
        }
        public void Add(string id)
        {
            if (Phase != BattlePhase.Preparing) return;
            if (Array.IndexOf(AllIds, id) < 0) throw new ArgumentException("Unknown unit.");
            selected.Add(id);
        }
        public void Remove(string id) { if (Phase != BattlePhase.Preparing) return; var index = selected.LastIndexOf(id); if (index >= 0) selected.RemoveAt(index); }
        public void Undo() { if (Phase == BattlePhase.Preparing && selected.Count > 0) selected.RemoveAt(selected.Count - 1); }
        public void Clear() { if (Phase == BattlePhase.Preparing) selected.Clear(); }
        // Explicit experiment input; normal gameplay continues to use seeded enemy generation.
        public void SetExperimentEnemy(IEnumerable<string> sequence)
        {
            if (Phase != BattlePhase.Preparing) throw new InvalidOperationException("Experiment requires preparation.");
            var roster = new List<string>(sequence);
            foreach (var id in roster) if (!definitions.ContainsKey(id)) throw new ArgumentException("Unknown unit " + id);
            enemy.Clear(); enemy.AddRange(roster); Template = "性能实验";
        }
        public int Count(string id, bool opponents = false) { var count = 0; foreach (var value in opponents ? enemy : selected) if (value == id) count++; return count; }
        public long Power(bool opponents = false) { long power = 0; foreach (var id in opponents ? enemy : selected) power += definitions[id].EstimatedPower(); return power; }
        public List<UnitSpawn> Formation(bool opponents)
        {
            var sequence = new List<UnitParameters>(); foreach (var id in opponents ? enemy : selected) sequence.Add(definitions[id]);
            return FormationService.Build(sequence, opponents ? 1 : 0);
        }
        public bool StartBattle()
        {
            if (Phase != BattlePhase.Preparing || selected.Count == 0) return false;
            var spawns = Formation(false); spawns.AddRange(Formation(true)); Simulation = new BattleSim(spawns, CombatSeed); Phase = BattlePhase.Running; return true;
        }
        public void Step() { if (Phase != BattlePhase.Running) return; Simulation.Step(); if (Simulation.Outcome != BattleOutcome.Running) Phase = BattlePhase.Result; }
        public void Retry() { if (Phase != BattlePhase.Result) return; Phase = BattlePhase.Preparing; Simulation = null; }
        public void Next() { if (Phase != BattlePhase.Result) return; RosterSeed = unchecked(RosterSeed + 1); GenerateEnemy(); }
        private bool HasGroundAttack() { foreach (var id in enemy) if (definitions[id].damage > 0 && (definitions[id].targets == TargetMask.Ground || definitions[id].targets == TargetMask.Both)) return true; return false; }
        private int SupportCount() { var count = 0; foreach (var id in enemy) if (definitions[id].skill == SkillId.Heal || definitions[id].skill == SkillId.Rally) count++; return count; }
    }
}

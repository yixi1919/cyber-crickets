using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using CyberCrickets.Battle;
using UnityEditor;
using UnityEngine;

// One experiment per editor update keeps the editor responsive. Reports include every trial.
public static class BattleValidationRunner
{
    [Serializable] public sealed class Trial
    {
        public string test, outcome, parametersHash;
        public string[] left, right;
        public int seed, tick, aliveLeft, aliveRight;
        public bool mirrored, candidateWon;
        public long candidatePower, opponentPower;
        public float damageLeft, damageRight, healingLeft, healingRight;
    }
    [Serializable] public sealed class Perf
    {
        public int units, samples, alive;
        public double medianMilliseconds, p95Milliseconds;
        public long allocatedBytes;
    }
    [Serializable] public sealed class Report
    {
        public string version, utc, cpu, gpu, unity;
        public List<Trial> trials = new List<Trial>();
        public List<Perf> simulationPerformance = new List<Perf>();
    }
    private sealed class Case { public string Name; public string[] Left, Right; }
    private static List<UnitParameters> units;
    private static Dictionary<string, UnitParameters> definitions;
    private static List<Case> cases;
    private static Report report;
    private static int trialIndex;
    public static string Status { get; private set; } = "Idle";
    private static readonly string Folder = "Reports/Phase5-7";
    private static string[] R(params string[] groups)
    {
        var result = new List<string>();
        foreach (var g in groups) { var p = g.Split(':'); for (var i = 0; i < int.Parse(p[1]); i++) result.Add(p[0]); }
        return result.ToArray();
    }
    [MenuItem("Cyber Crickets/5 Run balance and simulation performance experiments")]
    public static void Begin()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        EditorApplication.update -= Advance;
        units = UnitCsvReader.Read(File.ReadAllText("Assets/GameData/Battle/units.csv"), File.ReadAllText("Assets/GameData/Battle/skills.csv")).ToList();
        definitions = units.ToDictionary(x => x.unitId);
        report = new Report { version = BattleSim.BuildVersion, utc = DateTime.UtcNow.ToString("o"), cpu = SystemInfo.processorType, gpu = SystemInfo.graphicsDeviceName, unity = Application.unityVersion };
        cases = new List<Case> {
            new Case{Name="T01 Mirror knives",Left=R("U01:24"),Right=R("U01:24")},
            new Case{Name="T02 Needles vs heavy",Left=R("U03:24"),Right=R("U02:24")},
            new Case{Name="T03 Drill vs heavy",Left=R("U04:18"),Right=R("U02:24")},
            new Case{Name="T04 Bomb vs knives",Left=R("U06:12"),Right=R("U01:48")},
            new Case{Name="T05 Flame vs knives",Left=R("U07:6"),Right=R("U01:48")},
            new Case{Name="T06 Mortar vs needles",Left=R("U08:6"),Right=R("U03:36")},
            new Case{Name="T07 Air bombing vs knives",Left=R("U16:6"),Right=R("U01:48")},
            new Case{Name="T08 Anti air vs bombing",Left=R("U17:12"),Right=R("U16:18")},
            new Case{Name="T09 Air hunter vs corrosion",Left=R("U15:12"),Right=R("U14:18")},
            new Case{Name="T10 Heavy heal needles vs flame knives",Left=R("U02:6","U03:12","U12:6"),Right=R("U01:24","U07:6")},
            new Case{Name="T11 Corrosion needles vs heavy",Left=R("U14:6","U03:18"),Right=R("U02:24")},
            new Case{Name="T12 Air only vs knives",Left=R("U15:12"),Right=R("U01:24")},
            new Case{Name="T13a Heavy front",Left=R("U02:6","U03:18"),Right=R("U01:24","U07:6")},
            new Case{Name="T13b Heavy rear",Left=R("U03:18","U02:6"),Right=R("U01:24","U07:6")},
            new Case{Name="T14 Reflect vs hunter",Left=R("U19:12"),Right=R("U05:24")},
            new Case{Name="T15 Pierce vs heavy",Left=R("U18:12"),Right=R("U02:24")},
            new Case{Name="T16 Execute mortar vs heavy heal",Left=R("U20:12","U08:6"),Right=R("U02:18","U12:6")}
        };
        trialIndex = 0; Status = "Running 0/340"; EditorApplication.update += Advance;
    }
    private static Trial Run(Case c, int index)
    {
        var mirror = index >= 10;
        var left = mirror ? c.Right : c.Left; var right = mirror ? c.Left : c.Right;
        var spawns = FormationService.Build(left.Select(x => definitions[x]).ToArray(), 0);
        spawns.AddRange(FormationService.Build(right.Select(x => definitions[x]).ToArray(), 1));
        var seed = 51000 + index;
        var sim = new BattleSim(spawns, seed, false);
        while (sim.Outcome == BattleOutcome.Running && sim.Tick < 3700) sim.Step();
        return new Trial { test=c.Name, left=left, right=right, mirrored=mirror, seed=seed, outcome=sim.Outcome.ToString(), parametersHash=sim.ParametersHash,
            candidateWon=sim.Outcome==(mirror?BattleOutcome.RightWin:BattleOutcome.LeftWin), candidatePower=c.Left.Sum(x=>(long)definitions[x].EstimatedPower()), opponentPower=c.Right.Sum(x=>(long)definitions[x].EstimatedPower()),
            tick=sim.EndTick, aliveLeft=sim.AliveCount(0), aliveRight=sim.AliveCount(1), damageLeft=sim.EffectiveDamageLeft, damageRight=sim.EffectiveDamageRight, healingLeft=sim.EffectiveHealingLeft, healingRight=sim.EffectiveHealingRight };
    }
    private static void Advance()
    {
        try {
            if (trialIndex < cases.Count * 20) { report.trials.Add(Run(cases[trialIndex/20], trialIndex%20)); trialIndex++; Status="Running "+trialIndex+"/"+(cases.Count*20); return; }
            EditorApplication.update -= Advance;
            report.simulationPerformance.Add(Measure(500)); report.simulationPerformance.Add(Measure(1000));
            Directory.CreateDirectory(Folder); File.WriteAllText(Folder+"/experiments.json", JsonUtility.ToJson(report,true));
            var md=new StringBuilder("# 第五至七阶段实测\n\n版本 "+report.version+"；"+report.utc+"；Unity "+report.unity+"\n\nCPU："+report.cpu+"；GPU："+report.gpu+"\n\n每组 20 场，10 正向、10 镜像，种子 51000–51019。各阵容顺序、参数哈希、结局及伤害/治疗见 experiments.json。镜像交换阵营，胜率按候选阵容计。\n\n|实验|战力比|胜场/20|结局分布|\n|---|---:|---:|---|\n");
            var accepted=0;
            foreach(var group in report.trials.GroupBy(x=>x.test)) { var first=group.First(); var ratio=(double)first.candidatePower/first.opponentPower; var wins=group.Count(x=>x.candidateWon); if(ratio<=.85&&wins>=14)accepted++; md.AppendLine("|"+group.Key+"|"+ratio.ToString("F3")+"|"+wins+"|"+string.Join(", ",group.GroupBy(x=>x.outcome).Select(x=>x.Key+":"+x.Count()))+"|"); }
            md.AppendLine("\n战力不超过对手 85%、镜像合计胜率至少 70% 的组数："+accepted+"。未达标的候选阵容保留原始结果；本轮未改动工作簿数值。\n\n## 纯模拟性能\n\n预热 120 tick，计时 600 tick，关闭事件记录；19 种非自爆兵种轮换，双方共 500/1000 单位，HP 提高到 1000000 保持负载。构造与统计排序不计入 Step；这是逻辑压力实验，不代表真实对局或渲染 FPS。\n\n|单位|存活|Step 中位 ms|P95 ms|计时段线程分配 bytes|\n|---:|---:|---:|---:|---:|");
            foreach(var p in report.simulationPerformance)md.AppendLine("|"+p.units+"|"+p.alive+"|"+p.medianMilliseconds.ToString("F3")+"|"+p.p95Milliseconds.ToString("F3")+"|"+p.allocatedBytes+"|");
            File.WriteAllText(Folder+"/Validation.md",md.ToString()); Status="Complete: "+accepted+" counter cases passed"; UnityEngine.Debug.Log(Status);
        } catch(Exception e) { EditorApplication.update-=Advance; Status="Failed: "+e; UnityEngine.Debug.LogException(e); }
    }
    private static Perf Measure(int count)
    {
        var profile=units.Where(x=>x.skill!=SkillId.SelfDestruct).Select(x=>x.Copy()).ToArray(); foreach(var u in profile)u.hp=1000000;
        var sequence=Enumerable.Range(0,count/2).Select(i=>profile[i%profile.Length]).ToArray();
        var spawns=FormationService.Build(sequence,0);spawns.AddRange(FormationService.Build(sequence,1)); var sim=new BattleSim(spawns,7717,false);
        for(var i=0;i<120;i++)sim.Step(); var times=new double[600]; var allocated=GC.GetAllocatedBytesForCurrentThread();
        for(var i=0;i<times.Length;i++){var start=Stopwatch.GetTimestamp();sim.Step();times[i]=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;}
        allocated=GC.GetAllocatedBytesForCurrentThread()-allocated; Array.Sort(times);
        return new Perf{units=count,samples=times.Length,alive=sim.AliveCount(0)+sim.AliveCount(1),medianMilliseconds=times[times.Length/2],p95Milliseconds=times[(int)(times.Length*.95)],allocatedBytes=allocated};
    }
}

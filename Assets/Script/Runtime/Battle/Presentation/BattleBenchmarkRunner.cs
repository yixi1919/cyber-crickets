using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace CyberCrickets.Battle
{
    // Opt-in standalone experiment with the actual arena renderer and effects enabled.
    public sealed class BattleBenchmarkRunner : MonoBehaviour
    {
        [Serializable] private sealed class Report
        {
            public string version, utc, cpu, gpu, unity;
            public int units, frames, aliveMin, aliveMax, width, height, unitViews, effectObjects, endTick;
            public double measuredSeconds, fps, frameMedianMilliseconds, frameP95Milliseconds, lastStepP95Milliseconds;
            public long memoryStartBytes, memoryEndBytes;
        }
        private BattleArenaController arena;
        private readonly List<double> frames = new List<double>(20000), steps = new List<double>(20000);
        private string path;
        private int count, minAlive = int.MaxValue, maxAlive;
        private double started, previous, warmEnd, seconds = 20;
        private long memoryStart;
        public static void AttachIfRequested(BattleArenaController controller)
        {
            var args = Environment.GetCommandLineArgs(); if (Array.IndexOf(args, "-benchmark") < 0) return;
            var runner = controller.gameObject.AddComponent<BattleBenchmarkRunner>(); runner.arena = controller;
            runner.count = int.Parse(Argument(args, "-units", "500")); runner.seconds = double.Parse(Argument(args, "-seconds", "20"), System.Globalization.CultureInfo.InvariantCulture);
            runner.path = Argument(args, "-report", Path.Combine(Application.persistentDataPath, "benchmark.json"));
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Application.runInBackground = true;
            controller.ConfigureBenchmark(runner.count); runner.warmEnd = Time.realtimeSinceStartupAsDouble + 5;
        }
        private static string Argument(string[] args, string key, string fallback) { var i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        private void LateUpdate()
        {
            var now = Time.realtimeSinceStartupAsDouble;
            if (now < warmEnd) return;
            if (started == 0) { started = previous = now; memoryStart = Profiler.GetTotalAllocatedMemoryLong(); return; }
            frames.Add((now - previous) * 1000); previous = now; steps.Add(arena.LastLogicStepMilliseconds);
            var s = arena.Session.Simulation; var alive = s.AliveCount(0) + s.AliveCount(1); minAlive = Math.Min(minAlive, alive); maxAlive = Math.Max(maxAlive, alive);
            if (now - started < seconds) return;
            frames.Sort(); steps.Sort();
            var report = new Report { version=BattleSim.BuildVersion, utc=DateTime.UtcNow.ToString("o"), cpu=SystemInfo.processorType, gpu=SystemInfo.graphicsDeviceName, unity=Application.unityVersion,
                units=count,frames=frames.Count,aliveMin=minAlive,aliveMax=maxAlive,width=Screen.width,height=Screen.height,unitViews=arena.PooledUnitViews,effectObjects=arena.PooledEffects,endTick=s.Tick,
                measuredSeconds=now-started,fps=frames.Count/(now-started),frameMedianMilliseconds=frames[frames.Count/2],frameP95Milliseconds=frames[(int)(frames.Count*.95)],lastStepP95Milliseconds=steps[(int)(steps.Count*.95)],
                memoryStartBytes=memoryStart,memoryEndBytes=Profiler.GetTotalAllocatedMemoryLong() };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))); File.WriteAllText(path,JsonUtility.ToJson(report,true));
            Debug.Log("Benchmark report: "+path); enabled=false; if (!Application.isEditor) Application.Quit();
        }
    }
}

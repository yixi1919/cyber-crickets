using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace CyberCrickets.Battle
{
    public sealed class BattleSandboxController : MonoBehaviour
    {
        [SerializeField] private UnitCatalog catalog;
        [SerializeField] private Sprite allyRing, enemyRing;
        [SerializeField, Min(1)] private int leftCount = 12, rightCount = 12;
        [SerializeField] private int seed = 1001;
        private BattleSim simulation;
        private readonly List<Transform> views = new List<Transform>();
        private readonly List<Vector3> previous = new List<Vector3>();
        private double accumulator;
        private float speed = 1;
        private bool paused, speedLimited;
        private string message = "";
        private Material laneMaterial;
        private void OnDestroy() { if (laneMaterial != null) Destroy(laneMaterial); }
        public BattleSim Simulation => simulation;
        public void Configure(UnitCatalog data, Sprite leftRing, Sprite rightRing)
        { catalog = data; allyRing = leftRing; enemyRing = rightRing; }

        private void Start() { CreateLanes(); Restart(); }
        private void OnDisable() { if (GameBootstrap.Instance != null) GameBootstrap.Instance.Pause.SetPaused(this, false); }
        public void Restart()
        {
            foreach (var view in views) if (view != null) Destroy(view.gameObject);
            views.Clear(); previous.Clear(); accumulator = 0; message = "";
            if (catalog == null) { message = "Missing UnitCatalog. Run Cyber Crickets > Import unit CSV tables."; return; }
            var definition = catalog.Get("U01");
            var left = new List<UnitParameters>(); var right = new List<UnitParameters>();
            for (var i = 0; i < leftCount; i++) left.Add(definition.CreateRuntimeParameters());
            for (var i = 0; i < rightCount; i++) right.Add(definition.CreateRuntimeParameters());
            var spawns = FormationService.Build(left, 0); spawns.AddRange(FormationService.Build(right, 1));
            simulation = new BattleSim(spawns, seed);
            for (var i = 0; i < simulation.UnitCount; i++)
            {
                var unit = simulation.GetUnit(i); var root = new GameObject("Unit_" + unit.Id).transform; root.SetParent(transform, false);
                root.position = new Vector3(unit.X, unit.Y, 0);
                var body = new GameObject("Body").AddComponent<SpriteRenderer>(); body.transform.SetParent(root, false);
                body.sprite = definition.sprite; body.flipX = unit.Side == 1; body.sortingOrder = 10 - unit.Lane;
                body.transform.localScale = Vector3.one * 0.7f;
                var ring = new GameObject("Faction ring").AddComponent<SpriteRenderer>(); ring.transform.SetParent(root, false);
                ring.sprite = unit.Side == 0 ? allyRing : enemyRing; ring.sortingOrder = -5;
                ring.transform.localPosition = new Vector3(0, -0.04f, 0);
                if (ring.sprite != null) ring.transform.localScale = Vector3.one * (0.55f / ring.sprite.bounds.size.x);
                views.Add(root); previous.Add(root.position);
            }
            FitCamera();
        }
        private void Update()
        {
            if (simulation == null || paused || (GameBootstrap.Instance != null && GameBootstrap.Instance.Pause.IsPaused)) return;
            accumulator += Time.unscaledDeltaTime * speed;
            var steps = 0;
            while (accumulator >= BattleSim.StepSeconds && steps < 8 && simulation.Outcome == BattleOutcome.Running)
            {
                for (var i = 0; i < views.Count; i++) { var unit = simulation.GetUnit(i); previous[i] = new Vector3(unit.X, unit.Y, 0); }
                simulation.Step(); accumulator -= BattleSim.StepSeconds; steps++;
            }
            speedLimited = simulation.Outcome == BattleOutcome.Running && accumulator >= BattleSim.StepSeconds;
            var alpha = (float)Math.Min(1, accumulator / BattleSim.StepSeconds);
            for (var i = 0; i < views.Count; i++)
            {
                var unit = simulation.GetUnit(i); views[i].gameObject.SetActive(unit.Alive);
                views[i].position = Vector3.Lerp(previous[i], new Vector3(unit.X, unit.Y, 0), alpha);
            }
        }
        private void SetPaused(bool value)
        { paused = value; if (GameBootstrap.Instance != null) GameBootstrap.Instance.Pause.SetPaused(this, value); }
        private void FitCamera()
        {
            var camera = Camera.main; if (camera == null) return;
            var min = -7f; var max = 7f;
            for (var i = 0; i < simulation.UnitCount; i++) { var x = simulation.GetUnit(i).X; min = Mathf.Min(min, x - 1); max = Mathf.Max(max, x + 1); }
            camera.transform.position = new Vector3((min + max) / 2, 3, -10);
            camera.orthographicSize = Mathf.Max(4.8f, (max - min) / (2 * camera.aspect));
        }
        private void CreateLanes()
        {
            var shader = Shader.Find("Sprites/Default"); var material = laneMaterial = new Material(shader);
            for (var lane = 0; lane < 6; lane++)
            {
                var line = new GameObject("Lane_" + lane).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false);
                line.sharedMaterial = material; line.startColor = line.endColor = new Color(0.22f, 0.29f, 0.34f);
                line.startWidth = line.endWidth = 0.015f; line.sortingOrder = -20; line.positionCount = 2;
                line.SetPosition(0, new Vector3(-50, lane * 1.2f - 0.08f, 0)); line.SetPosition(1, new Vector3(50, lane * 1.2f - 0.08f, 0));
            }
        }
        private void OnGUI()
        {
            GUI.Box(new Rect(12, 12, 660, 155), "Phase 2 - six-lane melee sandbox");
            if (simulation == null) { GUI.Label(new Rect(24, 48, 640, 30), message); return; }
            GUI.Label(new Rect(24, 38, 640, 25), "Left " + simulation.AliveCount(0) + " / " + leftCount + "    Right " + simulation.AliveCount(1) + " / " + rightCount +
                "    Tick " + simulation.Tick + "    " + simulation.Outcome);
            if (GUI.Button(new Rect(24, 68, 110, 28), paused ? "Resume" : "Pause")) SetPaused(!paused);
            if (GUI.Button(new Rect(142, 68, 110, 28), "Same seed retry")) Restart();
            if (GUI.Button(new Rect(260, 68, 70, 28), "1x")) speed = 1;
            if (GUI.Button(new Rect(338, 68, 70, 28), "2x")) speed = 2;
            if (GUI.Button(new Rect(416, 68, 70, 28), "4x")) speed = 4;
            if (GUI.Button(new Rect(494, 68, 150, 28), "Export battle log")) ExportLog();
            GUI.Label(new Rect(24, 102, 620, 25), "Seed " + seed + "    " + BattleSim.BuildVersion + "    Hash " + simulation.ParametersHash.Substring(0, 12) +
                (speedLimited ? "    Simulation speed limited" : ""));
            GUI.Label(new Rect(24, 128, 630, 25), message);
        }
        private void ExportLog()
        {
            var folder = Path.Combine(Application.persistentDataPath, "battle-logs"); Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "battle-" + seed + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".csv");
            var metadata = "#seed=" + seed + ",build=" + BattleSim.BuildVersion + ",hash=" + simulation.ParametersHash +
                ",left=" + leftCount + ",right=" + rightCount + ",outcome=" + simulation.Outcome + ",endTick=" + simulation.EndTick + "\n";
            File.WriteAllText(path, metadata + simulation.ExportEventsCsv()); message = "Exported to persistentDataPath/battle-logs"; Debug.Log(path);
        }
    }
}

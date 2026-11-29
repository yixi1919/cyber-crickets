using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CyberCrickets.Battle
{
    public sealed class BattleArenaController : MonoBehaviour
    {
        [SerializeField] private UnitCatalog catalog;
        [SerializeField] private Sprite[] uiSprites, markerSprites;
        [SerializeField] private int initialSeed = 1001;
        [SerializeField] private bool startInPreparing = true;
        private readonly Dictionary<string, Sprite> skin = new Dictionary<string, Sprite>();
        private readonly List<UnitView> views = new List<UnitView>();
        private readonly List<UnitView> viewPool = new List<UnitView>();
        private readonly List<Effect> effects = new List<Effect>();
        private readonly Stack<Effect> effectPool = new Stack<Effect>();
        private readonly List<Text> counts = new List<Text>();
        private readonly List<Image> cards = new List<Image>();
        private readonly List<Sprite> cardPortraits = new List<Sprite>();
        private BattleSession session;
        private Camera battleCamera;
        private RectTransform canvas, title, preparing, hud, result;
        private Text powerText, enemyText, statusText, resultText, detailText, hintText;
        private Text unitPreviewTitle, unitPreviewText;
        private Button startButton, pauseButton;
        private Font font;
        private Material lineMaterial;
        private Sprite white;
        private LineRenderer selectionRange;
        private AudioSource feedbackAudio;
        private AudioClip clickSound, hitSound, boomSound;
        private float nextSoundTime;
        private double accumulator;
        private float speed = 1, visualTime;
        private int selectedUnit = -1;
        private bool paused, showNumbers = true, limited;
        private BattlePhase displayed;
        private float nextUiUpdate;
        public BattleSession Session => session;
        public int PooledUnitViews => viewPool.Count;
        public int PooledEffects => effectPool.Count + effects.Count;
        public double LastLogicStepMilliseconds { get; private set; }
        public static bool EnterPreparingOnLoad;
        public void Configure(UnitCatalog data, Sprite[] ui, Sprite[] markers) { catalog = data; uiSprites = ui; markerSprites = markers; }
        private sealed class UnitView
        {
            public Transform Root; public SpriteRenderer Body, Hp, Ring, Shadow, StatusA, StatusB; public GameObject Health;
            public Vector3 Previous; public float FlashUntil, AttackUntil, DeathAt = -1, BaseScale; public float LastX, LastY;
            public float AirOffset;
        }
        private sealed class Effect
        {
            public GameObject Root; public LineRenderer Line; public TextMesh Number;
            public Vector3 From, To; public float Start, Duration; public string Kind;
            public int TargetId = -1; public float Amount;
        }
        private void Start()
        {
            foreach (var s in uiSprites) if (s != null) skin[s.name] = s;
            foreach (var s in markerSprites) if (s != null) skin[s.name] = s;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 24);
            white = UnityEngine.Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            feedbackAudio = gameObject.AddComponent<AudioSource>(); feedbackAudio.playOnAwake = false;
            clickSound = MakeSound("Select", 780, 0.045f, false); hitSound = MakeSound("Hit", 180, 0.07f, false); boomSound = MakeSound("Explosion", 80, 0.18f, true);
            selectionRange = new GameObject("Selected unit range").AddComponent<LineRenderer>(); selectionRange.transform.SetParent(transform, false);
            selectionRange.sharedMaterial = lineMaterial; selectionRange.loop = true; selectionRange.positionCount = 48; selectionRange.startWidth = selectionRange.endWidth = 0.02f; selectionRange.sortingOrder = -5;
            selectionRange.startColor = selectionRange.endColor = new Color(0.3f, 0.8f, 0.9f, 0.5f); selectionRange.enabled = false;
            battleCamera = Camera.main;
            var backdrop = new GameObject("Backdrop Camera").AddComponent<Camera>(); backdrop.transform.SetParent(transform, false);
            backdrop.depth = battleCamera.depth - 1; backdrop.cullingMask = 0; backdrop.clearFlags = CameraClearFlags.SolidColor; backdrop.backgroundColor = battleCamera.backgroundColor;
            var data = new List<UnitParameters>(); foreach (var d in catalog.units) data.Add(d.CreateRuntimeParameters());
            session = new BattleSession(data, initialSeed);
            CreateLanes(); BuildUI(); if (startInPreparing || EnterPreparingOnLoad) { EnterPreparingOnLoad = false; session.Begin(); } RefreshPhase();
            BattleBenchmarkRunner.AttachIfRequested(this);
        }
        public void ConfigureBenchmark(int unitCount)
        {
            var data = new List<UnitParameters>(); var roster = new List<string>();
            foreach (var d in catalog.units) { var u = d.CreateRuntimeParameters(); u.hp = 1000000; data.Add(u); }
            for (var i = 0; i < unitCount / 2; i++) { var index = i % 19; roster.Add(BattleSession.AllIds[index < 5 ? index : index + 1]); }
            session = new BattleSession(data, 7717); session.Begin(); session.SetExperimentEnemy(roster);
            foreach (var id in roster) session.Add(id);
            StartBattle();
        }
        private Sprite Skin(string name) { return skin.TryGetValue(name, out var value) ? value : null; }
        private RectTransform Box(Transform parent, string name, float x, float y, float w, float h, string sprite = null, Color? color = null)
        {
            var node = new GameObject(name, typeof(RectTransform)); node.transform.SetParent(parent, false);
            var rect = (RectTransform)node.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
            if (sprite != null || color.HasValue)
            { var image = node.AddComponent<Image>(); image.sprite = Skin(sprite ?? ""); image.type = image.sprite != null && image.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple; image.color = color ?? Color.white; image.raycastTarget = false; }
            return rect;
        }
        private Text Label(Transform parent, string value, float x, float y, float w, float h, int size = 22, Color? color = null)
        {
            var rect = Box(parent, "Text", x, y, w, h); var text = rect.gameObject.AddComponent<Text>(); text.font = font; text.text = value;
            text.fontSize = size; text.color = color ?? new Color(0.88f, 0.94f, 0.97f); text.raycastTarget = false; text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate; return text;
        }
        private Button Action(Transform parent, string text, float x, float y, float w, float h, UnityEngine.Events.UnityAction callback, bool primary = false)
        {
            var rect = Box(parent, text, x, y, w, h, primary ? "Button_Primary" : "Button_Secondary");
            var image = rect.GetComponent<Image>(); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(() => { PlayFeedback(clickSound); callback(); });
            var palette = button.colors; palette.highlightedColor = new Color(0.7f, 1, 1); palette.pressedColor = new Color(0.4f, 0.75f, 0.85f); palette.disabledColor = new Color(0.3f, 0.4f, 0.45f); button.colors = palette;
            Label(rect, text, 10, 0, w - 20, h, 20).alignment = TextAnchor.MiddleCenter; return button;
        }
        private void BuildUI()
        {
            var root = new GameObject("Battle UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); root.transform.SetParent(transform, false);
            canvas = (RectTransform)root.transform; root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.GetComponent<Canvas>().sortingOrder = 20;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = 0.5f;
            title = Box(canvas, "Title", 0, 0, 1600, 900, null, new Color(0.025f, 0.045f, 0.065f, 0.98f));
            Label(title, "赛博斗蛐蛐", 180, 170, 1150, 120, 74);
            Label(title, "用阵容找到反制", 185, 300, 950, 70, 32, new Color(0.3f, 0.85f, 0.9f));
            Label(title, "六路布阵 · 自由追击 · 无预算限制 · 点击顺序决定前后排\n观察敌阵，尝试用更少估算战力取胜。", 185, 405, 1100, 100, 26);
            Action(title, "开始试验", 185, 570, 290, 70, BeginPreparing, true);
            Label(title, "二十种兵种 / 空地克制 · 支援协同 · 状态与范围伤害", 185, 760, 1100, 50, 22);
            preparing = Box(canvas, "Preparing", 0, 0, 1600, 900);
            Box(preparing, "Selection panel", 18, 18, 780, 862, "Panel_Preparing");
            Label(preparing, "准备阵容", 48, 35, 500, 45, 32);
            powerText = Label(preparing, "", 48, 86, 700, 65, 23);
            var viewport = Box(preparing, "Card viewport", 48, 175, 704, 530, null, new Color(0, 0, 0, 0.01f)); viewport.GetComponent<Image>().raycastTarget = true; viewport.gameObject.AddComponent<RectMask2D>();
            var content = Box(viewport, "Cards", 0, 0, 704, 2522);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
            var bar = Box(preparing, "Card scroll bar", 764, 175, 14, 530, null, new Color(0.08f, 0.13f, 0.16f));
            var handle = Box(bar, "Handle", 0, 0, 14, 140, null, new Color(0.18f, 0.75f, 0.82f)); handle.GetComponent<Image>().raycastTarget = true;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>(); scrollbar.handleRect = handle; scrollbar.targetGraphic = handle.GetComponent<Image>(); scrollbar.direction = Scrollbar.Direction.BottomToTop; scroll.verticalScrollbar = scrollbar;
            handle.offsetMin = handle.offsetMax = Vector2.zero;
            string[] roles = { "基准近战", "重甲前排", "双目标射手", "重甲克星", "轻甲猎手", "接触自爆", "近距喷焰", "固定落点炮击", "暴击狙击", "三段电链", "减速控制", "有效治疗", "攻速光环", "飞行减甲", "专用空战", "对地轰炸", "专用防空", "射线贯穿", "近战反伤", "残血处决" };
            for (var i = 0; i < BattleSession.AllIds.Length; i++)
            {
                var id = BattleSession.AllIds[i]; var d = catalog.Get(id); var p = d.parameters;
                var x = i % 3 * 236; var y = i / 3 * 362;
                var cardButton = Action(content, "", x, y, 226, 350, () => { session.Add(id); RefreshSelection(); ShowUnitPreview(id); });
                cardButton.name = "Card_" + id;
                cardButton.gameObject.AddComponent<BattleCardPreview>().Configure(this, id);
                var card = cardButton.GetComponent<Image>(); card.sprite = Skin("Card_Normal"); cards.Add(card);
                Label(card.transform, p.displayName, 22, 16, 182, 32, 23).alignment = TextAnchor.MiddleCenter;
                Label(card.transform, roles[i], 22, 49, 182, 26, 17, new Color(.46f,.84f,.9f)).alignment = TextAnchor.MiddleCenter;
                var portrait = Box(card.transform, "Portrait", 22, 78, 182, 84); portrait.pivot = new Vector2(.5f,.5f); portrait.anchoredPosition = new Vector2(113,-120);
                var art = portrait.gameObject.AddComponent<Image>(); var picture = BattleCardPortraits.Create(id,d.sprite); cardPortraits.Add(picture); art.sprite = picture; art.preserveAspect = true; art.raycastTarget = false;
                var stat = Label(card.transform, "战力 " + p.EstimatedPower() + "  ·  " + (p.layer == MovementLayer.Air ? "飞行" : "地面"), 22, 169, 182, 23, 17); stat.alignment = TextAnchor.MiddleCenter;
                Label(card.transform, "HP " + p.hp.ToString("0.#"), 22, 199, 89, 28, 19, new Color(.48f,.94f,.68f));
                Label(card.transform, "攻击 " + p.damage.ToString("0.#"), 116, 199, 88, 28, 19);
                Label(card.transform, CombatCaption(p), 22, 230, 182, 26, 18, p.delivery == AttackDelivery.Melee || p.skill == SkillId.SelfDestruct ? new Color(1,.78f,.43f) : new Color(.46f,.84f,.98f)).alignment = TextAnchor.MiddleCenter;
                Box(card.transform, "Target", 23, 259, 22, 22, p.skill == SkillId.Heal ? "Status_Heal" : "Target_" + p.targets);
                Label(card.transform, TargetCaption(p.targets), 51, 255, 71, 30, 17);
                Box(card.transform, "Armor", 124, 259, 22, 22, "Armor_" + p.armorKind);
                Label(card.transform, p.armorKind == ArmorKind.Heavy ? "重甲" : "轻甲", 152, 255, 54, 30, 17);
                Action(card.transform, "−", 22, 291, 44, 34, () => { session.Remove(id); RefreshSelection(); ShowUnitPreview(id); });
                counts.Add(Label(card.transform, "0", 70, 289, 84, 38, 24)); counts[counts.Count-1].alignment = TextAnchor.MiddleCenter;
                counts[counts.Count-1].resizeTextForBestFit = true; counts[counts.Count-1].resizeTextMinSize = 14; counts[counts.Count-1].resizeTextMaxSize = 24;
                Action(card.transform, "+", 160, 291, 44, 34, () => { session.Add(id); RefreshSelection(); ShowUnitPreview(id); }, true);
            }
            Action(preparing, "撤销最后一次", 48, 725, 210, 48, () => { session.Undo(); RefreshSelection(); });
            Action(preparing, "清空", 272, 725, 130, 48, () => { session.Clear(); RefreshSelection(); });
            startButton = Action(preparing, "确认开战", 418, 725, 335, 48, StartBattle, true);
            hintText = Label(preparing, "", 48, 790, 700, 50, 19);
            Label(preparing, "敌方静止预览", 840, 30, 700, 45, 30);
            enemyText = Label(preparing, "", 840, 83, 710, 125, 18);
            var preview = Box(preparing, "Unit details", 840, 624, 710, 160, null, new Color(.055f,.09f,.12f,.97f));
            unitPreviewTitle = Label(preview, "兵种详情", 18, 8, 674, 28, 22, new Color(.35f,.86f,.93f));
            unitPreviewText = Label(preview, "悬停卡牌查看参数与技能；点击卡牌或 + 增加单位。", 18, 42, 674, 108, 18);
            Action(preparing, "← 查看后排", 840, 790, 190, 48, () => battleCamera.transform.position += Vector3.left * 2);
            Action(preparing, "查看后排 →", 1050, 790, 190, 48, () => battleCamera.transform.position += Vector3.right * 2);
            Label(preparing, "卡牌 / + 增兵；− 减兵。先选的单位站在前面。", 840, 840, 710, 35, 18);
            hud = Box(canvas, "Battle HUD", 0, 0, 1600, 900);
            Box(hud, "Top bar", 16, 16, 1568, 92, "Panel_Preview");
            statusText = Label(hud, "", 40, 30, 690, 60, 22);
            pauseButton = Action(hud, "暂停", 760, 38, 125, 45, () => SetPaused(!paused));
            Action(hud, "1×", 900, 38, 80, 45, () => speed = 1);
            Action(hud, "2×", 990, 38, 80, 45, () => speed = 2);
            Action(hud, "4×", 1080, 38, 80, 45, () => speed = 4);
            Action(hud, "伤害数字 开/关", 1174, 38, 205, 45, () => { showNumbers = !showNumbers; });
            Action(hud, "导出日志", 1392, 38, 164, 45, ExportLog);
            Box(hud, "Detail bar", 16, 810, 1568, 72, "Panel_Preview");
            detailText = Label(hud, "点击单位查看生命、攻击目标与阻挡时间", 40, 820, 1480, 50, 20);
            result = Box(canvas, "Result", 450, 210, 700, 450, "Panel_Result");
            resultText = Label(result, "", 40, 30, 620, 260, 27);
            Action(result, "同种子重试", 40, 330, 285, 62, Retry, true);
            Action(result, "下一敌阵", 365, 330, 285, 62, Next, true);
        }
        public void BeginPreparing() { session.Begin(); RefreshPhase(); }
        private static string CombatCaption(UnitParameters unit)
        {
            if (unit.skill == SkillId.Heal) return "远程支援";
            if (unit.skill == SkillId.SelfDestruct) return "近战 · 自爆";
            return unit.delivery == AttackDelivery.Melee ? "近战" : "远程";
        }
        private static string TargetCaption(TargetMask targets)
        {
            return targets == TargetMask.Both ? "打空地" : targets == TargetMask.Air ? "只打空" : targets == TargetMask.Ground ? "只打地" : "友方";
        }
        public void ShowUnitPreview(string id)
        {
            if (unitPreviewTitle == null) return;
            var p = catalog.Get(id).parameters;
            unitPreviewTitle.text = p.displayName + "  ·  " + (p.layer == MovementLayer.Air ? "飞行单位" : "地面单位") + "  ·  " + (p.armorKind == ArmorKind.Heavy ? "重甲" : "轻甲");
            var attack = p.skill == SkillId.Heal ? "治疗 " + p.hps.ToString("0.#") + "/秒" : "伤害 " + p.damage.ToString("0.#") + "  间隔 " + p.period.ToString("0.##") + " 秒";
            unitPreviewText.text = "生命 " + p.hp.ToString("0.#") + "  护甲 " + p.armor.ToString("0.#") + "  " + attack + "  射程 " + p.range.ToString("0.##") + "  移速 " + p.speed.ToString("0.#") + "\n" + SkillCaption(p);
        }
        private static string SkillCaption(UnitParameters p)
        {
            switch (p.skill) {
                case SkillId.SelfDestruct: return "接敌后引爆，对附近地面敌人造成范围伤害，并自毁。";
                case SkillId.Flame: return "喷焰造成近距地面范围伤害，对轻甲有额外伤害。";
                case SkillId.Mortar: return "炮击固定落点，延迟爆炸；距离过近时无法射击。";
                case SkillId.Chain: return "电链命中最多三个不同目标，后续伤害逐次衰减。";
                case SkillId.Slow: return "命中减慢敌人的移动速度；重复减速不叠加。";
                case SkillId.Heal: return "优先治疗附近生命比例最低的友军，不治疗自己。";
                case SkillId.Rally: return "提升附近友军攻速；光环不叠加，不加快治疗。";
                case SkillId.Corrosion: return "命中降低目标护甲；飞行层可越过地面队列。";
                case SkillId.Bombing: return "弹体抵达时，对目标附近地面敌人造成范围伤害。";
                case SkillId.Pierce: return "贯穿前方最多三个地面目标，伤害依次衰减。";
                case SkillId.Reflect: return "受到普通近战命中时，向攻击者反弹固定真实伤害。";
                case SkillId.Execute: return "对生命不高于 30% 的目标造成双倍伤害。";
                default:
                    return (p.bonusHeavy > 0 ? "对重甲加伤 " + p.bonusHeavy.ToString("0.#") + "；" : p.bonusLight > 0 ? "对轻甲加伤 " + p.bonusLight.ToString("0.#") + "；" : "")
                        + (p.penetration > 0 ? "穿甲 " + p.penetration.ToString("0.#") + "；" : "")
                        + (p.critChance > 0 ? "暴击 " + (p.critChance*100).ToString("0.#") + "% / 伤害×" + p.critMultiplier.ToString("0.#") + "；" : "") + "攻击目标：" + TargetCaption(p.targets) + "。";
            }
        }
        public void StartBattle()
        {
            if (!session.StartBattle()) return;
            accumulator = 0; visualTime = 0; selectedUnit = -1; SetPaused(false); BuildViews(false); FitBattleCamera(); RefreshPhase();
            detailText.text = "点击单位查看生命、攻击目标与阻挡时间";
        }
        public void Retry() { session.Retry(); ClearEffects(); RefreshPhase(); }
        public void Next() { session.Next(); ClearEffects(); RefreshPhase(); }
        public void SetPaused(bool value)
        {
            paused = value; GameBootstrap.Instance?.Pause.SetPaused(this, value);
            if (pauseButton != null) pauseButton.GetComponentInChildren<Text>().text = paused ? "继续" : "暂停";
        }
        private void RefreshPhase()
        {
            displayed = session.Phase; title.gameObject.SetActive(displayed == BattlePhase.Title);
            preparing.gameObject.SetActive(displayed == BattlePhase.Preparing);
            hud.gameObject.SetActive(displayed == BattlePhase.Running || displayed == BattlePhase.Result);
            result.gameObject.SetActive(displayed == BattlePhase.Result);
            pauseButton.interactable = displayed == BattlePhase.Running;
            if (displayed == BattlePhase.Preparing)
            { SetPaused(false); selectedUnit = -1; BuildViews(true); battleCamera.rect = new Rect(0.52f, 0.30f, 0.47f, 0.50f); battleCamera.orthographicSize = 4.5f; battleCamera.transform.position = new Vector3(8, 3, -10); RefreshSelection(); }
            if (displayed == BattlePhase.Result)
            {
                SetPaused(false); var sim = session.Simulation;
                var names = new[] { "交战中", "我方胜利", "敌方胜利", "双方全灭 · 平局", "停滞 · 平局", "超时 · 平局", "双方无可攻击目标 · 平局" };
                resultText.text = names[(int)sim.Outcome] + "\n\n战力比 " + Ratio() + "  ·  用时 " + (sim.EndTick / 30f).ToString("F1") + " 秒\n有效伤害  我 " + sim.EffectiveDamageLeft.ToString("F0") + " / 敌 " + sim.EffectiveDamageRight.ToString("F0") + "\n残存单位  我 " + sim.AliveCount(0) + " / 敌 " + sim.AliveCount(1) + "\n有效治疗  我 " + sim.EffectiveHealingLeft.ToString("F0") + " / 敌 " + sim.EffectiveHealingRight.ToString("F0");
            }
        }
        private string Ratio() { return session.Power(true) > 0 ? ((double)session.Power() / session.Power(true)).ToString("F2") : "—"; }
        private void RefreshSelection()
        {
            powerText.text = "我方 " + session.Selected.Count + " 单位 / 战力 " + session.Power() + "\n敌方 " + session.Enemy.Count + " 单位 / 战力 " + session.Power(true) + "  ·  比值 " + Ratio();
            for (var i = 0; i < counts.Count; i++) { var n = session.Count(BattleSession.AllIds[i]); counts[i].text = n.ToString(); counts[i].color = n > 0 ? new Color(.3f,1,.95f) : new Color(.7f,.78f,.82f); cards[i].sprite = Skin(n > 0 ? "Card_Selected" : "Card_Normal"); }
            startButton.interactable = session.Selected.Count > 0;
            hintText.text = session.Selected.Count == 0 ? "至少选择一个单位" : session.Selected.Count > 500 ? "超过已测规模，性能可能下降；仍可继续增兵。" : "已选顺序：" + SequenceTail();
            var summary = new StringBuilder(session.Template + "  ·  阵容种子 " + session.RosterSeed + "\n");
            foreach (var id in BattleSession.AllIds) if (session.Count(id, true) > 0) summary.Append(catalog.Get(id).parameters.displayName).Append(" × ").Append(session.Count(id, true)).Append("    ");
            enemyText.text = summary.ToString();
        }
        private string SequenceTail()
        {
            var text = new StringBuilder(); var first = Math.Max(0, session.Selected.Count - 8); if (first > 0) text.Append("… → ");
            for (var i = first; i < session.Selected.Count; i++) { if (i > first) text.Append(" → "); text.Append(catalog.Get(session.Selected[i]).parameters.displayName); } return text.ToString();
        }
        private SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>(); renderer.transform.SetParent(parent, false); renderer.sprite = sprite; renderer.color = color; renderer.sortingOrder = order; return renderer;
        }
        private void BuildViews(bool preview)
        {
            ClearEffects(); foreach (var view in viewPool) view.Root.gameObject.SetActive(false); views.Clear();
            var spawns = preview ? session.Formation(true) : session.Formation(false); if (!preview) spawns.AddRange(session.Formation(true));
            for (var i = 0; i < spawns.Count; i++)
            {
                var spawn = spawns[i]; UnitView view;
                if (i < viewPool.Count) view = viewPool[i];
                else
                {
                    var root = new GameObject("Unit view").transform; root.SetParent(transform, false);
                    var health = new GameObject("Health"); health.transform.SetParent(root, false); health.transform.localPosition = new Vector3(0, 0.85f, 0);
                    var backing = Sprite(health.transform, "Backing", white, new Color(0.04f, 0.06f, 0.08f), 30); backing.transform.localScale = new Vector3(0.66f, 0.07f, 1);
                    view = new UnitView { Root = root, Body = Sprite(root, "Body", null, Color.white, 10), Ring = Sprite(root, "Team ring", null, Color.white, -10),
                        Shadow = Sprite(root, "Air shadow", null, Color.white, -9), Hp = Sprite(health.transform, "Fill", white, Color.white, 31), Health = health,
                        StatusA = Sprite(root, "Status A", null, Color.white, 33), StatusB = Sprite(root, "Status B", null, Color.white, 33) };
                    view.StatusA.transform.localPosition = new Vector3(-0.13f, 0.95f, 0); view.StatusB.transform.localPosition = new Vector3(0.13f, 0.95f, 0);
                    viewPool.Add(view);
                }
                view.Root.gameObject.name = "Unit " + spawn.Definition.unitId; view.Root.gameObject.SetActive(true); view.Root.localScale = Vector3.one;
                view.Root.position = new Vector3(spawn.X, spawn.Lane * 1.2f, 0); view.Previous = view.Root.position; view.LastX = spawn.X; view.LastY = spawn.Lane * 1.2f; view.DeathAt = -1; view.FlashUntil = view.AttackUntil = 0;
                var color = spawn.Side == 0 ? new Color(0.12f, 0.84f, 0.94f) : new Color(1, 0.36f, 0.12f);
                view.Ring.sprite = Skin(spawn.Side == 0 ? "Ring_Ally_Solid" : "Ring_Enemy_Notched");
                if (view.Ring.sprite != null) view.Ring.transform.localScale = Vector3.one * (spawn.Definition.radius * 2.5f / view.Ring.sprite.bounds.size.x);
                view.AirOffset = spawn.Definition.layer == MovementLayer.Air ? 0.35f : 0;
                view.Shadow.sprite = Skin(spawn.Side == 0 ? "Shadow_Ally_Air" : "Shadow_Enemy_Air"); view.Shadow.enabled = view.AirOffset > 0;
                if (view.Shadow.sprite != null) view.Shadow.transform.localScale = Vector3.one * (0.5f / view.Shadow.sprite.bounds.size.x);
                view.Body.sprite = catalog.Get(spawn.Definition.unitId).sprite; view.Body.color = Color.white; view.Body.flipX = spawn.Side == 1; view.Body.sortingOrder = 20 - spawn.Lane + (view.AirOffset > 0 ? 10 : 0);
                view.BaseScale = spawn.Definition.armorKind == ArmorKind.Heavy ? 0.9f : 0.75f; view.Body.transform.localScale = Vector3.one * view.BaseScale;
                view.Body.transform.localPosition = Vector3.up * view.AirOffset; view.Body.transform.localRotation = Quaternion.identity;
                view.Hp.color = color; view.Hp.transform.localScale = new Vector3(0.62f, 0.04f, 1); view.Health.SetActive(false); view.StatusA.enabled = view.StatusB.enabled = false;
                view.Health.transform.localPosition = new Vector3(0, 0.85f + view.AirOffset, 0); view.StatusA.transform.localPosition = new Vector3(-0.13f, 0.95f + view.AirOffset, 0); view.StatusB.transform.localPosition = new Vector3(0.13f, 0.95f + view.AirOffset, 0);
                views.Add(view);
            }
            if (!preview)
            { var count = Math.Min(4096, views.Count * 2 + 64); while (PooledEffects < count) GetEffect("Number", Vector3.zero, Vector3.zero, 0.1f); ClearEffects(); }
        }
        private void FitBattleCamera()
        {
            battleCamera.rect = new Rect(0, 0, 1, 1); float min = -7, max = 7;
            foreach (var view in views) { min = Mathf.Min(min, view.Root.position.x - 3); max = Mathf.Max(max, view.Root.position.x + 3); }
            battleCamera.transform.position = new Vector3((min + max) / 2, 3, -10); battleCamera.orthographicSize = Mathf.Max(4.8f, (max - min) / (2 * battleCamera.aspect));
        }
        private void CreateLanes()
        {
            for (var lane = 0; lane < 6; lane++)
            {
                var line = new GameObject("Lane " + lane).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false); line.sharedMaterial = lineMaterial;
                line.startColor = line.endColor = new Color(0.15f, 0.24f, 0.29f); line.startWidth = line.endWidth = 0.02f; line.sortingOrder = -30; line.positionCount = 2;
                line.SetPosition(0, new Vector3(-500, lane * 1.2f - 0.08f, 0)); line.SetPosition(1, new Vector3(500, lane * 1.2f - 0.08f, 0));
            }
        }
        private void Update()
        {
            if (session == null) return;
            var blocked = paused || (GameBootstrap.Instance != null && GameBootstrap.Instance.Pause.IsPaused);
            if (!blocked) visualTime += Time.unscaledDeltaTime * speed;
            if (session.Phase == BattlePhase.Running && !blocked)
            {
                accumulator += Time.unscaledDeltaTime * speed; var steps = 0;
                while (accumulator >= BattleSim.StepSeconds && steps < 8 && session.Phase == BattlePhase.Running)
                {
                    for (var i = 0; i < views.Count; i++) { var u = session.Simulation.GetUnit(i); views[i].Previous = new Vector3(u.X, u.Y, 0); }
                    var eventStart = session.Simulation.Events.Count; var stamp = System.Diagnostics.Stopwatch.GetTimestamp(); session.Step();
                    LastLogicStepMilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - stamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    ProcessEvents(eventStart); accumulator -= BattleSim.StepSeconds; steps++;
                }
                limited = session.Phase == BattlePhase.Running && accumulator >= BattleSim.StepSeconds;
                if (session.Phase != displayed) RefreshPhase();
            }
            AnimateViews(); AnimateEffects(); SelectUnit();
            if (Time.unscaledTime >= nextUiUpdate && session.Simulation != null)
            {
                nextUiUpdate = Time.unscaledTime + 0.15f; var s = session.Simulation;
                statusText.text = "我方 " + s.AliveCount(0) + " / " + session.Selected.Count + "   敌方 " + s.AliveCount(1) + " / " + session.Enemy.Count + "\n" + (s.Tick / 30f).ToString("F1") + " 秒  ·  " + speed + "×" + (limited ? "  模拟速度受限" : "");
                if (selectedUnit >= 0)
                {
                    var u = s.GetUnit(selectedUnit); var d = catalog.Get(u.UnitId).parameters;
                    detailText.text = d.displayName + "  HP " + u.Hp.ToString("F0") + "/" + u.MaxHp + "  护甲 " + Mathf.Max(0, d.armor - u.ArmorReduction) + "  射程 " + d.range + "  目标 ID " + u.TargetId + "  阻挡 " + (u.BlockedTicks / 30f).ToString("F1") + " 秒  移速×" + u.SlowFactor.ToString("F2") + "  攻速×" + u.AttackRate.ToString("F2");
                }
            }
        }
        private void AnimateViews()
        {
            selectionRange.enabled = selectedUnit >= 0 && session.Simulation != null && session.Simulation.GetUnit(selectedUnit).Alive;
            if (selectionRange.enabled)
            {
                var u = session.Simulation.GetUnit(selectedUnit); var radius = catalog.Get(u.UnitId).parameters.range + u.Radius;
                for (var j = 0; j < 48; j++) { var angle = j * Mathf.PI * 2 / 48; selectionRange.SetPosition(j, new Vector3(u.X + Mathf.Cos(angle) * radius, u.Y + Mathf.Sin(angle) * radius, 0)); }
            }
            for (var i = 0; i < views.Count; i++)
            {
                var view = views[i]; var moved = false; bool alive = true, fusing = false;
                if (session.Simulation != null)
                {
                    var u = session.Simulation.GetUnit(i); alive = u.Alive; fusing = u.Fusing;
                    var first = u.SlowFactor < 1 ? "Status_Slow" : u.ArmorReduction > 0 ? "Status_ArmorBreak" : u.AttackRate > 1 ? "Status_Rally" : null;
                    var second = u.SlowFactor < 1 && u.ArmorReduction > 0 ? "Status_ArmorBreak" : u.AttackRate > 1 && first != "Status_Rally" ? "Status_Rally" : null;
                    Status(view.StatusA, first, alive); Status(view.StatusB, second, alive);
                    var position = Vector3.Lerp(view.Previous, new Vector3(u.X, u.Y, 0), session.Phase == BattlePhase.Result ? 1 : (float)Math.Min(1, accumulator / BattleSim.StepSeconds));
                    moved = Mathf.Abs(position.x - view.LastX) + Mathf.Abs(position.y - view.LastY) > 0.00001f;
                    if (u.TargetId >= 0) { var aim=session.Simulation.GetUnit(u.TargetId); if(Mathf.Abs(aim.X-u.X)>0.01f) view.Body.flipX=aim.X<u.X; }
                    else if (Mathf.Abs(position.x-view.LastX)>0.00001f) view.Body.flipX=position.x<view.LastX;
                    view.LastX = position.x; view.LastY = position.y; view.Root.position = position;
                    view.Body.sortingOrder = 20 - Mathf.RoundToInt(u.Y / 1.2f) + (view.AirOffset > 0 ? 10 : 0);
                    view.Health.SetActive(alive && (u.Hp < u.MaxHp || selectedUnit == i)); view.Hp.transform.localScale = new Vector3(0.62f * u.Hp / u.MaxHp, 0.04f, 1);
                    view.Hp.transform.localPosition = new Vector3(-0.31f * (1 - u.Hp / u.MaxHp), 0, 0);
                }
                if (!alive && view.DeathAt < 0) view.DeathAt = visualTime;
                var deathScale = view.DeathAt < 0 ? 1 : Mathf.Clamp01(1 - (visualTime - view.DeathAt) / 0.28f);
                view.Root.gameObject.SetActive(deathScale > 0);
                view.Root.localScale = Vector3.one * deathScale;
                var breath = Mathf.Sin(visualTime * (moved ? 18 : 3) + i) * (moved ? 0.05f : 0.012f);
                view.Body.transform.localScale = new Vector3(view.BaseScale * (1 - breath), view.BaseScale * (1 + breath), 1);
                view.Body.transform.localRotation = Quaternion.Euler(0, 0, moved ? Mathf.Sin(visualTime * 18 + i) * 5 : 0);
                view.Body.color = view.FlashUntil > visualTime ? new Color(1, 0.35f, 0.25f) : fusing && Mathf.Sin(visualTime * 60) > 0 ? new Color(1, 0.7f, 0.15f) : Color.white;
                view.Body.transform.localPosition = new Vector3(view.AttackUntil > visualTime ? (view.Body.flipX ? -0.09f : 0.09f) : 0, view.AirOffset + (view.AirOffset > 0 ? Mathf.Sin(visualTime * 3 + i) * 0.04f : 0), 0);
            }
        }
        private void Status(SpriteRenderer renderer, string name, bool alive)
        {
            renderer.enabled = alive && name != null; if (!renderer.enabled) return;
            var sprite = Skin(name); if (renderer.sprite != sprite) { renderer.sprite = sprite; if (sprite != null) renderer.transform.localScale = Vector3.one * (0.2f / sprite.bounds.size.x); }
        }
        private void SelectUnit()
        {
            if (session.Phase != BattlePhase.Running || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;
            var p = battleCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue()); var best = 0.5f; selectedUnit = -1;
            for (var i = 0; i < views.Count; i++)
            { if (!session.Simulation.GetUnit(i).Alive) continue; var distance = Vector2.Distance(p, views[i].Root.position + Vector3.up * (0.25f + views[i].AirOffset)); if (distance < best) { best = distance; selectedUnit = i; } }
        }
        private Effect GetEffect(string kind, Vector3 from, Vector3 to, float duration, float amount = 0)
        {
            Effect e;
            if (effectPool.Count > 0) e = effectPool.Pop();
            else
            {
                e = new Effect(); e.Root = new GameObject("Battle effect"); e.Root.transform.SetParent(transform, false); e.Line = e.Root.AddComponent<LineRenderer>(); e.Line.sharedMaterial = lineMaterial; e.Line.sortingOrder = 40;
                e.Number = new GameObject("Damage number").AddComponent<TextMesh>(); e.Number.transform.SetParent(e.Root.transform, false); e.Number.font = font; e.Number.fontSize = 32; e.Number.characterSize = 0.09f; e.Number.anchor = TextAnchor.MiddleCenter;
                var renderer = e.Number.GetComponent<MeshRenderer>(); renderer.sharedMaterial = font.material; renderer.sortingOrder = 45;
            }
            e.Root.SetActive(true); e.Kind = kind; e.From = from; e.To = to; e.Start = visualTime; e.Duration = duration;
            e.TargetId = -1; e.Amount = amount;
            var number = kind == "Number" || kind == "HealNumber"; e.Number.gameObject.SetActive(number); e.Number.text = (kind == "HealNumber" ? "+" : "") + amount.ToString("F0"); e.Number.color = Color.white;
            e.Line.enabled = !number; e.Line.loop = kind == "Area"; e.Line.positionCount = kind == "Area" ? 33 : kind == "Heal" ? 5 : 2; e.Line.startWidth = e.Line.endWidth = kind == "Critical" ? 0.08f : 0.025f;
            e.Line.startColor = e.Line.endColor = kind == "Area" ? new Color(1, 0.6f, 0.2f) : kind == "Heal" ? new Color(0.3f, 1, 0.55f) : new Color(0.65f, 0.92f, 1);
            effects.Add(e); return e;
        }
        private void ProcessEvents(int first)
        {
            var s = session.Simulation;
            for (var i = first; i < s.Events.Count; i++)
            {
                var e = s.Events[i]; if (e.SourceId < 0) continue; var source = s.GetUnit(e.SourceId); var from = new Vector3(source.X, source.Y + 0.2f + views[e.SourceId].AirOffset, 0);
                if (e.Kind == "Area") { PlayFeedback(boomSound); GetEffect("Area", new Vector3(e.X, e.Y, 0), new Vector3(e.Amount, 0, 0), 0.25f); continue; }
                if (e.TargetId < 0) continue; var target = s.GetUnit(e.TargetId); var to = new Vector3(target.X, target.Y + 0.2f + views[e.TargetId].AirOffset, 0);
                if (e.Kind == "Heal") { GetEffect("Heal", to + Vector3.up * 0.5f, to, 0.25f); if (showNumbers) GetEffect("HealNumber", to + Vector3.up * 0.3f, to, 0.45f, e.Amount); }
                if (e.Kind == "Chain") GetEffect("Chain", new Vector3(e.X, e.Y + 0.2f, 0), to, 0.15f);
                if (e.Kind == "Pierce") GetEffect("Pierce", from, to, 0.15f);
                if (e.Kind == "Attack") views[e.SourceId].AttackUntil = visualTime + 0.15f;
                if (e.Kind == "Launch" || e.Kind == "MortarLaunch")
                { var p = catalog.Get(source.UnitId).parameters; GetEffect(e.Kind, from, to, e.Kind == "MortarLaunch" ? p.GetSkillValue("flightTime", 1) : Vector3.Distance(from, to) / p.GetSkillValue("projectileSpeed", 12)); }
                if (e.Kind == "Hit" || e.Kind == "Critical" || e.Kind == "Reflect")
                {
                    PlayFeedback(hitSound);
                    views[e.TargetId].FlashUntil = visualTime + 0.12f;
                    if (catalog.Get(source.UnitId).parameters.delivery == AttackDelivery.Melee) GetEffect(e.Kind, from, to, 0.1f);
                    if (showNumbers) ShowDamage(e.TargetId, to, e.Amount);
                    if (e.Kind == "Critical") GetEffect("Critical", to + Vector3.left * 0.2f, to + Vector3.right * 0.2f, 0.16f);
                }
            }
        }
        private void AnimateEffects()
        {
            for (var i = effects.Count - 1; i >= 0; i--)
            {
                var e = effects[i]; var t = Mathf.Clamp01((visualTime - e.Start) / Mathf.Max(0.01f, e.Duration));
                if (t >= 1) { e.Root.SetActive(false); effectPool.Push(e); effects.RemoveAt(i); continue; }
                if (e.Kind == "Number" || e.Kind == "HealNumber") { e.Number.transform.position = e.From + Vector3.up * t * 0.45f; e.Number.color = e.Kind == "HealNumber" ? new Color(0.3f, 1, 0.55f, 1 - t) : new Color(1, 1, 1, 1 - t); }
                else if (e.Kind == "Heal") { e.Line.SetPosition(0, e.From + Vector3.left * 0.12f); e.Line.SetPosition(1, e.From + Vector3.right * 0.12f); e.Line.SetPosition(2, e.From); e.Line.SetPosition(3, e.From + Vector3.up * 0.12f); e.Line.SetPosition(4, e.From + Vector3.down * 0.12f); }
                else if (e.Kind == "Area")
                { for (var j = 0; j < 33; j++) { var angle = j * Mathf.PI * 2 / 32; e.Line.SetPosition(j, e.From + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * e.To.x); } }
                else if (e.Kind == "Launch" || e.Kind == "MortarLaunch")
                { var p = Vector3.Lerp(e.From, e.To, t); if (e.Kind == "MortarLaunch") p.y += Mathf.Sin(t * Mathf.PI) * 1.1f; e.Line.SetPosition(0, p); e.Line.SetPosition(1, p - (e.To - e.From).normalized * 0.17f); }
                else { e.Line.SetPosition(0, e.From); e.Line.SetPosition(1, e.To); }
            }
        }
        private void ShowDamage(int targetId, Vector3 position, float amount)
        {
            foreach (var effect in effects)
                if (effect.Kind == "Number" && effect.TargetId == targetId)
                {
                    // One visible label per body; group simultaneous hits without stacking text.
                    effect.Amount = visualTime - effect.Start < 0.08f ? effect.Amount + amount : amount;
                    effect.Start = visualTime; effect.From = position + Vector3.up * (0.3f + targetId % 3 * 0.08f);
                    effect.Number.text = effect.Amount.ToString("F0"); return;
                }
            var popup = GetEffect("Number", position + Vector3.up * (0.3f + targetId % 3 * 0.08f), position, 0.45f, amount); popup.TargetId = targetId;
        }
        private void ClearEffects() { foreach (var effect in effects) { effect.Root.SetActive(false); effectPool.Push(effect); } effects.Clear(); }
        private AudioClip MakeSound(string name, float frequency, float duration, bool noise)
        {
            const int sampleRate = 22050; var samples = new float[(int)(sampleRate * duration)]; uint state = 12345;
            for (var i = 0; i < samples.Length; i++)
            {
                state = state * 1664525 + 1013904223; var t = (float)i / sampleRate; var envelope = 1f - (float)i / samples.Length;
                samples[i] = (noise ? ((state >> 8) / 16777216f * 2 - 1) * 0.7f : Mathf.Sin(t * frequency * Mathf.PI * 2)) * envelope * envelope * 0.25f;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false); clip.SetData(samples, 0); return clip;
        }
        private void PlayFeedback(AudioClip clip)
        {
            if (Time.unscaledTime < nextSoundTime) return; nextSoundTime = Time.unscaledTime + 0.06f;
            feedbackAudio.PlayOneShot(clip, GameBootstrap.Instance != null ? GameBootstrap.Instance.Settings.Current.sfxVolume : 1);
        }
        public void ExportLog()
        {
            if (session.Simulation == null) return;
            var sim = session.Simulation; var folder = Path.Combine(Application.persistentDataPath, "battle-logs"); Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "arena-" + session.RosterSeed + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".csv");
            var meta = "#rosterSeed=" + session.RosterSeed + ",combatSeed=" + session.CombatSeed + ",build=" + BattleSim.BuildVersion + ",hash=" + sim.ParametersHash + ",outcome=" + sim.Outcome + ",endTick=" + sim.EndTick + "\n#left=" + string.Join(";", session.Selected) + "\n#right=" + string.Join(";", session.Enemy) + "\n";
            meta += "#leftPower=" + session.Power() + ",rightPower=" + session.Power(true) + ",leftEffectiveDamage=" + sim.EffectiveDamageLeft.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ",rightEffectiveDamage=" + sim.EffectiveDamageRight.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "\n";
            meta += "#leftHealing=" + sim.EffectiveHealingLeft.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ",rightHealing=" + sim.EffectiveHealingRight.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "\n";
            var final = new StringBuilder("#finalUnits=id:hp:blockedTicks;");
            for (var i = 0; i < sim.UnitCount; i++) { var u = sim.GetUnit(i); final.Append(u.Id).Append(':').Append(u.Hp.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(u.BlockedTicks).Append(';'); }
            meta += final + "\n";
            File.WriteAllText(path, meta + sim.ExportEventsCsv()); detailText.text = "日志已导出：" + Path.GetFileName(path); Debug.Log(path);
        }
        private void OnDisable() { GameBootstrap.Instance?.Pause.SetPaused(this, false); }
        private void OnDestroy()
        { foreach (var picture in cardPortraits) if (picture != null) Destroy(picture); if (lineMaterial != null) Destroy(lineMaterial); if (white != null) Destroy(white); if (font != null) Destroy(font); if (clickSound != null) Destroy(clickSound); if (hitSound != null) Destroy(hitSound); if (boomSound != null) Destroy(boomSound); }
    }
}

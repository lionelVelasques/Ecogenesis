using System.Collections.Generic;
using EcoGenesis.Data;
using EcoGenesis.Interaction;
using EcoGenesis.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoGenesis.Core.FieldGuideUI;

namespace EcoGenesis.Core
{
    /// <summary>Cuaderno de campo: representa los eventos de juego en tres fichas de papel.</summary>
    public class GameHud : MonoBehaviour
    {
        private sealed class Slot
        {
            public Image frame, chip, symbol;
            public TextMeshProUGUI number;
        }

        private CanvasGroup root, toastGroup, bannerGroup;
        private RectTransform healthFill, missionPanel, inventoryPanel;
        private Image healthFillImage, habitatMark;
        private TextMeshProUGUI habitatState, percentText, pointsText, remainingText, selectedText, countText;
        private TextMeshProUGUI promptText, toastText, bannerTitle, bannerSubtitle;
        private readonly List<GameObject> missionRows = new List<GameObject>();
        private readonly List<Slot> slots = new List<Slot>();
        private GameObject promptPill;
        private float health, shownHealth, shownPoints, toastTimer, bannerTimer, remainingTimer;
        private int points, lastPoints = int.MinValue, lastPercent = -1, habitatStage = -1;

        private void Awake()
        {
            var canvas = UiKit.MakeCanvas("GameHud", 5);
            canvas.transform.SetParent(transform, false);
            root = canvas.gameObject.AddComponent<CanvasGroup>();
            root.blocksRaycasts = false;
            root.interactable = false;
            BuildStatus(canvas.transform);
            BuildMissions(canvas.transform);
            BuildInventory(canvas.transform);
            BuildNotices(canvas.transform);
            UiKit.MakeCircle(canvas.transform, "Crosshair", Center, Vector2.zero, new Vector2(8f, 8f), Ivory);
        }

        private void OnEnable()
        {
            GameEvents.PromptChanged += OnPrompt;
            GameEvents.PointsChanged += OnPoints;
            GameEvents.HealthChanged += OnHealth;
            GameEvents.InventoryChanged += OnInventory;
            GameEvents.MissionsUpdated += OnMissions;
            GameEvents.MessageRaised += OnMessage;
        }

        private void OnDisable()
        {
            GameEvents.PromptChanged -= OnPrompt;
            GameEvents.PointsChanged -= OnPoints;
            GameEvents.HealthChanged -= OnHealth;
            GameEvents.InventoryChanged -= OnInventory;
            GameEvents.MissionsUpdated -= OnMissions;
            GameEvents.MessageRaised -= OnMessage;
        }

        public void SetVisible(bool visible) => root.alpha = visible ? 1f : 0f;

        public void ShowBanner(string title, string subtitle)
        {
            bannerTitle.text = "EXPEDICIÓN    /    " + title;
            bannerSubtitle.text = subtitle;
            bannerTimer = 4f;
        }

        private static TextMeshProUGUI Entry(Transform parent, string text, float size, Color color,
            float x, float y, float width, float height, FontStyles style = FontStyles.Normal)
        {
            return UiKit.MakeLabel(parent, text, size, color, TextAlignmentOptions.Left, TL,
                new Vector2(x, -y), new Vector2(width, height), style);
        }

        private static void Fit(TextMeshProUGUI label, float min, float max)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = min;
            label.fontSizeMax = max;
        }

        private void BuildStatus(Transform canvas)
        {
            var page = Page(canvas, "Status", TL, new Vector2(28f, -24f), new Vector2(434f, 174f));
            Heading(page, "01", "REGISTRO DE CAMPO", FieldMark.Notebook, new Vector2(34f, -14f));
            Block(page, "Regla", TL, new Vector2(34f, -47f), new Vector2(378f, 1.5f), Rule);
            var seal = UiKit.MakeCircle(page, "Sello botánico", TL, new Vector2(34f, -55f), new Vector2(51f, 51f), Pine);
            habitatMark = UiKit.MakeIcon(seal.transform, Mark(FieldMark.DryLeaf), Center, Vector2.zero, new Vector2(33f, 33f), Brass);
            Entry(page, "SALUD DEL HÁBITAT", 14f, Graphite, 96f, 53f, 208f, 21f, FontStyles.Bold);
            habitatState = Entry(page, "", 24f, Ink, 95f, 75f, 227f, 31f, FontStyles.Bold);
            percentText = UiKit.MakeLabel(page, "0%", 34f, Ink, TextAlignmentOptions.Right, Vector2.one,
                new Vector2(-21f, -61f), new Vector2(94f, 45f), FontStyles.Bold);
            healthFill = UiKit.MakeBar(page, "HealthBar", TL, new Vector2(34f, -114f), new Vector2(378f, 10f), Rule, Moss, out healthFillImage);
            for (int i = 1; i < 4; i++)
                Block(page, "Escala", TL, new Vector2(34f + 94.5f * i, -114f), new Vector2(2f, 13f), Ivory);
            UiKit.MakeIcon(page, Mark(FieldMark.Award), TL, new Vector2(34f, -136f), new Vector2(22f, 22f), Rust);
            pointsText = Entry(page, "", 19f, Ink, 62f, 133f, 146f, 29f, FontStyles.Bold);
            UiKit.MakeIcon(page, Mark(FieldMark.Recycle), TL, new Vector2(214f, -136f), new Vector2(22f, 22f), Moss);
            remainingText = Entry(page, "", 19f, Ink, 242f, 133f, 175f, 29f);
        }

        private void BuildMissions(Transform canvas)
        {
            missionPanel = Page(canvas, "Missions", Vector2.one, new Vector2(-28f, -24f), new Vector2(408f, 110f));
            var layout = missionPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(34, 20, 14, 16);
            layout.spacing = 7f;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            missionPanel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var header = NewMissionRow("Encabezado", 31f);
            Heading(header, "02", "TAREAS DE CAMPO", FieldMark.Tasks, Vector2.zero);
            Block(header, "Regla", TL, new Vector2(0f, -30f), new Vector2(354f, 1f), Rule);
            missionRows.Clear(); // La cabecera permanece al actualizar los objetivos.
            OnMissions(null);
        }

        private RectTransform NewMissionRow(string name, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(missionPanel, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            missionRows.Add(go);
            return go.GetComponent<RectTransform>();
        }

        private void OnMissions(IReadOnlyList<MissionRuntime> active)
        {
            foreach (GameObject row in missionRows) { row.SetActive(false); Destroy(row); }
            missionRows.Clear();
            if (active == null || active.Count == 0)
            {
                var row = NewMissionRow("Nota de campo", 39f);
                Entry(row, "Habla con Elena para recibir una misión.", 19f, Graphite, 0f, 0f, 354f, 39f, FontStyles.Italic);
                return;
            }
            foreach (MissionRuntime mission in active)
            {
                var row = NewMissionRow("Misión", 34f);
                Fit(Entry(row, mission.Data.title, 22f, Ink, 0f, 0f, 354f, 34f, FontStyles.Bold), 17f, 22f);
                for (int i = 0; i < mission.Data.objectives.Count; i++)
                {
                    var objective = mission.Data.objectives[i];
                    bool done = mission.ObjectiveDone(i);
                    int total = objective.requiredAmount, progress = Mathf.Min(mission.Progress[i], total);
                    var line = NewMissionRow("Objetivo", 43f);
                    UiKit.MakeIcon(line, Mark(done ? FieldMark.Checked : FieldMark.Unchecked), TL,
                        new Vector2(0f, -4f), new Vector2(22f, 22f), done ? Moss : Graphite);
                    Fit(Entry(line, objective.Describe(), 19f, done ? Moss : Ink, 29f, 0f, 261f, 32f), 14f, 19f);
                    UiKit.MakeLabel(line, progress + "/" + total, 18f, Ink, TextAlignmentOptions.Right, Vector2.one,
                        Vector2.zero, new Vector2(57f, 30f), FontStyles.Bold);
                    var fill = UiKit.MakeBar(line, "Progreso", TL, new Vector2(29f, -37f), new Vector2(325f, 4f), Rule, Moss, out _);
                    UiKit.SetBar(fill, total > 0 ? (float)progress / total : 1f);
                }
            }
        }

        private void BuildInventory(Transform canvas)
        {
            inventoryPanel = Page(canvas, "Inventory", Vector2.zero, new Vector2(28f, 24f), new Vector2(434f, 149f));
            Heading(inventoryPanel, "03", "MOCHILA", FieldMark.Backpack, new Vector2(34f, -14f));
            countText = UiKit.MakeLabel(inventoryPanel, "0 / 6", 20f, Ink, TextAlignmentOptions.TopRight, Vector2.one,
                new Vector2(-21f, -14f), new Vector2(90f, 28f), FontStyles.Bold);
            selectedText = Entry(inventoryPanel, "Mochila vacía", 18f, Graphite, 34f, 110f, 379f, 28f);
            Fit(selectedText, 15f, 18f);
        }

        private void EnsureSlots(int capacity)
        {
            inventoryPanel.sizeDelta = new Vector2(Mathf.Max(434f, 50f + 64f * capacity), 149f);
            while (slots.Count < capacity)
            {
                int i = slots.Count;
                var frame = Block(inventoryPanel, "Muestra " + (i + 1), TL, new Vector2(34f + 64f * i, -49f), new Vector2(57f, 54f), Rule);
                var chip = Block(frame.transform, "Ficha", Center, Vector2.zero, new Vector2(51f, 48f), Ivory);
                var number = UiKit.MakeLabel(chip.transform, (i + 1).ToString("00"), 17f, Graphite, TextAlignmentOptions.Center,
                    Center, Vector2.zero, new Vector2(50f, 40f));
                var symbol = UiKit.MakeIcon(chip.transform, Mark(FieldMark.Recycle), Center, Vector2.zero, new Vector2(36f, 36f), Ink);
                slots.Add(new Slot { frame = frame, chip = chip, number = number, symbol = symbol });
            }
        }

        private void OnInventory(PlayerInventory inventory)
        {
            EnsureSlots(inventory.Capacity);
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                bool has = i < inventory.Items.Count;
                bool selected = has && i == inventory.SelectedIndex;
                slot.frame.color = selected ? Pine : Rule;
                slot.chip.color = has ? Color.Lerp(Ivory, inventory.Items[i].tint, .5f) : Ivory;
                slot.number.enabled = !has;
                slot.symbol.enabled = has;
                if (has) slot.symbol.sprite = Mark(MarkFor(inventory.Items[i].wasteType));
            }
            countText.text = inventory.Items.Count + " / " + inventory.Capacity;
            TrashData held = inventory.Selected;
            selectedText.text = held == null ? "Mochila vacía" : held.displayName + " · " + held.wasteType.DisplayName() + "   [Q/R]";
        }

        private void BuildNotices(Transform canvas)
        {
            var pill = Block(canvas, "Prompt", new Vector2(.5f, 0f), new Vector2(0f, 64f), new Vector2(476f, 58f), Pine);
            promptPill = pill.gameObject;
            var key = Block(pill.transform, "Tecla", new Vector2(0f, .5f), new Vector2(10f, 0f), new Vector2(38f, 38f), Brass);
            UiKit.MakeLabel(key.transform, "E", 24f, Ink, TextAlignmentOptions.Center, Center, Vector2.zero, new Vector2(38f, 38f), FontStyles.Bold);
            promptText = Entry(pill.transform, "", 25f, Ivory, 61f, 5f, 405f, 48f, FontStyles.Bold);
            Fit(promptText, 17f, 25f);
            promptPill.SetActive(false);

            var toast = Block(canvas, "Toast", new Vector2(.5f, 1f), new Vector2(0f, -108f), new Vector2(584f, 72f), Pine);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            UiKit.MakeIcon(toast.transform, Mark(FieldMark.Pencil), TL, new Vector2(16f, -21f), new Vector2(30f, 30f), Brass);
            toastText = Entry(toast.transform, "", 22f, Ivory, 61f, 4f, 503f, 64f);
            Fit(toastText, 17f, 22f);

            var banner = Page(canvas, "Banner", Center, new Vector2(0f, 150f), new Vector2(502f, 108f));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            UiKit.MakeIcon(banner, Mark(FieldMark.Map), TL, new Vector2(38f, -29f), new Vector2(48f, 48f), Moss);
            bannerTitle = Entry(banner, "", 17f, Rust, 104f, 15f, 380f, 27f, FontStyles.Bold);
            bannerSubtitle = Entry(banner, "", 34f, Ink, 102f, 40f, 388f, 48f, FontStyles.Bold);
        }

        private void OnHealth(float value) => health = value;
        private void OnPoints(int value) => points = value;

        private void OnPrompt(string prompt)
        {
            promptPill.SetActive(!string.IsNullOrEmpty(prompt));
            promptText.text = prompt;
        }

        private void OnMessage(string message)
        {
            toastText.text = message;
            toastTimer = 3.6f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            shownHealth = Mathf.MoveTowards(shownHealth, health, .6f * dt);
            UiKit.SetBar(healthFill, shownHealth);
            int percent = Mathf.RoundToInt(shownHealth * 100f);
            if (percent != lastPercent)
            {
                lastPercent = percent;
                percentText.text = percent + "%";
                healthFillImage.color = Color.Lerp(Rust, Moss, shownHealth);
            }
            int stage = shownHealth >= 1f ? 2 : shownHealth > 0f ? 1 : 0;
            if (stage != habitatStage)
            {
                habitatStage = stage;
                habitatState.text = stage == 0 ? "Degradado" : stage == 1 ? "En recuperación" : "Restaurado";
                habitatMark.sprite = Mark(stage == 0 ? FieldMark.DryLeaf : stage == 1 ? FieldMark.Plant : FieldMark.Trees);
            }
            habitatMark.color = Color.Lerp(Brass, UiKit.GreenLight, shownHealth);
            shownPoints = Mathf.MoveTowards(shownPoints, points, Mathf.Max(40f, Mathf.Abs(points - shownPoints) * 4f) * dt);
            int displayed = Mathf.RoundToInt(shownPoints);
            if (displayed != lastPoints)
            {
                lastPoints = displayed;
                pointsText.text = displayed + " pts. eco";
            }
            remainingTimer -= dt;
            if (remainingTimer <= 0f)
            {
                remainingTimer = .7f;
                int remaining = FindObjectsByType<TrashItem>().Length;
                remainingText.text = remaining + (remaining == 1 ? " residuo" : " residuos");
            }
            FadeNotice(toastGroup, ref toastTimer, 3.6f, .15f, .4f, dt);
            FadeNotice(bannerGroup, ref bannerTimer, 4f, .5f, 1f, dt);
        }

        private static void FadeNotice(CanvasGroup group, ref float timer, float duration, float fadeIn, float fadeOut, float dt)
        {
            timer = Mathf.Max(0f, timer - dt);
            group.alpha = Mathf.Clamp01(Mathf.Min(timer / fadeOut, (duration - timer) / fadeIn));
        }
    }
}

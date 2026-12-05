using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    // Orden de lectura del atlas TablerFieldIcons, de izquierda a derecha.
    internal enum FieldMark
    {
        DryLeaf, Plant, Trees, Notebook, Backpack, Bottle, Paper, Glass,
        Battery, Apple, Award, Recycle, Map, Settings, Info, Exit,
        Checked, Unchecked, Hand, Pencil, North, Book, Tasks, Leaf
    }

    internal static class FieldGuideUI
    {
        internal static readonly Color Ink = UiKit.Hex("#20392F");
        internal static readonly Color Graphite = UiKit.Hex("#4D594D");
        internal static readonly Color Pine = UiKit.Hex("#284D40");
        internal static readonly Color Moss = UiKit.Hex("#42724D");
        internal static readonly Color Rust = UiKit.Hex("#984F32");
        internal static readonly Color Brass = UiKit.Hex("#E7B96B");
        internal static readonly Color Ivory = UiKit.Hex("#F5EEDB");
        internal static readonly Color Rule = UiKit.Hex("#C1BCA4");
        internal static readonly Vector2 TL = new Vector2(0f, 1f);
        internal static readonly Vector2 Center = new Vector2(.5f, .5f);
        private static readonly Sprite[] marks = new Sprite[(int)FieldMark.Leaf + 1];
        private static Texture2D atlas;
        private static Sprite paper;

        internal static Sprite Mark(FieldMark mark)
        {
            int i = (int)mark;
            if (marks[i] != null) return marks[i];
            if (atlas == null) atlas = Resources.Load<Texture2D>("UI/FieldGuide/TablerFieldIcons");
            const int cell = 64, columns = 8;
            Rect region = new Rect(i % columns * cell, atlas.height - (i / columns + 1) * cell, cell, cell);
            marks[i] = Sprite.Create(atlas, region, Center, 100f, 0, SpriteMeshType.FullRect);
            marks[i].name = mark.ToString();
            return marks[i];
        }

        internal static FieldMark MarkFor(WasteType type)
        {
            switch (type)
            {
                case WasteType.Organic: return FieldMark.Apple;
                case WasteType.Plastic: return FieldMark.Bottle;
                case WasteType.Paper: return FieldMark.Paper;
                case WasteType.Glass: return FieldMark.Glass;
                case WasteType.Hazardous: return FieldMark.Battery;
                default: return FieldMark.Recycle;
            }
        }

        internal static Image Block(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            Image image = UiKit.Rect(parent, name, anchor, pos, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // Tapa, hoja rayada, margen y perforaciones. Los adornos no participan en el layout del contenido.
        internal static RectTransform Page(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            Image cover = Block(parent, name, anchor, pos, size, Pine);
            var sheet = UiKit.Stretch(cover.transform, "Hoja");
            sheet.offsetMin = new Vector2(0f, 4f);
            sheet.offsetMax = new Vector2(-3f, 0f);
            Image stock = sheet.gameObject.AddComponent<Image>();
            if (paper == null) paper = Resources.Load<Sprite>("UI/FieldGuide/Paper");
            stock.sprite = paper;
            stock.type = Image.Type.Tiled;
            stock.raycastTarget = false;
            sheet.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var margin = UiKit.Stretch(sheet, "Margen");
            margin.anchorMax = new Vector2(0f, 1f);
            margin.offsetMin = new Vector2(21f, 0f);
            margin.offsetMax = new Vector2(22.5f, 0f);
            var marginLine = margin.gameObject.AddComponent<Image>();
            marginLine.color = new Color(.67f, .35f, .25f, .4f);
            marginLine.raycastTarget = false;
            foreach (float y in new[] {.22f, .78f})
                UiKit.MakeCircle(sheet, "Perforación", new Vector2(0f, y), new Vector2(7f, 0f), new Vector2(8f, 8f), Graphite);
            return cover.rectTransform;
        }

        internal static void Heading(Transform parent, string folio, string text, FieldMark icon, Vector2 pos)
        {
            var tab = Block(parent, "Folio", TL, pos, new Vector2(34f, 24f), Pine);
            UiKit.MakeLabel(tab.transform, folio, 15f, Ivory, TextAlignmentOptions.Center, Center, Vector2.zero,
                new Vector2(34f, 24f), FontStyles.Bold);
            UiKit.MakeIcon(parent, Mark(icon), TL, pos + new Vector2(44f, 0f), new Vector2(23f, 23f), Ink);
            var label = UiKit.MakeLabel(parent, text, 17f, Ink, TextAlignmentOptions.Left, TL,
                pos + new Vector2(75f, 1f), new Vector2(240f, 26f), FontStyles.Bold);
            label.characterSpacing = 2f;
        }
    }
}

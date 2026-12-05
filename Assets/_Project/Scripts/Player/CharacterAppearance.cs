using UnityEngine;

namespace EcoGenesis.Player
{
    // Solo modifica las mallas decorativas del modelo, incluidas en ambas vistas de cámara.
    internal sealed class CharacterAppearance
    {
        private const string Preference = "eco_character";
        private readonly Transform body;
        private readonly GameObject bun, visor, curls;
        private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        private readonly string[] names = { "Original", "Alba", "Río", "Sol" };
        private int selected;
        public string Name => names[selected];
        public int Selected => selected;
        public int Count => names.Length;
        public string NameAt(int index) => names[index];

        public CharacterAppearance(Transform player)
        {
            body = player != null ? player.Find("Model/Body") : null;
            selected = Mathf.Clamp(PlayerPrefs.GetInt(Preference, 0), 0, names.Length - 1);
            if (body == null) return;
            bun = HairPiece("Moño", new Vector3(0f, 1.09f, -0.17f), new Vector3(.64f, .68f, .65f));
            visor = HairPiece("Visera", new Vector3(0f, .95f, .13f), new Vector3(1.1f, .17f, 1.1f));
            curls = HairPiece("Rizos", new Vector3(0f, 1.01f, -.05f), new Vector3(1.14f, .91f, 1.1f));
            Apply();
        }

        private GameObject HairPiece(string name, Vector3 position, Vector3 scale)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(body, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            Transform hair = body.Find("Hair");
            piece.layer = hair.gameObject.layer;
            piece.AddComponent<MeshFilter>().sharedMesh = hair.GetComponent<MeshFilter>().sharedMesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = hair.GetComponent<MeshRenderer>().sharedMaterial;
            return piece;
        }

        public void Select(int index)
        {
            if (index < 0 || index >= Count || index == selected) return;
            selected = index;
            Apply();
            PlayerPrefs.SetInt(Preference, selected);
            PlayerPrefs.Save();
        }

        private void Apply()
        {
            if (body == null) return;
            bun.SetActive(selected == 1);
            visor.SetActive(selected == 2);
            curls.SetActive(selected == 3);
            Color vest, hair, skin;
            switch (selected)
            {
                case 1: vest = new Color32(150, 76, 160, 255); hair = new Color32(70, 39, 30, 255); skin = new Color32(177, 116, 79, 255); break;
                case 2: vest = new Color32(40, 152, 174, 255); hair = new Color32(41, 42, 53, 255); skin = new Color32(220, 165, 125, 255); break;
                default: vest = new Color32(228, 137, 48, 255); hair = new Color32(85, 51, 34, 255); skin = new Color32(133, 85, 63, 255); break;
            }
            Paint(body.Find("Vest"), vest);
            Paint(body.Find("Hair"), hair);
            Paint(body.Find("Head"), skin);
            Paint(body.Find("ArmL/Mesh"), vest);
            Paint(body.Find("ArmR/Mesh"), vest);
            Paint(bun.transform, hair);
            Paint(visor.transform, vest);
            Paint(curls.transform, hair);
        }

        private void Paint(Transform part, Color color)
        {
            if (part == null || !part.TryGetComponent<MeshRenderer>(out var renderer)) return;
            if (selected == 0)
            {
                renderer.SetPropertyBlock(null);
                return;
            }
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            renderer.SetPropertyBlock(tint);
        }
    }
}

using UnityEngine;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Catálogo en Resources con los modelos Quaternius (Stylized Nature MegaKit) disponibles en tiempo de ejecución.
    /// Lo mantiene sincronizado automáticamente el script de editor NatureCatalogSync.
    /// </summary>
    public class NatureAssetCatalog : ScriptableObject
    {
        public GameObject[] commonTrees;
        public GameObject[] twistedTrees;
        public GameObject[] pines;
        public GameObject[] deadTrees;
        public GameObject[] bushes;
        public GameObject[] flowerBushes;
        public GameObject[] flowers;
        public GameObject[] grass;
        public GameObject[] ferns;
        public GameObject[] rocks;

        public bool HasTrees => (commonTrees != null && commonTrees.Length > 0) || (pines != null && pines.Length > 0);
        public bool HasRocks => rocks != null && rocks.Length > 0;
    }
}

using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Llena de vida real cada nivel sin estorbar al jugador ni bloquear residuos (cero colliders físicos):
    /// - Personas paseando, padres con niños, dueños con mascotas con correa animada, parejas conversando y niños jugando.
    /// - Aves volando en bandadas en el cielo con aleteo y planeo real, más palomas en la plaza central.
    /// - Un elenco amplio es visible desde el inicio (0%) en toda la escena y crece aún más al limpiar el parque.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class ParkLifeDirector : MonoBehaviour
    {
        private sealed class ParkActor
        {
            public Transform root;
            public Transform body;
            public Transform legL;
            public Transform legR;
            public Transform armL;
            public Transform armR;
            public Transform head;
            public Vector3[] waypoints;
            public ParkActor followTarget;
            public Vector3 followOffset;
            public int wpIndex;
            public float speed;
            public float baseScale;
            public float unlockHealth;
            public float activeFactor;
            public float stridePhase;
            public float pauseTimer;
            public float moveElapsed;
            public float nextPauseAt;
            public bool isChild;
            public bool isStationary;
            public float idleYaw;
            public bool isChatting;
        }

        private sealed class DogCompanion
        {
            public Transform root;
            public Transform tail;
            public Transform collar;
            public Transform legFL;
            public Transform legFR;
            public Transform legBL;
            public Transform legBR;
            public Transform leash;
            public ParkActor owner;
            public float baseScale;
            public float stridePhase;
            public Vector3 sideOffset;
        }

        private sealed class SkyBird
        {
            public Transform root;
            public Transform wingL;
            public Transform wingR;
            public Vector3 center;
            public float radiusX;
            public float radiusZ;
            public float baseY;
            public float angularSpeed;
            public float phase;
            public float flapPhase;
            public float glideCycleOffset;
            public float baseScale;
            public float unlockHealth;
            public bool figureEight;
        }

        private sealed class GroundBird
        {
            public Transform root;
            public Transform wingL;
            public Transform wingR;
            public Vector3 plazaCenter;
            public Vector3 fromPos;
            public Vector3 toPos;
            public float hopPhase;
            public float peckTimer;
            public float flushProgress;
            public bool flushing;
            public float unlockHealth;
            public float baseScale;
        }

        private static readonly Color[] ShirtPalette =
        {
            UiKit.Hex("#E06453"),
            UiKit.Hex("#3B91C4"),
            UiKit.Hex("#50A864"),
            UiKit.Hex("#E8AC3C"),
            UiKit.Hex("#936AC9"),
            UiKit.Hex("#EA8349"),
            UiKit.Hex("#4EB3B0"),
            UiKit.Hex("#D95B82"),
            UiKit.Hex("#2D8C85"),
            UiKit.Hex("#F2C14E"),
            UiKit.Hex("#5A74D6")
        };

        private static readonly Color[] PantsPalette =
        {
            UiKit.Hex("#354759"),
            UiKit.Hex("#5C5043"),
            UiKit.Hex("#47584A"),
            UiKit.Hex("#2F333B")
        };

        private static readonly Color[] SkinPalette =
        {
            UiKit.Hex("#E8B796"),
            UiKit.Hex("#D9A27E"),
            UiKit.Hex("#C98F6B"),
            UiKit.Hex("#F0CBB1")
        };

        private static readonly Color[] HairPalette =
        {
            UiKit.Hex("#2F2323"),
            UiKit.Hex("#4B3425"),
            UiKit.Hex("#784E2D"),
            UiKit.Hex("#1E1D21"),
            UiKit.Hex("#B88949")
        };

        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<ParkActor> actors = new List<ParkActor>();
        private readonly List<DogCompanion> dogs = new List<DogCompanion>();
        private readonly List<SkyBird> skyBirds = new List<SkyBird>();
        private readonly List<GroundBird> groundBirds = new List<GroundBird>();

        private Mesh torsoMesh;
        private Mesh limbMesh;
        private Mesh shoeMesh;
        private Mesh headMesh;
        private Mesh hairMesh;
        private Mesh longHairMesh;
        private Mesh capDomeMesh;
        private Mesh capBrimMesh;
        private Mesh eyeMesh;
        private Mesh backpackMesh;
        private Mesh dogBodyMesh;
        private Mesh dogHeadMesh;
        private Mesh dogSnoutMesh;
        private Mesh dogEarMesh;
        private Mesh dogLegMesh;
        private Mesh dogTailMesh;
        private Mesh leashUnitMesh;
        private Mesh birdBodyMesh;
        private Mesh birdWingMesh;
        private Mesh birdBeakMesh;

        private Transform lifeRoot;
        private Transform playerTransform;
        private EnvironmentalManager environment;
        private float currentHealth = 0.05f;
        private System.Random rng;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstance();

        private static void EnsureInstance()
        {
            if (FindAnyObjectByType<ParkLifeDirector>() != null) return;
            var go = new GameObject("ParkLifeDirector");
            go.AddComponent<ParkLifeDirector>();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
            }
        }

        private void Awake()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "Park_Prototype" && sceneName != "Level2_Rio" && sceneName != "Level3_Mercado")
            {
                return;
            }

            bool isLevel4 = LevelCatalog.IsLevel4Active;
            rng = new System.Random((sceneName.GetHashCode() ^ 8861) + (isLevel4 ? 131 : 0));
            environment = FindAnyObjectByType<EnvironmentalManager>();
            currentHealth = environment != null ? environment.Health01 : 0.05f;

            var rootGo = new GameObject("ParkLifeRoot");
            rootGo.transform.SetParent(transform, false);
            lifeRoot = rootGo.transform;

            EnsureSharedMeshes();

            if (isLevel4) PopulateLevel4();
            else if (sceneName == "Park_Prototype") PopulateLevel1();
            else if (sceneName == "Level2_Rio") PopulateLevel2();
            else if (sceneName == "Level3_Mercado") PopulateLevel3();

            SpawnSkyFlock();
            SpawnPlazaPigeons();
        }

        private void Start()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            playerTransform = pc != null ? pc.transform : null;
            if (environment != null) currentHealth = environment.Health01;
        }

        private void OnHealthChanged(float health01) => currentHealth = Mathf.Clamp01(health01);

        // ------------------------------------------------------------------ ELENCO POR NIVEL

        private void PopulateLevel1()
        {
            // Frente al jugador (0,0,0) mirando hacia +Z: familias, paseadores, parejas conversando y corredor desde 0%
            ParkActor fgParent = SpawnCitizen(0f, false, 1.24f, 1.06f, new[]
            {
                new Vector3(2.4f, 0f, 7.5f), new Vector3(2.4f, 0f, 21.5f),
                new Vector3(-4.5f, 0f, 23.8f), new Vector3(-1.4f, 0f, 11.0f)
            });
            SpawnFollowerChild(fgParent, 0f, new Vector3(-0.85f, 0f, 0.35f));

            ParkActor fgWalker = SpawnCitizen(0f, false, 1.36f, 1.08f, new[]
            {
                new Vector3(-7.5f, 0f, 6.5f), new Vector3(8.5f, 0f, 6.5f),
                new Vector3(8.5f, 0f, -3.2f), new Vector3(-7.5f, 0f, -3.2f)
            });
            SpawnDog(fgWalker, UiKit.Hex("#C88D48"), UiKit.Hex("#E05A47"), 1.0f, new Vector3(0.85f, 0f, 0.55f));

            SpawnChattingPair(0f, new Vector3(-5.6f, 0f, 10.5f), 1.30f, 28f);
            SpawnChattingPair(0f, new Vector3(6.2f, 0f, 14.8f), 1.28f, 325f);

            SpawnCitizen(0f, false, 2.30f, 1.06f, new[]
            {
                new Vector3(3.2f, 0f, 13.5f), new Vector3(25.0f, 0f, 1.5f),
                new Vector3(1.5f, 0f, -28.0f), new Vector3(-25.0f, 0f, 1.5f)
            });

            ParkActor swWalker = SpawnCitizen(0f, false, 1.30f, 1.04f, new[]
            {
                new Vector3(-8.5f, 0f, -10.5f), new Vector3(-22.0f, 0f, -10.5f),
                new Vector3(-22.0f, 0f, -26.0f), new Vector3(-8.5f, 0f, -26.0f)
            });
            SpawnDog(swWalker, UiKit.Hex("#A5673E"), UiKit.Hex("#50A864"), 0.90f, new Vector3(0.75f, 0f, 0.45f));

            ParkActor pondWalker = SpawnCitizen(0f, false, 1.32f, 1.05f, new[]
            {
                new Vector3(11.5f, 0f, -5.5f), new Vector3(11.5f, 0f, -18.5f),
                new Vector3(24.0f, 0f, -18.5f), new Vector3(24.0f, 0f, -5.5f)
            });
            SpawnDog(pondWalker, UiKit.Hex("#7B5033"), UiKit.Hex("#39A0ED"), 0.88f, new Vector3(-0.82f, 0f, 0.45f));

            // Área infantil (-19, 24.5) y tiendas (18.5, 18.5) activas desde el inicio
            SpawnCitizen(0f, false, 1.08f, 1.04f, new[]
            {
                new Vector3(-13.8f, 0f, 21.8f), new Vector3(-15.5f, 0f, 20.6f),
                new Vector3(-21.5f, 0f, 20.6f), new Vector3(-18.5f, 0f, 21.6f)
            });
            SpawnCitizen(0f, true, 1.72f, 0.68f, new[]
            {
                new Vector3(-22.0f, 0f, 22.8f), new Vector3(-16.2f, 0f, 24.6f),
                new Vector3(-15.8f, 0f, 21.6f), new Vector3(-19.5f, 0f, 22.2f)
            });
            SpawnCitizen(0f, true, 1.85f, 0.66f, new[]
            {
                new Vector3(-16.8f, 0f, 25.0f), new Vector3(-21.2f, 0f, 22.4f),
                new Vector3(-18.6f, 0f, 26.8f), new Vector3(-16.0f, 0f, 23.0f)
            });

            SpawnCitizen(0f, false, 1.18f, 1.05f, new[]
            {
                new Vector3(15.2f, 0f, 19.0f), new Vector3(18.5f, 0f, 16.5f),
                new Vector3(15.0f, 0f, 15.8f), new Vector3(13.2f, 0f, 18.5f)
            });
            SpawnCitizen(0f, false, 1.22f, 1.04f, new[]
            {
                new Vector3(21.2f, 0f, 18.4f), new Vector3(22.2f, 0f, 15.6f),
                new Vector3(18.6f, 0f, 15.2f), new Vector3(20.6f, 0f, 17.6f)
            });

            // Dos vecinos con diálogo interactivo (collider trigger sin bloqueo físico)
            SpawnFriendlyTalker(new Vector3(16.4f, 0f, 18.6f), 220f, 1.06f, "Lucía", "Vendedora del Kiosco", new[]
            {
                "¡Qué alegría verte limpiar el parque! Si encuentras vasitos o botellas por las mesas, el tacho azul es el de plástico.",
                "Cada vez que limpias una zona llegan más familias y pajaritos a disfrutar las áreas verdes."
            });
            SpawnFriendlyTalker(new Vector3(-4.8f, 0f, 22.8f), 155f, 1.07f, "Carlos", "Vecino del parque", new[]
            {
                "Vengo a caminar por la fuente casi todas las tardes. ¡Con la ayuda de todos el parque central vuelve a brillar!",
                "Recuerda usar las teclas 1 al 6 o Q para elegir rápido el residuo en tu mochila frente a los tachos."
            });

            // Olas progresivas al avanzar la limpieza (16% .. 48%)
            SpawnCitizen(0.16f, true, 1.68f, 0.67f, new[]
            {
                new Vector3(-20.5f, 0f, 20.8f), new Vector3(-23.5f, 0f, 23.8f),
                new Vector3(-19.0f, 0f, 24.2f), new Vector3(-17.0f, 0f, 20.8f)
            });
            SpawnStandingCitizen(0.20f, false, 1.06f, new Vector3(-14.6f, 0f, 24.2f), 90f, false);
            SpawnChattingPair(0.22f, new Vector3(14.2f, 0f, 16.5f), 1.25f, 45f);

            ParkActor shopParent = SpawnCitizen(0.28f, false, 1.18f, 1.05f, new[]
            {
                new Vector3(13.0f, 0f, 21.0f), new Vector3(13.5f, 0f, 15.0f),
                new Vector3(19.2f, 0f, 14.8f), new Vector3(16.0f, 0f, 15.2f)
            });
            SpawnFollowerChild(shopParent, 0.28f, new Vector3(0.85f, 0f, -0.3f));

            ParkActor coupleA = SpawnCitizen(0.38f, false, 1.12f, 1.06f, new[]
            {
                new Vector3(-4.2f, 0f, 28.0f), new Vector3(0f, 0f, 32.5f),
                new Vector3(4.2f, 0f, 28.0f), new Vector3(0f, 0f, 23.5f)
            });
            SpawnCitizen(0.38f, false, 1.12f, 1.04f, new[]
            {
                new Vector3(-5.0f, 0f, 28.4f), new Vector3(0.4f, 0f, 33.2f),
                new Vector3(5.0f, 0f, 27.6f), new Vector3(-0.4f, 0f, 22.8f)
            });
            coupleA.pauseTimer = 1.0f;

            SpawnCitizen(0.46f, false, 1.24f, 1.06f, new[]
            {
                new Vector3(-8.5f, 0f, 16.0f), new Vector3(4.5f, 0f, 14.5f),
                new Vector3(10.5f, 0f, 22.0f), new Vector3(2.5f, 0f, 33.0f)
            });
        }

        private void PopulateLevel2()
        {
            // Frente al jugador (0,0,0) mirando hacia +Z + puente, orillas y mirador desde 0%
            ParkActor northFamily = SpawnCitizen(0f, false, 1.20f, 1.06f, new[]
            {
                new Vector3(-2.8f, 0f, 8.5f), new Vector3(-2.8f, 0f, 22.0f),
                new Vector3(12.0f, 0f, 22.0f), new Vector3(12.0f, 0f, 8.5f)
            });
            SpawnFollowerChild(northFamily, 0f, new Vector3(0.84f, 0f, 0.35f));

            ParkActor fgWalker = SpawnCitizen(0f, false, 1.32f, 1.07f, new[]
            {
                new Vector3(-11.0f, 0f, 6.5f), new Vector3(12.0f, 0f, 6.5f),
                new Vector3(12.0f, 0f, 14.5f), new Vector3(-11.0f, 0f, 14.5f)
            });
            SpawnDog(fgWalker, UiKit.Hex("#B87D44"), UiKit.Hex("#E05A47"), 0.96f, new Vector3(0.80f, 0f, 0.42f));

            SpawnChattingPair(0f, new Vector3(6.4f, 0f, 10.2f), 1.30f, 315f);
            SpawnChattingPair(0f, new Vector3(-8.2f, 0f, 13.5f), 1.30f, 42f);

            SpawnCitizen(0f, false, 2.25f, 1.06f, new[]
            {
                new Vector3(2.5f, 0f, 16.0f), new Vector3(24.0f, 0f, 16.0f),
                new Vector3(24.0f, 0f, 24.0f), new Vector3(-24.0f, 0f, 24.0f),
                new Vector3(-24.0f, 0f, 16.0f)
            });

            ParkActor bridgeWalker = SpawnCitizen(0f, false, 1.35f, 1.08f, new[]
            {
                new Vector3(1.1f, 0f, -29.5f), new Vector3(1.1f, 0f, -16.0f),
                new Vector3(16.0f, 0f, -16.0f), new Vector3(1.1f, 0f, -16.0f),
                new Vector3(1.1f, 0f, -29.5f), new Vector3(-12.0f, 0f, -31.5f)
            });
            SpawnDog(bridgeWalker, UiKit.Hex("#DFC496"), UiKit.Hex("#20944F"), 0.94f, new Vector3(0.82f, 0f, 0.38f));

            ParkActor riverFather = SpawnCitizen(0f, false, 1.18f, 1.05f, new[]
            {
                new Vector3(-22.0f, 0f, -16.6f), new Vector3(-4.5f, 0f, -16.6f),
                new Vector3(12.0f, 0f, -16.6f), new Vector3(-4.5f, 0f, -16.6f)
            });
            SpawnFollowerChild(riverFather, 0f, new Vector3(0.85f, 0f, 0.35f));

            SpawnCitizen(0f, false, 1.26f, 1.05f, new[]
            {
                new Vector3(22.0f, 0f, -31.5f), new Vector3(-4.0f, 0f, -31.5f),
                new Vector3(-22.0f, 0f, -31.5f), new Vector3(8.0f, 0f, -31.5f)
            });

            ParkActor swRiverWalker = SpawnCitizen(0f, false, 1.34f, 1.06f, new[]
            {
                new Vector3(-24.0f, 0f, -31.5f), new Vector3(-1.1f, 0f, -31.5f),
                new Vector3(-1.1f, 0f, -15.5f), new Vector3(-18.0f, 0f, -15.5f)
            });
            SpawnDog(swRiverWalker, UiKit.Hex("#6C4C35"), UiKit.Hex("#39A0ED"), 0.88f, new Vector3(-0.78f, 0f, 0.45f));

            SpawnCitizen(0f, false, 1.16f, 1.05f, new[]
            {
                new Vector3(22.5f, 0f, -8.5f), new Vector3(12.0f, 0f, -5.0f),
                new Vector3(9.5f, 0f, -15.5f), new Vector3(22.5f, 0f, -15.5f)
            });

            SpawnFriendlyTalker(new Vector3(5.4f, 0f, 5.8f), 210f, 1.06f, "Rosa", "Observadora de aves", new[]
            {
                "Cuando la ribera del Mantaro queda libre de plásticos, más golondrinas y gorriones bajan cerca del río.",
                "¡Cruza también el puente de madera al sur porque el agua suele arrastrar botellas hasta ambas orillas!"
            });
            SpawnFriendlyTalker(new Vector3(-4.2f, 0f, -14.8f), 25f, 1.07f, "Pedro", "Vecino de la ribera", new[]
            {
                "Gracias por cuidar nuestro río. Separa los envases de vidrio en el contenedor verde junto al puente.",
                "Las familias del valle disfrutan caminar por la baranda cuando todo está limpio."
            });

            // Olas progresivas (18% .. 50%)
            SpawnCitizen(0.18f, false, 1.06f, 1.05f, new[]
            {
                new Vector3(8.0f, 0f, -17.2f), new Vector3(18.0f, 0f, -17.2f),
                new Vector3(28.0f, 0f, -17.2f), new Vector3(16.0f, 0f, -17.2f)
            });
            SpawnCitizen(0.18f, false, 1.06f, 1.04f, new[]
            {
                new Vector3(7.2f, 0f, -16.5f), new Vector3(17.2f, 0f, -16.5f),
                new Vector3(27.2f, 0f, -16.5f), new Vector3(15.2f, 0f, -16.5f)
            });

            SpawnCitizen(0.26f, false, 1.24f, 1.05f, new[]
            {
                new Vector3(-16.0f, 0f, -5.5f), new Vector3(-2.5f, 0f, -5.5f),
                new Vector3(-2.5f, 0f, -14.5f), new Vector3(-16.0f, 0f, -14.5f)
            });

            ParkActor nwMom = SpawnCitizen(0.34f, false, 1.18f, 1.05f, new[]
            {
                new Vector3(-18.0f, 0f, 18.0f), new Vector3(-7.0f, 0f, 10.0f),
                new Vector3(-7.0f, 0f, 24.0f), new Vector3(-20.0f, 0f, 26.0f)
            });
            SpawnFollowerChild(nwMom, 0.34f, new Vector3(-0.82f, 0f, 0.3f));

            ParkActor southWalker = SpawnCitizen(0.42f, false, 1.24f, 1.06f, new[]
            {
                new Vector3(6.0f, 0f, -34.5f), new Vector3(26.0f, 0f, -34.5f),
                new Vector3(26.0f, 0f, -30.5f), new Vector3(8.0f, 0f, -30.5f)
            });
            SpawnDog(southWalker, UiKit.Hex("#A5673E"), UiKit.Hex("#E05A47"), 0.90f, new Vector3(0.8f, 0f, 0.35f));

            SpawnChattingPair(0.50f, new Vector3(21.0f, 0f, 24.0f), 1.28f, 120f);
        }

        private void PopulateLevel3()
        {
            // Plaza y Mercado: compradores frente al jugador, feriantes, fuente y turistas desde 0%
            SpawnCitizen(0f, false, 1.26f, 1.06f, new[]
            {
                new Vector3(2.6f, 0f, 6.5f), new Vector3(2.6f, 0f, 22.0f),
                new Vector3(9.5f, 0f, 22.0f), new Vector3(9.5f, 0f, 9.5f)
            });

            ParkActor fgParent = SpawnCitizen(0f, false, 1.20f, 1.05f, new[]
            {
                new Vector3(-2.8f, 0f, 10.5f), new Vector3(-2.8f, 0f, 24.0f),
                new Vector3(-8.5f, 0f, 20.0f), new Vector3(-2.8f, 0f, 10.5f)
            });
            SpawnFollowerChild(fgParent, 0f, new Vector3(-0.84f, 0f, 0.34f));

            SpawnChattingPair(0f, new Vector3(-5.4f, 0f, 8.2f), 1.30f, 30f);
            SpawnChattingPair(0f, new Vector3(5.8f, 0f, 12.6f), 1.30f, 330f);

            ParkActor plazaWalker = SpawnCitizen(0f, false, 1.35f, 1.08f, new[]
            {
                new Vector3(8.5f, 0f, 7.0f), new Vector3(12.0f, 0f, -10.0f),
                new Vector3(-12.0f, 0f, -10.0f), new Vector3(-12.0f, 0f, 10.0f)
            });
            SpawnDog(plazaWalker, UiKit.Hex("#C58C4A"), UiKit.Hex("#20944F"), 0.96f, new Vector3(0.82f, 0f, 0.45f));

            // 4 comerciantes junto a los puestos de rayas verde/blanco
            SpawnStandingCitizen(0f, false, 1.05f, new Vector3(8.2f, 0f, 26.8f), 270f, true);
            SpawnStandingCitizen(0f, false, 1.05f, new Vector3(-8.2f, 0f, 26.8f), 90f, true);
            SpawnCitizen(0f, false, 0.88f, 1.04f, new[]
            {
                new Vector3(8.2f, 0f, 30.8f), new Vector3(8.8f, 0f, 29.2f),
                new Vector3(7.6f, 0f, 32.0f)
            });
            SpawnCitizen(0f, false, 0.88f, 1.04f, new[]
            {
                new Vector3(-8.2f, 0f, 30.8f), new Vector3(-8.8f, 0f, 29.2f),
                new Vector3(-7.6f, 0f, 32.0f)
            });

            // 2 compradores dando vuelta alrededor de la fuente
            SpawnCitizen(0f, false, 1.16f, 1.05f, MakeCircleWaypoints(new Vector3(0f, 0f, 28f), 6.2f, 8, false));
            SpawnCitizen(0f, false, 1.12f, 1.04f, MakeCircleWaypoints(new Vector3(0f, 0f, 28f), 6.8f, 8, true));

            ParkActor aveWalker = SpawnCitizen(0f, false, 1.32f, 1.05f, new[]
            {
                new Vector3(20.0f, 0f, 2.5f), new Vector3(7.5f, 0f, 2.5f),
                new Vector3(7.5f, 0f, 17.0f), new Vector3(20.0f, 0f, 17.0f)
            });
            SpawnDog(aveWalker, UiKit.Hex("#7E5538"), UiKit.Hex("#E05A47"), 0.88f, new Vector3(-0.78f, 0f, 0.42f));

            ParkActor westWalker = SpawnCitizen(0f, false, 1.26f, 1.05f, new[]
            {
                new Vector3(-15.0f, 0f, -4.0f), new Vector3(-15.0f, 0f, 14.0f),
                new Vector3(-8.0f, 0f, 14.0f), new Vector3(-8.0f, 0f, -4.0f)
            });
            SpawnDog(westWalker, UiKit.Hex("#DFC496"), UiKit.Hex("#39A0ED"), 0.90f, new Vector3(0.80f, 0f, 0.35f));

            SpawnFriendlyTalker(new Vector3(6.2f, 0f, 24.4f), 225f, 1.06f, "Doña Carmen", "Comerciante de frutas", new[]
            {
                "¡Buenos días! Aquí se juntan muchas cáscaras y cajas después de la feria. El tacho marrón es para lo orgánico y el blanco para cartón.",
                "¡Cuando terminemos de ordenar la plaza volverá a llenarse de visitantes frente a la catedral!"
            });
            SpawnFriendlyTalker(new Vector3(-4.6f, 0f, 14.5f), 165f, 1.07f, "Javier", "Turista en Huancayo", new[]
            {
                "Me encanta la arquitectura colonial y el mercado al aire libre, ¡mucho más aún ver a alguien dejándola impecable!",
                "Si ves pilas o envases peligrosos cerca de los puestos, llévalos siempre al tacho rojo."
            });

            // Olas progresivas (18% .. 52%)
            SpawnCitizen(0.18f, false, 0.90f, 1.04f, new[]
            {
                new Vector3(-6.2f, 0f, 34.8f), new Vector3(-3.6f, 0f, 35.4f),
                new Vector3(-5.4f, 0f, 33.2f)
            });
            SpawnCitizen(0.18f, false, 0.90f, 1.04f, new[]
            {
                new Vector3(6.2f, 0f, 34.8f), new Vector3(3.6f, 0f, 35.4f),
                new Vector3(5.4f, 0f, 33.2f)
            });

            ParkActor mParent = SpawnCitizen(0.26f, false, 1.18f, 1.06f, new[]
            {
                new Vector3(0f, 0f, 21f), new Vector3(-6.4f, 0f, 26f),
                new Vector3(0f, 0f, 34f), new Vector3(6.4f, 0f, 26f)
            });
            SpawnFollowerChild(mParent, 0.26f, new Vector3(-0.85f, 0f, 0.35f));

            SpawnStandingCitizen(0.36f, false, 1.05f, new Vector3(-4.2f, 0f, 35.4f), 0f, false);
            SpawnStandingCitizen(0.36f, false, 1.05f, new Vector3(4.2f, 0f, 35.4f), 0f, false);
            SpawnChattingPair(0.42f, new Vector3(4.2f, 0f, 22.8f), 1.25f, 70f);

            SpawnCitizen(0.50f, false, 1.12f, 1.05f, new[]
            {
                new Vector3(-16f, 0f, -8f), new Vector3(-5f, 0f, 16f),
                new Vector3(5f, 0f, 16f), new Vector3(-5f, 0f, 16f)
            });
            SpawnCitizen(0.52f, false, 1.10f, 1.04f, new[]
            {
                new Vector3(-17f, 0f, -8.5f), new Vector3(-6f, 0f, 15.5f),
                new Vector3(4f, 0f, 15.5f), new Vector3(-6f, 0f, 15.5f)
            });
        }

        private void PopulateLevel4()
        {
            // Parque Recreativo (Modo Libre): anillo circular frente al jugador, juegos NO, piscinas NE, jardín SO y cancha SE desde 0%
            ParkActor ringWalkerA = SpawnCitizen(0f, false, 1.36f, 1.08f, new[]
            {
                new Vector3(0f, 0f, 11.8f), new Vector3(8.3f, 0f, 8.3f),
                new Vector3(11.8f, 0f, 0f), new Vector3(8.3f, 0f, -8.3f),
                new Vector3(0f, 0f, -11.8f), new Vector3(-8.3f, 0f, -8.3f),
                new Vector3(-11.8f, 0f, 0f), new Vector3(-8.3f, 0f, 8.3f)
            });
            SpawnDog(ringWalkerA, UiKit.Hex("#C88D48"), UiKit.Hex("#2E9BA8"), 0.98f, new Vector3(0.84f, 0f, 0.45f));

            ParkActor ringWalkerB = SpawnCitizen(0f, false, 1.30f, 1.06f, new[]
            {
                new Vector3(-8.5f, 0f, 8.2f), new Vector3(-11.8f, 0f, 0f),
                new Vector3(-8.3f, 0f, -8.3f), new Vector3(0f, 0f, -11.8f),
                new Vector3(8.3f, 0f, -8.3f), new Vector3(11.8f, 0f, 0f),
                new Vector3(8.3f, 0f, 8.3f), new Vector3(0f, 0f, 11.8f)
            });
            SpawnDog(ringWalkerB, UiKit.Hex("#785134"), UiKit.Hex("#E05A47"), 0.90f, new Vector3(-0.78f, 0f, 0.42f));

            SpawnCitizen(0f, false, 2.32f, 1.07f, new[]
            {
                new Vector3(8.5f, 0f, 8.2f), new Vector3(0f, 0f, 11.8f),
                new Vector3(-8.3f, 0f, 8.3f), new Vector3(-11.8f, 0f, 0f),
                new Vector3(-8.3f, 0f, -8.3f), new Vector3(0f, 0f, -11.8f),
                new Vector3(8.3f, 0f, -8.3f), new Vector3(11.8f, 0f, 0f)
            });

            // Dos parejas conversando frente a la entrada (despejadas de las islas)
            SpawnChattingPair(0f, new Vector3(4.2f, 0f, 10.2f), 1.28f, 305f);
            SpawnChattingPair(0f, new Vector3(-4.2f, 0f, 10.2f), 1.28f, 55f);

            // Juegos infantiles NO activos desde 0%
            SpawnCitizen(0f, false, 1.08f, 1.05f, new[]
            {
                new Vector3(-16.0f, 0f, 20.5f), new Vector3(-24.0f, 0f, 20.5f),
                new Vector3(-29.0f, 0f, 21.5f), new Vector3(-21.0f, 0f, 20.5f)
            });
            SpawnCitizen(0f, true, 1.82f, 0.70f, new[]
            {
                new Vector3(-27.5f, 0f, 22.0f), new Vector3(-17.5f, 0f, 22.5f),
                new Vector3(-21.0f, 0f, 20.2f), new Vector3(-25.5f, 0f, 23.0f)
            });
            SpawnCitizen(0f, true, 1.75f, 0.68f, new[]
            {
                new Vector3(-23.0f, 0f, 18.2f), new Vector3(-24.2f, 0f, 22.2f),
                new Vector3(-19.0f, 0f, 21.2f), new Vector3(-23.0f, 0f, 18.2f)
            });

            // Visitantes en piscina NE y futbolistas/trotador en cancha SE desde 0%
            SpawnCitizen(0f, false, 1.12f, 1.05f, new[]
            {
                new Vector3(14.5f, 0f, 17.8f), new Vector3(22.5f, 0f, 17.6f),
                new Vector3(31.2f, 0f, 18.0f), new Vector3(22.5f, 0f, 17.6f)
            });
            SpawnCitizen(0f, false, 1.08f, 1.04f, new[]
            {
                new Vector3(14.2f, 0f, 31.2f), new Vector3(25.5f, 0f, 31.0f),
                new Vector3(31.8f, 0f, 27.5f), new Vector3(25.5f, 0f, 31.0f)
            });

            SpawnCitizen(0f, false, 2.25f, 1.06f, new[]
            {
                new Vector3(13.8f, 0f, -18.0f), new Vector3(32.2f, 0f, -18.0f),
                new Vector3(32.2f, 0f, -30.0f), new Vector3(13.8f, 0f, -30.0f)
            });
            SpawnCitizen(0f, false, 2.15f, 1.05f, new[]
            {
                new Vector3(16.5f, 0f, -21.0f), new Vector3(29.5f, 0f, -27.0f),
                new Vector3(29.5f, 0f, -21.0f), new Vector3(16.5f, 0f, -27.0f)
            });
            SpawnCitizen(0f, false, 2.10f, 1.04f, new[]
            {
                new Vector3(29.0f, 0f, -27.5f), new Vector3(17.0f, 0f, -20.5f),
                new Vector3(23.0f, 0f, -27.5f), new Vector3(28.5f, 0f, -23.5f)
            });

            // Jardín circular SO: madre con niño + paseador con perro desde 0%
            ParkActor swParent = SpawnCitizen(0f, false, 1.15f, 1.05f, new[]
            {
                new Vector3(-17.5f, 0f, -17.5f), new Vector3(-28.5f, 0f, -17.5f),
                new Vector3(-28.5f, 0f, -28.5f), new Vector3(-17.5f, 0f, -28.5f)
            });
            SpawnFollowerChild(swParent, 0f, new Vector3(-0.82f, 0f, 0.35f));

            ParkActor gardenWalker = SpawnCitizen(0f, false, 1.24f, 1.06f, MakeCircleWaypoints(new Vector3(-23f, 0f, -23f), 7.6f, 10, false));
            SpawnDog(gardenWalker, UiKit.Hex("#A5673E"), UiKit.Hex("#50A864"), 0.88f, new Vector3(-0.78f, 0f, 0.42f));

            SpawnFriendlyTalker(new Vector3(-11.4f, 0f, 10.2f), 135f, 1.07f, "Martín", "Guía recreativo", new[]
            {
                "¡Bienvenido al Parque Recreativo! Aquí puedes jugar libremente y limpiar los juegos infantiles, piscinas, jardín y cancha.",
                "También colocamos tachos por unidad junto a las zonas para que no tengas que cruzar todo el parque."
            });
            SpawnFriendlyTalker(new Vector3(13.2f, 0f, -16.8f), 315f, 1.06f, "Sofía", "Entrenadora deportiva", new[]
            {
                "¡Cuidado con el balón en la cancha! Si lo pateas con suavidad se mueve de verdad.",
                "Entre partido y partido se juntan muchas botellas de agua; ¡el contenedor azul queda muy cerca!"
            });

            // Olas progresivas (18% .. 52%)
            SpawnCitizen(0.18f, true, 1.70f, 0.68f, new[]
            {
                new Vector3(-21.5f, 0f, 30.8f), new Vector3(-27.5f, 0f, 29.8f),
                new Vector3(-29.5f, 0f, 23.0f), new Vector3(-24.0f, 0f, 22.0f)
            });
            SpawnChattingPair(0.24f, new Vector3(-23.5f, 0f, 16.5f), 1.25f, 0f);
            SpawnChattingPair(0.32f, new Vector3(18.5f, 0f, 31.8f), 1.28f, 90f);

            ParkActor eastWalker = SpawnCitizen(0.42f, false, 1.30f, 1.06f, new[]
            {
                new Vector3(32.5f, 0f, -10.0f), new Vector3(32.5f, 0f, 10.0f),
                new Vector3(18.5f, 0f, 10.0f), new Vector3(18.5f, 0f, -10.0f)
            });
            SpawnDog(eastWalker, UiKit.Hex("#DFC496"), UiKit.Hex("#39A0ED"), 0.92f, new Vector3(0.8f, 0f, 0.35f));

            SpawnCitizen(0.52f, true, 1.78f, 0.68f, new[]
            {
                new Vector3(-16.5f, 0f, 23.5f), new Vector3(-22.0f, 0f, 24.5f),
                new Vector3(-19.5f, 0f, 20.5f)
            });
        }

        // ------------------------------------------------------------------ CONSTRUCCIÓN DE ACTORES, MASCOTAS Y AVES

        private ParkActor SpawnCitizen(float unlockHealth, bool isChild, float speed, float scale, Vector3[] waypoints)
        {
            var go = new GameObject((isChild ? "ParkKid_" : "ParkVisitor_") + actors.Count);
            go.transform.SetParent(lifeRoot, false);
            go.transform.position = waypoints[0];

            Color shirt = ShirtPalette[rng.Next(ShirtPalette.Length)];
            Color pants = PantsPalette[rng.Next(PantsPalette.Length)];
            Color skin = SkinPalette[rng.Next(SkinPalette.Length)];
            Color hair = HairPalette[rng.Next(HairPalette.Length)];
            Color shoe = UiKit.Hex("#2F3235");

            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            body.localPosition = new Vector3(0f, 0.62f, 0f);

            Transform legL = CreateLimb(go.transform, "LegL", new Vector3(-0.13f, 0.62f, 0f), limbMesh, pants, 0.62f);
            Transform legR = CreateLimb(go.transform, "LegR", new Vector3(0.13f, 0.62f, 0f), limbMesh, pants, 0.62f);
            AddPart(legL, "ShoeL", shoeMesh, shoe, new Vector3(0f, -0.62f, 0.03f), Vector3.one);
            AddPart(legR, "ShoeR", shoeMesh, shoe, new Vector3(0f, -0.62f, 0.03f), Vector3.one);

            AddPart(body, "Torso", torsoMesh, shirt, Vector3.zero, Vector3.one);
            if (!isChild && backpackMesh != null && rng.NextDouble() < 0.30)
            {
                AddPart(body, "Backpack", backpackMesh, ShirtPalette[rng.Next(ShirtPalette.Length)], new Vector3(0f, 0.14f, -0.20f), Vector3.one);
            }

            Transform headTf = AddPart(body, "Head", headMesh, skin, new Vector3(0f, 0.80f, 0f), isChild ? Vector3.one * 1.15f : Vector3.one).transform;
            AddPart(headTf, "EyeL", eyeMesh, UiKit.Hex("#262626"), new Vector3(-0.07f, -0.02f, 0.19f), Vector3.one, false);
            AddPart(headTf, "EyeR", eyeMesh, UiKit.Hex("#262626"), new Vector3(0.07f, -0.02f, 0.19f), Vector3.one, false);

            bool wearCap = isChild || rng.NextDouble() < 0.28;
            bool longHair = !wearCap && rng.NextDouble() < 0.45;
            AddPart(headTf, "Hair", hairMesh, hair, new Vector3(0f, 0.08f, -0.02f), new Vector3(1f, 0.72f, 1f));
            if (longHair) AddPart(body, "LongHair", longHairMesh, hair, new Vector3(0f, 0.44f, -0.15f), Vector3.one);
            if (wearCap)
            {
                Color capCol = ShirtPalette[rng.Next(ShirtPalette.Length)];
                AddPart(headTf, "CapDome", capDomeMesh, capCol, new Vector3(0f, 0.10f, 0f), Vector3.one);
                AddPart(headTf, "CapBrim", capBrimMesh, capCol, new Vector3(0f, 0.10f, 0.17f), Vector3.one);
            }

            Transform armL = CreateLimb(body, "ArmL", new Vector3(-0.31f, 0.56f, 0f), limbMesh, shirt, 0.48f);
            Transform armR = CreateLimb(body, "ArmR", new Vector3(0.31f, 0.56f, 0f), limbMesh, shirt, 0.48f);
            AddPart(armL, "HandL", eyeMesh, skin, new Vector3(0f, -0.50f, 0f), new Vector3(2.4f, 1.5f, 3.0f), false);
            AddPart(armR, "HandR", eyeMesh, skin, new Vector3(0f, -0.50f, 0f), new Vector3(2.4f, 1.5f, 3.0f), false);

            bool startActive = currentHealth >= unlockHealth;
            go.transform.localScale = Vector3.one * (startActive ? scale : 0.01f);
            go.SetActive(startActive);

            var actor = new ParkActor
            {
                root = go.transform,
                body = body,
                legL = legL,
                legR = legR,
                armL = armL,
                armR = armR,
                head = headTf,
                waypoints = waypoints,
                wpIndex = waypoints.Length > 1 ? 1 : 0,
                speed = speed,
                baseScale = scale,
                unlockHealth = unlockHealth,
                activeFactor = startActive ? 1f : 0f,
                stridePhase = Rand(0f, Mathf.PI * 2f),
                nextPauseAt = Rand(4.5f, 9.5f),
                isChild = isChild
            };
            actors.Add(actor);
            return actor;
        }

        private ParkActor SpawnStandingCitizen(float unlockHealth, bool isChild, float scale, Vector3 pos, float yaw, bool chatting = true)
        {
            ParkActor actor = SpawnCitizen(unlockHealth, isChild, 0f, scale, new[] { pos });
            actor.isStationary = true;
            actor.idleYaw = yaw;
            actor.isChatting = chatting;
            actor.root.rotation = Quaternion.Euler(0f, yaw, 0f);
            return actor;
        }

        private void SpawnChattingPair(float unlockHealth, Vector3 center, float separation, float axisYaw)
        {
            Vector3 axis = Quaternion.Euler(0f, axisYaw, 0f) * Vector3.forward;
            Vector3 posA = center - axis * (separation * 0.5f);
            Vector3 posB = center + axis * (separation * 0.5f);

            ParkActor a = SpawnStandingCitizen(unlockHealth, false, Rand(1.04f, 1.10f), posA, axisYaw, true);
            ParkActor b = SpawnStandingCitizen(unlockHealth, false, Rand(1.04f, 1.10f), posB, axisYaw + 180f, true);
            b.stridePhase = a.stridePhase + 2.4f;
        }

        private ParkActor SpawnFriendlyTalker(Vector3 pos, float yaw, float scale, string displayName, string role, string[] lines)
        {
            ParkActor actor = SpawnStandingCitizen(0f, false, scale, pos, yaw, false);
            CapsuleCollider col = actor.root.gameObject.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.radius = 0.55f;
            col.height = 1.8f;
            col.center = new Vector3(0f, 0.9f, 0f);

            NpcTalker talker = actor.root.gameObject.AddComponent<NpcTalker>();
            talker.Configure(displayName, role, lines);
            return actor;
        }

        private void SpawnFollowerChild(ParkActor parentActor, float unlockHealth, Vector3 localOffset)
        {
            Vector3 startPos = parentActor.root.position + localOffset;
            ParkActor kid = SpawnCitizen(unlockHealth, true, parentActor.speed * 1.15f, 0.68f, new[] { startPos });
            kid.followTarget = parentActor;
            kid.followOffset = localOffset;
        }

        private void SpawnDog(ParkActor owner, Color coatColor, Color collarColor, float scale, Vector3 sideOffset)
        {
            var go = new GameObject("ParkDog_" + dogs.Count);
            go.transform.SetParent(lifeRoot, false);
            go.transform.position = owner.root.position + sideOffset;

            AddPart(go.transform, "DogBody", dogBodyMesh, coatColor, new Vector3(0f, 0.34f, 0f), Vector3.one);
            Transform head = AddPart(go.transform, "DogHead", dogHeadMesh, coatColor, new Vector3(0f, 0.48f, 0.34f), Vector3.one).transform;
            AddPart(head, "Snout", dogSnoutMesh, Color.Lerp(coatColor, Color.white, 0.35f), new Vector3(0f, -0.03f, 0.14f), Vector3.one);
            AddPart(head, "Nose", eyeMesh, UiKit.Hex("#202022"), new Vector3(0f, -0.01f, 0.21f), Vector3.one, false);
            AddPart(head, "EarL", dogEarMesh, Color.Lerp(coatColor, Color.black, 0.25f), new Vector3(-0.09f, 0.11f, -0.02f), Vector3.one);
            AddPart(head, "EarR", dogEarMesh, Color.Lerp(coatColor, Color.black, 0.25f), new Vector3(0.09f, 0.11f, -0.02f), Vector3.one);

            Transform collar = AddPart(go.transform, "Collar", dogSnoutMesh, collarColor, new Vector3(0f, 0.42f, 0.24f), new Vector3(1.1f, 1.2f, 0.6f), false).transform;

            var tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(go.transform, false);
            tailPivot.localPosition = new Vector3(0f, 0.40f, -0.28f);
            tailPivot.localRotation = Quaternion.Euler(35f, 0f, 0f);
            AddPart(tailPivot, "Tail", dogTailMesh, coatColor, Vector3.zero, Vector3.one);

            Transform legFL = CreateLimb(go.transform, "LegFL", new Vector3(-0.10f, 0.28f, 0.20f), dogLegMesh, coatColor, 0.28f);
            Transform legFR = CreateLimb(go.transform, "LegFR", new Vector3(0.10f, 0.28f, 0.20f), dogLegMesh, coatColor, 0.28f);
            Transform legBL = CreateLimb(go.transform, "LegBL", new Vector3(-0.10f, 0.28f, -0.20f), dogLegMesh, coatColor, 0.28f);
            Transform legBR = CreateLimb(go.transform, "LegBR", new Vector3(0.10f, 0.28f, -0.20f), dogLegMesh, coatColor, 0.28f);

            var leashGo = new GameObject("Leash_" + dogs.Count);
            leashGo.transform.SetParent(lifeRoot, false);
            AddPart(leashGo.transform, "Cord", leashUnitMesh, collarColor, Vector3.zero, Vector3.one, false);

            bool active = owner.root.gameObject.activeSelf;
            go.SetActive(active);
            leashGo.SetActive(active);
            go.transform.localScale = Vector3.one * scale;

            dogs.Add(new DogCompanion
            {
                root = go.transform,
                tail = tailPivot,
                collar = collar,
                legFL = legFL,
                legFR = legFR,
                legBL = legBL,
                legBR = legBR,
                leash = leashGo.transform,
                owner = owner,
                baseScale = scale,
                sideOffset = sideOffset
            });
        }

        private void SpawnSkyFlock()
        {
            Color[] birdColors =
            {
                UiKit.Hex("#F5F7FA"), // paloma blanca
                UiKit.Hex("#8EA3B8"), // golondrina gris-azulada
                UiKit.Hex("#B5895C")  // gorrión andino
            };

            const int count = 20;
            for (int i = 0; i < count; i++)
            {
                float unlock = i < 10 ? 0f : Mathf.Lerp(0.15f, 0.78f, (float)(i - 10) / (count - 11));
                Color mainCol = birdColors[i % birdColors.Length];
                Color wingCol = Color.Lerp(mainCol, UiKit.Hex("#3E4A56"), 0.22f);

                Transform birdRoot = BuildBirdVisual("SkyBird_" + i, mainCol, wingCol, out Transform wingL, out Transform wingR);
                float scale = Rand(1.35f, 1.80f);
                bool active = currentHealth >= unlock;
                birdRoot.localScale = Vector3.one * scale;
                birdRoot.gameObject.SetActive(active);

                skyBirds.Add(new SkyBird
                {
                    root = birdRoot,
                    wingL = wingL,
                    wingR = wingR,
                    center = new Vector3(Rand(-6f, 6f), 0f, Rand(-6f, 12f)),
                    radiusX = Rand(16f, 34f),
                    radiusZ = Rand(16f, 32f),
                    baseY = Rand(6.8f, 16.5f),
                    angularSpeed = (i % 2 == 0 ? 1f : -1f) * Rand(0.18f, 0.34f),
                    phase = Rand(0f, Mathf.PI * 2f),
                    flapPhase = Rand(0f, Mathf.PI * 2f),
                    glideCycleOffset = Rand(0f, 10f),
                    baseScale = scale,
                    unlockHealth = unlock,
                    figureEight = i % 3 == 0
                });
            }
        }

        private void SpawnPlazaPigeons()
        {
            Vector3 plazaCenter = LevelCatalog.IsLevel4Active
                ? new Vector3(-23f, 0f, -23f)
                : new Vector3(0f, 0f, 28f);
            float[] unlocks = { 0f, 0f, 0f, 0f, 0.25f, 0.45f };
            for (int i = 0; i < unlocks.Length; i++)
            {
                Color pigeonBody = i % 2 == 0 ? UiKit.Hex("#C5CED6") : UiKit.Hex("#E7ECEF");
                Color pigeonWing = UiKit.Hex("#6C7C8C");
                Transform birdRoot = BuildBirdVisual("PlazaPigeon_" + i, pigeonBody, pigeonWing, out Transform wingL, out Transform wingR);

                Vector3 startSpot = PickPlazaSpot(plazaCenter);
                float scale = Rand(0.85f, 1.05f);
                bool active = currentHealth >= unlocks[i];
                birdRoot.position = startSpot;
                birdRoot.localScale = Vector3.one * scale;
                birdRoot.gameObject.SetActive(active);

                groundBirds.Add(new GroundBird
                {
                    root = birdRoot,
                    wingL = wingL,
                    wingR = wingR,
                    plazaCenter = plazaCenter,
                    fromPos = startSpot,
                    toPos = PickPlazaSpot(plazaCenter),
                    hopPhase = Rand(0f, Mathf.PI * 2f),
                    peckTimer = Rand(0.5f, 2.5f),
                    unlockHealth = unlocks[i],
                    baseScale = scale
                });
            }
        }

        private Transform BuildBirdVisual(string objName, Color bodyColor, Color wingColor, out Transform wingL, out Transform wingR)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(lifeRoot, false);

            AddPart(go.transform, "Body", birdBodyMesh, bodyColor, Vector3.zero, Vector3.one, false);
            MeshRenderer beakMr = AddPart(go.transform, "Beak", birdBeakMesh, UiKit.Hex("#E8A435"), new Vector3(0f, 0.01f, 0.18f), Vector3.one, false);
            beakMr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var pL = new GameObject("WingLPivot").transform;
            pL.SetParent(go.transform, false);
            pL.localPosition = new Vector3(-0.07f, 0.02f, 0f);
            AddPart(pL, "WingL", birdWingMesh, wingColor, new Vector3(-0.24f, 0f, 0f), new Vector3(-1f, 1f, 1f), false);

            var pR = new GameObject("WingRPivot").transform;
            pR.SetParent(go.transform, false);
            pR.localPosition = new Vector3(0.07f, 0.02f, 0f);
            AddPart(pR, "WingR", birdWingMesh, wingColor, new Vector3(0.24f, 0f, 0f), Vector3.one, false);

            wingL = pL;
            wingR = pR;
            return go.transform;
        }

        // ------------------------------------------------------------------ ANIMACIÓN EN TIEMPO REAL

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float time = Time.time;
            UpdateActors(dt, time);
            UpdateDogs(dt, time);
            UpdateSkyBirds(dt, time);
            UpdateGroundBirds(dt, time);
        }

        private void UpdateActors(float dt, float time)
        {
            Vector3 playerPos = playerTransform != null ? playerTransform.position : new Vector3(999f, 0f, 999f);

            for (int i = 0; i < actors.Count; i++)
            {
                ParkActor a = actors[i];
                if (a.root == null) continue;

                bool unlocked = currentHealth >= a.unlockHealth;
                if (unlocked && !a.root.gameObject.activeSelf) a.root.gameObject.SetActive(true);
                if (!unlocked && !a.root.gameObject.activeSelf) continue;

                a.activeFactor = Mathf.MoveTowards(a.activeFactor, unlocked ? 1f : 0f, dt * 1.4f);
                a.root.localScale = Vector3.one * (a.baseScale * Mathf.Max(0.01f, a.activeFactor));
                if (!unlocked && a.activeFactor <= 0.02f)
                {
                    a.root.gameObject.SetActive(false);
                    continue;
                }

                Vector3 pos = a.root.position;
                if (a.isStationary)
                {
                    Quaternion desiredRot = Quaternion.Euler(0f, a.idleYaw, 0f);
                    if (!a.isChatting && playerTransform != null)
                    {
                        Vector3 toPlayer = playerPos - pos;
                        toPlayer.y = 0f;
                        if (toPlayer.sqrMagnitude > 0.04f && toPlayer.sqrMagnitude < 20.25f)
                        {
                            desiredRot = Quaternion.LookRotation(toPlayer.normalized);
                        }
                    }
                    a.root.rotation = Quaternion.Slerp(a.root.rotation, desiredRot, dt * 5f);
                    AnimateHumanoidChat(a, time, i, dt);
                    continue;
                }

                Vector3 targetPos;
                if (a.followTarget != null && a.followTarget.root != null && a.followTarget.root.gameObject.activeSelf)
                {
                    targetPos = a.followTarget.root.TransformPoint(a.followOffset);
                }
                else
                {
                    targetPos = a.waypoints[a.wpIndex];
                }

                Vector3 toTarget = targetPos - pos;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (a.pauseTimer > 0f && a.followTarget == null)
                {
                    a.pauseTimer -= dt;
                    AnimateHumanoidIdle(a, time);
                    continue;
                }

                if (a.followTarget == null && dist < 0.45f)
                {
                    a.wpIndex = (a.wpIndex + 1) % a.waypoints.Length;
                    if (rng.NextDouble() < 0.45) a.pauseTimer = Rand(1.4f, 3.2f);
                    AnimateHumanoidIdle(a, time);
                    continue;
                }

                if (a.followTarget != null && dist < 0.25f)
                {
                    a.root.rotation = Quaternion.Slerp(a.root.rotation, a.followTarget.root.rotation, dt * 6f);
                    AnimateHumanoidIdle(a, time);
                    continue;
                }

                Vector3 moveDir = toTarget / Mathf.Max(0.001f, dist);

                // Desvío amable si el jugador se acerca mucho (sin colliders físicos)
                Vector3 fromPlayer = pos - playerPos;
                fromPlayer.y = 0f;
                float pDist = fromPlayer.magnitude;
                if (pDist < 2.1f && pDist > 0.01f)
                {
                    moveDir = (moveDir + (fromPlayer / pDist) * 0.85f).normalized;
                }

                float moveSpeed = a.followTarget != null ? Mathf.Min(a.speed, dist * 3.5f) : a.speed;
                pos += moveDir * (moveSpeed * dt);
                pos.y = 0f;
                a.root.position = pos;

                if (moveDir.sqrMagnitude > 0.001f)
                {
                    Quaternion desired = Quaternion.LookRotation(moveDir);
                    a.root.rotation = Quaternion.Slerp(a.root.rotation, desired, dt * 7f);
                }

                a.moveElapsed += dt;
                if (a.followTarget == null && a.moveElapsed >= a.nextPauseAt)
                {
                    a.moveElapsed = 0f;
                    a.nextPauseAt = Rand(5.0f, 11.0f);
                    a.pauseTimer = Rand(1.2f, 2.8f);
                }

                float freq = a.isChild ? 8.8f : (moveSpeed > 2.0f ? 9.2f : 6.2f);
                a.stridePhase += dt * freq * Mathf.Clamp01(moveSpeed / Mathf.Max(0.2f, a.speed));
                float swing = Mathf.Sin(a.stridePhase) * (moveSpeed > 2.0f ? 34f : 24f);
                a.legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                a.legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                a.armL.localRotation = Quaternion.Euler(-swing * 0.72f, 0f, 0f);
                a.armR.localRotation = Quaternion.Euler(swing * 0.72f, 0f, 0f);
                a.body.localPosition = new Vector3(0f, 0.62f + Mathf.Abs(Mathf.Sin(a.stridePhase)) * 0.032f, 0f);
                a.head.localRotation = Quaternion.Euler(Mathf.Sin(time * 2.4f + i) * 3f, Mathf.Sin(time * 0.9f + i) * 6f, 0f);
            }
        }

        private static void AnimateHumanoidChat(ParkActor a, float time, int index, float dt)
        {
            float blend = dt * 6f;
            a.legL.localRotation = Quaternion.Slerp(a.legL.localRotation, Quaternion.identity, blend);
            a.legR.localRotation = Quaternion.Slerp(a.legR.localRotation, Quaternion.identity, blend);
            a.body.localPosition = new Vector3(0f, 0.62f + Mathf.Sin(time * 2.1f + a.stridePhase) * 0.014f, 0f);

            if (a.isChatting)
            {
                float gA = Mathf.Max(0f, Mathf.Sin(time * 2.2f + a.stridePhase));
                float gB = Mathf.Max(0f, Mathf.Sin(time * 2.2f + a.stridePhase + 2.4f));
                a.armL.localRotation = Quaternion.Slerp(a.armL.localRotation, Quaternion.Euler(-gA * 26f, 0f, -gA * 8f), blend);
                a.armR.localRotation = Quaternion.Slerp(a.armR.localRotation, Quaternion.Euler(-gB * 30f, 0f, gB * 8f), blend);
                a.head.localRotation = Quaternion.Euler(
                    Mathf.Sin(time * 3.1f + a.stridePhase) * 7f,
                    Mathf.Sin(time * 1.4f + index) * 14f,
                    Mathf.Sin(time * 1.9f + index) * 3f);
            }
            else
            {
                float sway = Mathf.Sin(time * 1.3f + a.stridePhase) * 4f;
                a.armL.localRotation = Quaternion.Slerp(a.armL.localRotation, Quaternion.Euler(sway, 0f, 0f), blend);
                a.armR.localRotation = Quaternion.Slerp(a.armR.localRotation, Quaternion.Euler(-sway, 0f, 0f), blend);
                a.head.localRotation = Quaternion.Euler(
                    Mathf.Sin(time * 1.6f + a.stridePhase) * 3f,
                    Mathf.Sin(time * 1.2f + a.stridePhase) * 15f,
                    0f);
            }
        }

        private static void AnimateHumanoidIdle(ParkActor a, float time)
        {
            float dt = Time.deltaTime * 6f;
            a.legL.localRotation = Quaternion.Slerp(a.legL.localRotation, Quaternion.identity, dt);
            a.legR.localRotation = Quaternion.Slerp(a.legR.localRotation, Quaternion.identity, dt);
            a.armL.localRotation = Quaternion.Slerp(a.armL.localRotation, Quaternion.identity, dt);
            a.armR.localRotation = Quaternion.Slerp(a.armR.localRotation, Quaternion.identity, dt);
            a.body.localPosition = new Vector3(0f, 0.62f, 0f);
            a.head.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 1.4f + a.stridePhase) * 16f, 0f);
        }

        private void UpdateDogs(float dt, float time)
        {
            for (int i = 0; i < dogs.Count; i++)
            {
                DogCompanion d = dogs[i];
                if (d.root == null || d.owner == null || d.owner.root == null) continue;

                bool ownerVisible = d.owner.root.gameObject.activeSelf && d.owner.activeFactor > 0.1f;
                if (d.root.gameObject.activeSelf != ownerVisible)
                {
                    d.root.gameObject.SetActive(ownerVisible);
                    if (d.leash != null) d.leash.gameObject.SetActive(ownerVisible);
                }
                if (!ownerVisible) continue;

                d.root.localScale = Vector3.one * (d.baseScale * d.owner.activeFactor);

                Vector3 desiredPos = d.owner.root.TransformPoint(d.sideOffset);
                desiredPos.y = 0f;
                Vector3 toGoal = desiredPos - d.root.position;
                toGoal.y = 0f;
                float dist = toGoal.magnitude;

                if (dist > 0.05f)
                {
                    d.root.position = Vector3.MoveTowards(d.root.position, desiredPos, (d.owner.speed * 1.35f) * dt);
                    Quaternion look = Quaternion.LookRotation(toGoal.normalized);
                    d.root.rotation = Quaternion.Slerp(d.root.rotation, look, dt * 8f);
                }
                else
                {
                    d.root.rotation = Quaternion.Slerp(d.root.rotation, d.owner.root.rotation, dt * 5f);
                }

                float trot = Mathf.Clamp01(dist * 3f);
                d.stridePhase += dt * (9.5f * trot);
                float angle = Mathf.Sin(d.stridePhase) * 28f * trot;
                d.legFL.localRotation = Quaternion.Euler(angle, 0f, 0f);
                d.legBR.localRotation = Quaternion.Euler(angle, 0f, 0f);
                d.legFR.localRotation = Quaternion.Euler(-angle, 0f, 0f);
                d.legBL.localRotation = Quaternion.Euler(-angle, 0f, 0f);

                // Cola moviéndose contenta siempre
                float wag = Mathf.Sin(time * 11f + i * 2f) * 28f;
                d.tail.localRotation = Quaternion.Euler(40f, wag, 0f);

                // Correa tensa entre mano derecha del dueño y collar del perro
                if (d.leash != null && d.owner.armR != null && d.collar != null)
                {
                    Vector3 handPos = d.owner.armR.TransformPoint(new Vector3(0f, -0.48f, 0f));
                    Vector3 collarPos = d.collar.position;
                    Vector3 span = collarPos - handPos;
                    float len = span.magnitude;
                    if (len > 0.04f)
                    {
                        d.leash.position = handPos;
                        d.leash.rotation = Quaternion.LookRotation(span / len);
                        d.leash.localScale = new Vector3(1f, 1f, len);
                    }
                }
            }
        }

        private void UpdateSkyBirds(float dt, float time)
        {
            for (int i = 0; i < skyBirds.Count; i++)
            {
                SkyBird b = skyBirds[i];
                if (b.root == null) continue;

                bool unlocked = currentHealth >= b.unlockHealth;
                if (b.root.gameObject.activeSelf != unlocked) b.root.gameObject.SetActive(unlocked);
                if (!unlocked) continue;

                b.phase += b.angularSpeed * dt;
                Vector3 pos = EvaluateBirdOrbit(b, b.phase, time);
                Vector3 ahead = EvaluateBirdOrbit(b, b.phase + b.angularSpeed * 0.08f, time + 0.08f);
                Vector3 dir = ahead - pos;
                b.root.position = pos;

                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion yawRot = Quaternion.LookRotation(dir.normalized);
                    float bank = b.angularSpeed > 0f ? -14f : 14f;
                    b.root.rotation = yawRot * Quaternion.Euler(0f, 0f, bank);
                }

                // Alternar ráfagas de aleteo con planeo suave
                float cycle = (time + b.glideCycleOffset) % 4.5f;
                float flap = cycle < 2.9f ? Mathf.Sin(time * 13.5f + b.flapPhase) * 42f : 8f;
                b.wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                b.wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }

        private static Vector3 EvaluateBirdOrbit(SkyBird b, float t, float time)
        {
            float x = b.center.x + Mathf.Cos(t) * b.radiusX;
            float z = b.figureEight
                ? b.center.z + Mathf.Sin(t * 2f) * (b.radiusZ * 0.62f)
                : b.center.z + Mathf.Sin(t) * b.radiusZ;
            float y = b.baseY + Mathf.Sin(t * 2.2f + time * 0.35f) * 1.15f;
            return new Vector3(x, y, z);
        }

        private void UpdateGroundBirds(float dt, float time)
        {
            Vector3 playerPos = playerTransform != null ? playerTransform.position : new Vector3(999f, 0f, 999f);

            for (int i = 0; i < groundBirds.Count; i++)
            {
                GroundBird p = groundBirds[i];
                if (p.root == null) continue;

                bool unlocked = currentHealth >= p.unlockHealth;
                if (p.root.gameObject.activeSelf != unlocked) p.root.gameObject.SetActive(unlocked);
                if (!unlocked) continue;

                if (p.flushing)
                {
                    p.flushProgress += dt * 0.62f;
                    float u = Mathf.Clamp01(p.flushProgress);
                    Vector3 flat = Vector3.Lerp(p.fromPos, p.toPos, u);
                    float arcY = Mathf.Sin(u * Mathf.PI) * 2.8f;
                    p.root.position = flat + Vector3.up * (0.08f + arcY);

                    Vector3 span = p.toPos - p.fromPos;
                    span.y = 0f;
                    if (span.sqrMagnitude > 0.01f) p.root.rotation = Quaternion.LookRotation(span.normalized);

                    float flap = Mathf.Sin(time * 22f + i) * 46f;
                    p.wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                    p.wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);

                    if (u >= 1f)
                    {
                        p.flushing = false;
                        p.fromPos = p.toPos;
                        p.toPos = PickPlazaSpot(p.plazaCenter);
                        p.peckTimer = Rand(1.0f, 2.6f);
                    }
                    continue;
                }

                // Si el jugador se acerca demasiado a la paloma, alza vuelo corto hacia otro lado de la fuente
                Vector3 toPlayer = p.root.position - playerPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 12.25f)
                {
                    p.flushing = true;
                    p.flushProgress = 0f;
                    p.fromPos = new Vector3(p.root.position.x, 0f, p.root.position.z);
                    p.toPos = PickPlazaSpot(p.plazaCenter);
                    continue;
                }

                // Saltito y picoteo tranquilo en el piso
                p.peckTimer -= dt;
                if (p.peckTimer > 0f)
                {
                    float peckPitch = Mathf.Max(0f, Mathf.Sin(time * 9f + i)) * 24f;
                    p.root.rotation = Quaternion.Euler(peckPitch, p.root.eulerAngles.y, 0f);
                    p.wingL.localRotation = Quaternion.Euler(0f, 0f, 6f);
                    p.wingR.localRotation = Quaternion.Euler(0f, 0f, -6f);
                }
                else
                {
                    Vector3 flatTo = p.toPos - p.root.position;
                    flatTo.y = 0f;
                    if (flatTo.magnitude < 0.2f)
                    {
                        p.fromPos = p.toPos;
                        p.toPos = PickPlazaSpot(p.plazaCenter);
                        p.peckTimer = Rand(1.2f, 3.0f);
                    }
                    else
                    {
                        p.hopPhase += dt * 11f;
                        Vector3 step = Vector3.MoveTowards(new Vector3(p.root.position.x, 0f, p.root.position.z), p.toPos, 1.15f * dt);
                        step.y = 0.07f + Mathf.Abs(Mathf.Sin(p.hopPhase)) * 0.08f;
                        p.root.position = step;
                        p.root.rotation = Quaternion.Slerp(p.root.rotation, Quaternion.LookRotation(flatTo.normalized), dt * 8f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ MALLAS COMPARTIDAS Y AYUDAS

        private void EnsureSharedMeshes()
        {
            torsoMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.46f, 0.58f, 0.26f), true), "CitizenTorso");
            limbMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.16f, 0.54f, 0.16f), true), "CitizenLimb");
            shoeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.19f, 0.12f, 0.27f), true), "CitizenShoe");
            headMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.21f, 1, 0.04f, 31), "CitizenHead");
            hairMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.23f, 1, 0.05f, 37), "CitizenHair");
            longHairMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.36f, 0.52f, 0.14f), true), "CitizenLongHair");
            capDomeMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.23f, 1, 0.02f, 41), "CitizenCapDome");
            capBrimMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.32f, 0.04f, 0.20f), false), "CitizenCapBrim");
            eyeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.042f, 0.06f, 0.03f), false), "CitizenEye");
            backpackMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.32f, 0.36f, 0.16f), true), "CitizenBackpack");

            dogBodyMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.28f, 0.26f, 0.58f), false), "DogBody");
            dogHeadMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.22f, 0.22f, 0.24f), false), "DogHead");
            dogSnoutMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 0.11f, 0.14f), false), "DogSnout");
            dogEarMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.07f, 0.12f, 0.08f), false), "DogEar");
            dogLegMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.085f, 0.28f, 0.085f), true), "DogLeg");
            dogTailMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.065f, 0.24f, 0.065f), true), "DogTail");

            // Correa unitaria desde z = 0 hasta z = 1 para poder escalarla con Z = distancia mano-collar
            List<Vector3> leashTris = LowPolyMeshes.BoxTris(new Vector3(0.022f, 0.022f, 1f), false);
            for (int i = 0; i < leashTris.Count; i++)
            {
                Vector3 v = leashTris[i];
                v.z += 0.5f;
                leashTris[i] = v;
            }
            leashUnitMesh = TrackMesh(leashTris, "DogLeashUnit");

            birdBodyMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 0.11f, 0.36f), false), "BirdBody");
            birdWingMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.46f, 0.028f, 0.16f), false), "BirdWing");
            birdBeakMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.035f, 0f, 0.11f, 4), "BirdBeak");
        }

        private Mesh TrackMesh(List<Vector3> tris, string meshName)
        {
            Mesh mesh = LowPolyMeshes.ToMesh(tris, meshName);
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private static Transform CreateLimb(Transform parent, string name, Vector3 pivotPos, Mesh mesh, Color color, float length)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            AddPart(pivot, "Mesh", mesh, color, new Vector3(0f, -length, 0f), Vector3.one);
            return pivot;
        }

        private static MeshRenderer AddPart(Transform parent, string name, Mesh mesh, Color color, Vector3 pos, Vector3 scale, bool castShadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = EcoFx.LitColor(color, 0.14f);
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return mr;
        }

        private Vector3[] MakeCircleWaypoints(Vector3 center, float radius, int segments, bool reverse)
        {
            var pts = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                int idx = reverse ? (segments - 1 - i) : i;
                float a = idx * (Mathf.PI * 2f / segments);
                pts[i] = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            return pts;
        }

        private Vector3 PickPlazaSpot(Vector3 plazaCenter)
        {
            float a = Rand(0f, Mathf.PI * 2f);
            float r = Rand(3.2f, 5.0f);
            return plazaCenter + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        private float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}

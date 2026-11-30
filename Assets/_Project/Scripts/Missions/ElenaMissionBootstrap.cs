using EcoGenesis.Core;
using EcoGenesis.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Missions
{
    /// <summary>
    /// Vincula la misión interactiva de Elena ("Guía Ambiental") de forma automática:
    /// - Al hablarle con [E], Elena le asigna al jugador la misión: "Limpieza de Plásticos".
    /// - Registra el objetivo en el panel de misiones del HUD (Recolectar 4 plásticos).
    /// - Al completarla, otorga +50 puntos de recompensa, diálogo de felicitación y bonus ecológico.
    /// - Auto-instanciable en cualquier escena con NPC_Elena (cero configuración manual).
    /// </summary>
    public class ElenaMissionBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            ConfigurarElena();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ConfigurarElena();

        private static void ConfigurarElena()
        {
            var elenaGO = GameObject.Find("NPC_Elena");
            if (elenaGO == null) return;

            var manager = FindAnyObjectByType<MissionManager>();
            if (manager == null) return;

            var giver = elenaGO.GetComponent<MissionGiver>();
            if (giver == null) giver = elenaGO.AddComponent<MissionGiver>();

            var offeredField = typeof(MissionGiver).GetField("offered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var missionsField = typeof(MissionGiver).GetField("missions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            if (missionsField != null && missionsField.GetValue(giver) == null)
            {
                missionsField.SetValue(giver, manager);
            }

            if (LevelCatalog.IsLevel4Active)
            {
                giver.SetMissions(manager, BuildLevel4Missions());
                return;
            }

            // Si el MissionGiver ya tiene configuradas misiones en la escena (ej. Mission_01_Plasticos con sus 2 objetivos), respetarlas
            if (offeredField != null)
            {
                var existing = offeredField.GetValue(giver) as MissionData[];
                if (existing != null && existing.Length > 0 && existing[0] != null)
                {
                    return; // Mantiene la misión original completa con sus 2 tareas
                }
            }

            // Misión de respaldo con los DOS objetivos completos: 1) Recolectar y 2) Clasificar
            var misionPlastico = ScriptableObject.CreateInstance<MissionData>();
            misionPlastico.missionId = "m01_bootstrap";
            misionPlastico.title = "Primer día en el parque";
            misionPlastico.description = "Ayuda a Elena a recolectar y clasificar los residuos plásticos";
            misionPlastico.startDialogue = "Hola, soy Elena. Empecemos por los plásticos: recoge tres botellas y deposítalas en el contenedor blanco.";
            misionPlastico.completeDialogue = "¡Excelente trabajo! Así se empieza.";
            misionPlastico.rewardPoints = 50;
            misionPlastico.restorationBonus = 2f;

            // Objetivo 1: Recolectar 3 plásticos
            misionPlastico.objectives.Add(new MissionObjective
            {
                type = ObjectiveType.CollectTrash,
                anyWasteType = false,
                wasteType = WasteType.Plastic,
                requiredAmount = 3
            });

            // Objetivo 2: Depositar 3 plásticos en el contenedor correspondiente
            misionPlastico.objectives.Add(new MissionObjective
            {
                type = ObjectiveType.SortCorrectly,
                anyWasteType = false,
                wasteType = WasteType.Plastic,
                requiredAmount = 3
            });

            if (offeredField != null)
            {
                offeredField.SetValue(giver, new[] { misionPlastico });
            }
        }

        private static MissionData[] BuildLevel4Missions()
        {
            var m3 = ScriptableObject.CreateInstance<MissionData>();
            m3.missionId = "l4_m3";
            m3.title = "Complejo recreativo modelo";
            m3.startDialogue = "Falta dejar brillantes las piscinas y el jardín circular: clasifica vidrios y pilas con cuidado.";
            m3.completeDialogue = "¡Increíble! Todo el complejo recreativo vuelve a brillar.";
            m3.rewardPoints = 140;
            m3.restorationBonus = 3f;
            m3.objectives.Add(new MissionObjective { type = ObjectiveType.CollectTrash, wasteType = WasteType.Glass, requiredAmount = 4 });
            m3.objectives.Add(new MissionObjective { type = ObjectiveType.SortCorrectly, wasteType = WasteType.Hazardous, requiredAmount = 4 });

            var m2 = ScriptableObject.CreateInstance<MissionData>();
            m2.missionId = "l4_m2";
            m2.title = "Cancha deportiva ecológica";
            m2.startDialogue = "Los deportistas y familias dejaron restos orgánicos y papel cerca de la cancha. ¡Vamos por ellos!";
            m2.completeDialogue = "¡Cancha y graderías limpias!";
            m2.rewardPoints = 110;
            m2.restorationBonus = 2.5f;
            m2.nextMission = m3;
            m2.objectives.Add(new MissionObjective { type = ObjectiveType.CollectTrash, wasteType = WasteType.Organic, requiredAmount = 5 });
            m2.objectives.Add(new MissionObjective { type = ObjectiveType.SortCorrectly, wasteType = WasteType.Paper, requiredAmount = 4 });

            var m1 = ScriptableObject.CreateInstance<MissionData>();
            m1.missionId = "l4_m1";
            m1.title = "Juegos y piscinas limpios";
            m1.startDialogue = "Bienvenido al Parque Recreativo. Empieza recogiendo 5 plásticos cerca de los juegos y las piscinas.";
            m1.completeDialogue = "¡Excelente comienzo! Ahora sigamos con la cancha.";
            m1.rewardPoints = 90;
            m1.restorationBonus = 2f;
            m1.nextMission = m2;
            m1.objectives.Add(new MissionObjective { type = ObjectiveType.CollectTrash, wasteType = WasteType.Plastic, requiredAmount = 5 });
            m1.objectives.Add(new MissionObjective { type = ObjectiveType.SortCorrectly, wasteType = WasteType.Plastic, requiredAmount = 5 });

            return new[] { m1 };
        }
    }
}

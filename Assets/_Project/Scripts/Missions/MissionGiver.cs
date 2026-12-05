using EcoGenesis.Core;
using EcoGenesis.Data;
using EcoGenesis.Interaction;
using UnityEngine;

namespace EcoGenesis.Missions
{
    /// <summary>NPC que entrega misiones (GDD: Elena, guía ambiental). Ofrece la primera misión disponible.</summary>
    public class MissionGiver : MonoBehaviour, IInteractable
    {
        [SerializeField] private string npcName = "Elena";
        [SerializeField] private MissionManager missions;
        [SerializeField] private MissionData[] offered;
        [SerializeField, TextArea] private string idleLine = "Sigue así, el parque ya se siente distinto.";

        public string Prompt => "Hablar con " + npcName;

        public void SetMissions(MissionManager mgr, MissionData[] newOffered)
        {
            if (mgr != null) missions = mgr;
            offered = newOffered;
        }

        public bool HasAvailableMission()
        {
            if (missions == null || offered == null) return false;
            foreach (MissionData mission in offered)
            {
                if (mission != null && !missions.IsActive(mission) && !missions.IsCompleted(mission))
                    return true;
            }
            return false;
        }

        public void Interact(GameObject interactor)
        {
            if (interactor != null)
            {
                Vector3 toPlayer = interactor.transform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(toPlayer);
            }

            if (missions == null) return;

            foreach (MissionData mission in offered)
            {
                if (!missions.StartMission(mission)) continue;

                string line = !string.IsNullOrEmpty(mission.startDialogue)
                    ? mission.startDialogue
                    : "Ayúdame con la misión: " + mission.title;
                DialogueOverlay.Show(npcName, "Guía Ambiental", line, UiKit.GreenLight);
                return;
            }

            DialogueOverlay.Show(npcName, "Guía Ambiental", idleLine, UiKit.GreenLight);
        }
    }
}

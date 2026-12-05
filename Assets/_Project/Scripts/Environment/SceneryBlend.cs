using EcoGenesis.Core;
using UnityEngine;

namespace EcoGenesis.Environment
{
    /// <summary>La portada muestra el aspecto limpio. Los eventos, el audio y las etapas usan siempre la salud real.</summary>
    internal struct SceneryBlend
    {
        internal float Live { get; private set; }
        private float displayed;
        private bool initialized, wasTitle;

        internal bool Advance(float target, float speed, out float look)
        {
            bool title = GameMenu.ShowingTitleLandscape;
            // Al salir de la portada, la partida (también al continuar un guardado) ya está bajo el fundido.
            Live = !initialized || (wasTitle && !title)
                ? target : Mathf.MoveTowards(Live, target, speed * Time.deltaTime);
            look = title ? 1f : Live;
            bool changed = !initialized || !Mathf.Approximately(displayed, look);
            initialized = true;
            wasTitle = title;
            if (changed) displayed = look;
            return changed;
        }
    }
}

using EcoGenesis.Audio;
using UnityEngine;

namespace EcoGenesis.Interaction
{
    /// <summary>
    /// Balón interactivo para la cancha deportiva del Nivel 4:
    /// rueda con fricción natural, gira según su dirección y rebota suavemente contra los bordes de la cancha
    /// cuando el jugador se acerca o choca con él.
    /// </summary>
    public class KickableBall : MonoBehaviour
    {
        private Vector3 velocity;
        private Transform player;
        private Vector2 courtMin;
        private Vector2 courtMax;
        private float radius = 0.34f;
        private float kickCooldown;

        public void Configure(Vector2 minBounds, Vector2 maxBounds, float ballRadius)
        {
            courtMin = minBounds;
            courtMax = maxBounds;
            radius = Mathf.Max(0.18f, ballRadius);
        }

        private void Start()
        {
            Player.PlayerController pc = FindAnyObjectByType<Player.PlayerController>();
            player = pc != null ? pc.transform : null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (kickCooldown > 0f) kickCooldown -= dt;

            if (player != null)
            {
                Vector3 toBall = transform.position - player.position;
                toBall.y = 0f;
                float dist = toBall.magnitude;
                if (dist < radius + 0.72f && kickCooldown <= 0f)
                {
                    Vector3 pushDir = dist > 0.02f ? (toBall / dist) : player.forward;
                    pushDir.y = 0f;
                    velocity = pushDir.normalized * 8.2f;
                    kickCooldown = 0.32f;
                    AudioDirector.PlayUiClick();
                }
            }

            if (velocity.sqrMagnitude < 0.002f)
            {
                velocity = Vector3.zero;
                return;
            }

            Vector3 step = velocity * dt;
            Vector3 next = transform.position + step;

            if (next.x < courtMin.x + radius) { next.x = courtMin.x + radius; velocity.x = Mathf.Abs(velocity.x) * 0.78f; }
            else if (next.x > courtMax.x - radius) { next.x = courtMax.x - radius; velocity.x = -Mathf.Abs(velocity.x) * 0.78f; }

            if (next.z < courtMin.y + radius) { next.z = courtMin.y + radius; velocity.z = Mathf.Abs(velocity.z) * 0.78f; }
            else if (next.z > courtMax.y - radius) { next.z = courtMax.y - radius; velocity.z = -Mathf.Abs(velocity.z) * 0.78f; }

            transform.position = next;

            float rollAngle = (step.magnitude / radius) * Mathf.Rad2Deg;
            Vector3 rollAxis = Vector3.Cross(Vector3.up, velocity.normalized);
            if (rollAxis.sqrMagnitude > 0.001f)
            {
                transform.Rotate(rollAxis, rollAngle, Space.World);
            }

            velocity = Vector3.MoveTowards(velocity, Vector3.zero, 2.9f * dt);
        }
    }
}

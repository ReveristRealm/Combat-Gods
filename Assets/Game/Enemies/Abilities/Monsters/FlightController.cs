using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ================================================================== Flight

    /// <summary>
    /// Lets a ground-bound (NavMesh) dragon hover: the model and its collider rise by an altitude, while the agent keeps
    /// walking the ground, so pathfinding and the player's hit detection both keep working.
    /// </summary>
    public class FlightController : MonoBehaviour
    {
        public Transform model;
        public CapsuleCollider body;
        public float riseSeconds = 1.0f;
        public float takeOffClipTime = 0.7f;
        public float landClipTime = 0.8f;

        public bool Airborne { get; private set; }
        public float Lift { get; private set; }
        float baseCenterY;
        Animator animator;
        Coroutine routine;
        Health health;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            health = GetComponent<Health>();
            if (!body) body = GetComponent<CapsuleCollider>();
            if (body) baseCenterY = body.center.y;
        }

        void OnEnable() { if (health) health.Died += Fall; }
        void OnDisable() { if (health) health.Died -= Fall; }

        void Fall()
        {
            if (routine != null) StopCoroutine(routine);
            Airborne = false;
            if (animator) { animator.SetBool("Fly", false); animator.SetBool("Glide", false); }
            routine = StartCoroutine(Drop());
        }

        IEnumerator Drop()
        {
            float v = 0;
            while (Lift > 0.01f) { v += 25f * Time.deltaTime; Lift = Mathf.Max(0, Lift - v * Time.deltaTime); Apply(); yield return null; }
            Lift = 0; Apply();
        }

        void LateUpdate() { if (Lift > 0.001f || Airborne) Apply(); }

        void Apply()
        {
            if (model) model.localPosition = new Vector3(0, Lift, 0);
            if (body) body.center = new Vector3(body.center.x, baseCenterY + Lift, body.center.z);
        }

        /// <summary>Starts the take-off animation and the climb. Wait with WaitAirborne.</summary>
        public void BeginTakeOff(float altitude)
        {
            if (Airborne) { SetAltitude(altitude); return; }
            Airborne = true;
            if (animator) animator.SetBool("Fly", true);
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Climb(altitude));
        }

        IEnumerator Climb(float altitude)
        {
            yield return new WaitForSeconds(takeOffClipTime * 0.4f);
            float from = Lift;
            for (float t = 0; t < riseSeconds; t += Time.deltaTime)
            {
                Lift = Mathf.Lerp(from, altitude, Mathf.SmoothStep(0, 1, t / riseSeconds)); Apply(); yield return null;
            }
            Lift = altitude; Apply();
        }

        public IEnumerator WaitAirborne(float altitude)
        {
            while (Airborne && Lift < altitude - 0.15f && health && !health.IsDead) yield return null;
        }

        public void SetAltitude(float altitude) { if (Airborne && Lift != altitude) { if (routine != null) StopCoroutine(routine); routine = StartCoroutine(Climb(altitude)); } }

        /// <summary>Lowers to the ground and plays the landing clip.</summary>
        public IEnumerator Land()
        {
            if (!Airborne) yield break;
            if (routine != null) { StopCoroutine(routine); routine = null; }
            if (animator) animator.SetBool("Glide", false);
            float from = Lift;
            for (float t = 0; t < riseSeconds * 0.8f; t += Time.deltaTime)
            {
                Lift = Mathf.Lerp(from, 0, Mathf.SmoothStep(0, 1, t / (riseSeconds * 0.8f))); Apply(); yield return null;
            }
            Lift = 0; Apply();
            Airborne = false;
            if (animator) animator.SetBool("Fly", false);
            yield return new WaitForSeconds(landClipTime);
        }

        /// <summary>Sets the lift directly (a diving attack controls it frame by frame).</summary>
        public void SetLift(float lift) { Lift = lift; Apply(); }

        /// <summary>Marks the dragon as back on the ground after a dive that already lowered the lift to zero.</summary>
        public void Grounded() { Airborne = false; Lift = 0; Apply(); if (animator) { animator.SetBool("Fly", false); animator.SetBool("Glide", false); } }
    }
}

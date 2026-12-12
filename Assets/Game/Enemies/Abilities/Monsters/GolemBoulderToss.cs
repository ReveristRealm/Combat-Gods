using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Rock Golem: Boulder Toss. The rock is held in the hand during the wind-up, then lobbed on a parabola. It cracks
    /// the ground on impact and stays behind as a temporary obstacle.
    /// </summary>
    public class GolemBoulderToss : EnemyAbilityBase
    {
        public float throwSpeed = 13f;
        public float arcHeight = 4f;
        public float impactRadius = 2.3f;
        public float obstacleSeconds = 12f;
        Transform hand;

        protected override void Awake() { base.Awake(); hand = FindBone("hand_r", "righthand"); }

        public override IEnumerator Run()
        {
            Fire(trigger);
            yield return WaitEvent("grab");
            var rock = Fx.Spawn("GolemBoulder", hand ? hand.position : transform.position + Vector3.up * 2f, Quaternion.identity, 0f);
            if (rock && hand) { rock.transform.SetParent(hand, true); rock.transform.localPosition = Vector3.zero; }
            Fx.Spawn("BoulderDust", hand ? hand.position : transform.position, Quaternion.identity, 2f, null, 0.5f);

            yield return WaitEvent("launch");
            if (rock)
            {
                var from = rock.transform.position;
                var aim = Fx.OnGround(Predict(0.6f));
                var p = EnemyProjectile.Launch(rock, from, brain.Target, EnemyProjectile.Mode.Arc, throwSpeed, damage, 0.9f, knockback, aim);
                p.arcHeight = arcHeight; p.impactRadius = impactRadius; p.owner = transform; p.destroyOnImpact = false;
                p.onImpact = at => Settle(rock, at);
            }
            yield return new WaitForSeconds(0.6f);
        }

        void Settle(GameObject rock, Vector3 at)
        {
            Fx.Spawn("BoulderImpact", at, Quaternion.identity, 6f);
            Fx.Spawn("CrackedEarth", Fx.OnGround(at) + Vector3.up * 0.05f, Quaternion.Euler(0, Random.value * 360f, 0), 8f, null, impactRadius * 1.5f);
            Fx.Shake(0.5f, at);
            if (!rock) return;
            rock.transform.position = Fx.OnGround(at) + Vector3.up * 0.25f;
            rock.transform.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.value * 360f, Random.Range(-15f, 15f));
            var col = rock.GetComponent<Collider>(); if (col) col.enabled = true;
            var obstacle = rock.GetComponent<NavMeshObstacle>(); if (obstacle) { obstacle.enabled = true; }
            Destroy(rock, obstacleSeconds);
        }
    }
}

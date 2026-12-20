using System.Collections.Generic;
using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Sample
{
    public class GA_ChainLightning : GameplayAbility
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        private readonly GameplayEffect lightningDamageEffect;
        private readonly int maxBounces;
        private readonly float damageFalloffPerBounce;

        public GA_ChainLightning(GameplayEffect lightningDamage, int maxBounces, float damageFalloff)
        {
            this.lightningDamageEffect = lightningDamage;
            this.maxBounces = maxBounces;
            this.damageFalloffPerBounce = damageFalloff;
        }

        public override void ActivateAbility(GameplayAbilityActorInfo actorInfo, GameplayAbilitySpec spec, GameplayAbilityActivationInfo activationInfo)
        {
            if (!CommitAbility(actorInfo, spec).Succeeded)
            {
                EndAbility();
                return;
            }
            
            var caster = actorInfo.AvatarGameObject;

            var hitTargets = new HashSet<GameObject>();
            hitTargets.Add(caster);

            GameObject currentTarget = FindInitialTarget(caster, hitTargets);
            if (currentTarget == null)
            {
                Log.Warning("Chain Lightning fizzles, no initial target found.");
                EndAbility();
                return;
            }

            for (int i = 0; i <= maxBounces; i++)
            {
                if (currentTarget == null)
                {
                    break;
                }

                hitTargets.Add(currentTarget);

                if (!currentTarget.TryGetComponent<AbilitySystemComponentHolder>(out var holder))
                {
                    currentTarget = FindNextTarget(currentTarget, hitTargets);
                    continue;
                }

                var targetASC = holder.AbilitySystemComponent;

                float damageMultiplier = Mathf.Pow(1 - damageFalloffPerBounce, i);
                Log.Info($"Chain Lightning hits {currentTarget.name} for {damageMultiplier:P0} damage.");

                // The source asset uses a level-scaled magnitude, so the sample builds a transient effect per bounce.
                var originalMod = lightningDamageEffect.Modifiers[0];
                var tempMod = new ModifierInfo(
                    originalMod.AttributeName,
                    originalMod.Operation,
                    new ScalableFloat(originalMod.Magnitude.GetValueAtLevel(spec.Level) * damageMultiplier)
                );

                var tempEffect = new GameplayEffect("TempLightning", EDurationPolicy.Instant, 0, 0, new List<ModifierInfo> { tempMod });
                var tempSpec = GameplayEffectSpec.Create(tempEffect, AbilitySystemComponent, spec.Level);

                targetASC.ApplyGameplayEffectSpecToSelf(tempSpec);

                currentTarget = FindNextTarget(currentTarget, hitTargets);
            }

            EndAbility();
        }

        private GameObject FindInitialTarget(GameObject caster, HashSet<GameObject> alreadyHit)
        {
            if (Physics.Raycast(caster.transform.position + Vector3.up, caster.transform.forward, out RaycastHit hit, 100f))
            {
                if (!alreadyHit.Contains(hit.collider.gameObject) && hit.collider.CompareTag("Enemy"))
                {
                    return hit.collider.gameObject;
                }
            }
            return null;
        }

        private GameObject FindNextTarget(GameObject fromTarget, HashSet<GameObject> alreadyHit)
        {
            var colliders = Physics.OverlapSphere(fromTarget.transform.position, 15f);
            GameObject closest = null;
            float minSqrDist = float.MaxValue;

            foreach (var col in colliders)
            {
                if (alreadyHit.Contains(col.gameObject) || !col.CompareTag("Enemy"))
                {
                    continue;
                }

                float sqrDist = (col.transform.position - fromTarget.transform.position).sqrMagnitude;
                if (sqrDist < minSqrDist)
                {
                    minSqrDist = sqrDist;
                    closest = col.gameObject;
                }
            }
            return closest;
        }

        public override GameplayAbility CreateRuntimeInstance() => new GA_ChainLightning(lightningDamageEffect, maxBounces, damageFalloffPerBounce);
    }


    /// <summary>
    /// Applies a damage effect to a bounded chain of enemies with a level-scaled falloff per bounce.
    /// </summary>
    [CreateAssetMenu(fileName = "GA_ChainLightning", menuName = "CycloneGames/GameplayAbilities/Samples/Ability/ChainLightning")]
    public class GA_ChainLightning_SO : GameplayAbilitySO
    {
        public GameplayEffectSO LightningDamageEffect;
        [Range(1, 10)]
        public int MaxBounces = 3;
        [Range(0f, 1f)]
        public float DamageFalloffPerBounce = 0.25f;

        protected override GameplayAbility CreateGameplayAbility()
        {
            var effect = LightningDamageEffect ? LightningDamageEffect.GetGameplayEffect() : null;
            var ability = new GA_ChainLightning(effect, MaxBounces, DamageFalloffPerBounce);
            InitializeAbility(ability);
            return ability;
        }
    }
}

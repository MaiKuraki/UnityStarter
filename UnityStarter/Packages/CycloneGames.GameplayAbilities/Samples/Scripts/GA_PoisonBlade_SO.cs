using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Sample
{
    public class GA_PoisonBlade : GameplayAbility
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        private readonly GameplayEffect impactDamageEffect;
        private readonly GameplayEffect poisonEffect;

        public GA_PoisonBlade(GameplayEffect impactDamage, GameplayEffect poison)
        {
            this.impactDamageEffect = impactDamage;
            this.poisonEffect = poison;
        }

        public override void ActivateAbility(GameplayAbilityActorInfo actorInfo, GameplayAbilitySpec spec, GameplayAbilityActivationInfo activationInfo)
        {
            if (!CommitAbility(actorInfo, spec).Succeeded)
            {
                EndAbility();
                return;
            }
            
            var caster = actorInfo.AvatarGameObject;
            
            var target = FindTarget(caster);

            if (target != null && target.TryGetComponent<AbilitySystemComponentHolder>(out var holder))
            {
                var targetASC = holder.AbilitySystemComponent;
                Log.Info($"{caster.name} strikes {target.name} with Poison Blade.");

                if (impactDamageEffect != null)
                {
                    var impactSpec = GameplayEffectSpec.Create(impactDamageEffect, AbilitySystemComponent, spec.Level);
                    targetASC.ApplyGameplayEffectSpecToSelf(impactSpec);
                }

                if (poisonEffect != null)
                {
                    var poisonSpec = GameplayEffectSpec.Create(poisonEffect, AbilitySystemComponent, spec.Level);
                    targetASC.ApplyGameplayEffectSpecToSelf(poisonSpec);
                }
            }
            else
            {
                Log.Warning($"{caster.name}'s Poison Blade found no valid target.");
            }

            EndAbility();
        }

        private GameObject FindTarget(GameObject caster)
        {
            // The sample scene resolves its player by name; production code injects a targeting service.
#pragma warning disable CG0010
            return GameObject.Find("Player");
#pragma warning restore CG0010
        }

        public override GameplayAbility CreateRuntimeInstance()
        {
            return new GA_PoisonBlade(impactDamageEffect, poisonEffect);
        }
    }

    /// <summary>
    /// Melee sample ability that applies impact damage followed by a periodic poison effect.
    /// </summary>
    [CreateAssetMenu(fileName = "GA_PoisonBlade", menuName = "CycloneGames/GameplayAbilities/Samples/Ability/PoisonBlade")]
    public class GA_PoisonBlade_SO : GameplayAbilitySO
    {
        [Tooltip("The initial, one-time damage applied on hit.")]
        public GameplayEffectSO ImpactDamageEffect;
        
        [Tooltip("The lingering Damage-over-Time effect applied after the initial impact.")]
        public GameplayEffectSO PoisonEffect;

        protected override GameplayAbility CreateGameplayAbility()
        {
            var impactDamage = ImpactDamageEffect ? ImpactDamageEffect.GetGameplayEffect() : null;
            var poison = PoisonEffect ? PoisonEffect.GetGameplayEffect() : null;

            var ability = new GA_PoisonBlade(impactDamage, poison);
            InitializeAbility(ability);
            return ability;
        }
    }
}

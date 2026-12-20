using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Samples
{
    /// <summary>
    /// Finisher ability granted for the active lifetime of the Berserk effect.
    /// </summary>
    [CreateAssetMenu(menuName = "CycloneGames/GameplayAbilities/Samples/Ability/Execute (Granted)")]
    public class GA_Execute_SO : GameplayAbilitySO
    {
        [Header("Execute Configuration")]
        [Tooltip("Base damage multiplier")]
        public float DamageMultiplier = 3f;
        
        [Tooltip("The damage effect to apply")]
        public GameplayEffectSO ExecuteDamageEffect;

        protected override GameplayAbility CreateGameplayAbility()
        {
            var damageEffect = ExecuteDamageEffect ? ExecuteDamageEffect.GetGameplayEffect() : null;
            var ability = new GA_Execute(damageEffect, DamageMultiplier);
            InitializeAbility(ability);
            return ability;
        }
    }

    public class GA_Execute : GameplayAbility
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        private readonly GameplayEffect executeDamageEffect;
        private readonly float damageMultiplier;

        public GA_Execute(GameplayEffect damageEffect, float multiplier)
        {
            this.executeDamageEffect = damageEffect;
            this.damageMultiplier = multiplier;
        }

        public override void ActivateAbility(GameplayAbilityActorInfo actorInfo, GameplayAbilitySpec spec, GameplayAbilityActivationInfo activationInfo)
        {
            if (!CommitAbility(actorInfo, spec).Succeeded)
            {
                EndAbility();
                return;
            }
            
            Log.Info($"[Execute] EXECUTE! Dealing {damageMultiplier}x damage!");
            
            if (executeDamageEffect != null)
            {
                var owner = spec.Owner;
                var effectSpec = GameplayEffectSpec.Create(executeDamageEffect, owner, spec.Level);
                effectSpec.SetSetByCallerMagnitude("Damage.Multiplier", damageMultiplier);
                
            }
            
            EndAbility();
        }

        public override GameplayAbility CreateRuntimeInstance()
        {
            return new GA_Execute(executeDamageEffect, damageMultiplier);
        }
    }
}

using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.GameplayTags.Core;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Sample
{
    public class GA_Fireball : GameplayAbility
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        private readonly GameplayEffect fireballDamageEffect;
        private readonly GameplayEffect burnEffect;

        public GA_Fireball(GameplayEffect damageEffect, GameplayEffect burnEffectInstance)
        {
            this.fireballDamageEffect = damageEffect;
            this.burnEffect = burnEffectInstance;
        }

        public override bool CanActivate(GameplayAbilityActorInfo actorInfo, GameplayAbilitySpec spec, ReadOnlyGameplayTagContainer sourceTags)
        {
            return base.CanActivate(actorInfo, spec, sourceTags);
        }

        public override void ActivateAbility(GameplayAbilityActorInfo actorInfo, GameplayAbilitySpec spec, GameplayAbilityActivationInfo activationInfo)
        {
            Log.Info($"Activating {Name}");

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
                Log.Info($"{caster.name} casts {Name} on {target.name}");

                var damageSpec = GameplayEffectSpec.Create(fireballDamageEffect, AbilitySystemComponent, spec.Level);

                // Capture the caster's damage multiplier before the target accepts the spec.
                if (actorInfo.OwnerActor is Character casterCharacter)
                {
                    float bonusDamageMultiplier = casterCharacter.AttributeSet.GetCurrentValue(casterCharacter.AttributeSet.BonusDamageMultiplier);
                    damageSpec.SetSetByCallerMagnitude(GameplayTagManager.Request(GASSampleTags.Data_DamageMultiplier), bonusDamageMultiplier);
                    Log.Info($"Snapshotting DamageMultiplier: {bonusDamageMultiplier}");
                }

                targetASC.ApplyGameplayEffectSpecToSelf(damageSpec);

                if (burnEffect != null)
                {
                    var burnSpec = GameplayEffectSpec.Create(burnEffect, AbilitySystemComponent, spec.Level);
                    targetASC.ApplyGameplayEffectSpecToSelf(burnSpec);
                }
            }
            else
            {
                Log.Warning($"{Name} could not find a valid target.");
            }

            EndAbility();
        }

        private GameObject FindTarget(GameObject caster)
        {
            // The sample scene resolves its enemy by name; production code injects a targeting service.
#pragma warning disable CG0010
            GameObject enemy = GameObject.Find("Enemy");
#pragma warning restore CG0010
            return enemy;
        }

        public override GameplayAbility CreateRuntimeInstance()
        {
            return new GA_Fireball(fireballDamageEffect, burnEffect);
        }
    }

    /// <summary>
    /// Single-target sample ability with instant damage, a burn follow-up and a SetByCaller multiplier.
    /// </summary>
    [CreateAssetMenu(fileName = "GA_Fireball", menuName = "CycloneGames/GameplayAbilities/Samples/Ability/Fireball")]
    public class GA_Fireball_SO : GameplayAbilitySO
    {
        public GameplayEffectSO FireballDamageEffect;
        public GameplayEffectSO BurnEffect;

        protected override GameplayAbility CreateGameplayAbility()
        {
            var effect_fireball = FireballDamageEffect ? FireballDamageEffect.GetGameplayEffect() : null;
            var effect_burn = BurnEffect ? BurnEffect.GetGameplayEffect() : null;
            var ability = new GA_Fireball(effect_fireball, effect_burn);
            InitializeAbility(ability);
            return ability;
        }
    }
}

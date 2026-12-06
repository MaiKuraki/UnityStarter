using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Sample
{
    public class GA_Meteor : GameplayAbility
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        private readonly GameObject groundSelectorPrefab;

        public GA_Meteor(GameObject groundSelectorPrefab)
        {
            this.groundSelectorPrefab = groundSelectorPrefab;
        }

        public override void ActivateAbility(GameplayAbilityActorInfo actorInfo, GameplayAbilitySpec spec, GameplayAbilityActivationInfo activationInfo)
        {
            if (groundSelectorPrefab == null)
            {
                Log.Error("GA_Meteor is missing its GroundSelectorPrefab. Ensure it's assigned in the SO asset.");
                EndAbility();
                return;
            }

            var targetTask = AbilityTask_WaitTargetData_SpawnedActor.WaitTargetData(this, groundSelectorPrefab);

            targetTask.OnValidData += (data) =>
            {
                var hitData = data as GameplayAbilityTargetData_SingleTargetHit;
                if (hitData != null)
                {
                    Vector3 impactPoint = hitData.HitResult.point;
                    Log.Info($"Meteor impacting at: {impactPoint}");
                }
                EndAbility();
            };

            targetTask.OnCancelled += () =>
            {
                Log.Info("Meteor cast was cancelled.");
                EndAbility();
            };

            targetTask.Activate();
        }

        public override GameplayAbility CreateRuntimeInstance()
        {
            return new GA_Meteor(groundSelectorPrefab);
        }
    }

    /// <summary>
    /// Ground-targeting sample ability that resolves a hit point after target confirmation.
    /// </summary>
    [CreateAssetMenu(fileName = "GA_Meteor", menuName = "CycloneGames/GameplayAbilities/Samples/Ability/Meteor")]
    public class GA_Meteor_SO : GameplayAbilitySO
    {
        public GameObject GroundSelectorPrefab;

        protected override GameplayAbility CreateGameplayAbility()
        {
            var ability = new GA_Meteor(this.GroundSelectorPrefab);
            InitializeAbility(ability);
            return ability;
        }
    }
}

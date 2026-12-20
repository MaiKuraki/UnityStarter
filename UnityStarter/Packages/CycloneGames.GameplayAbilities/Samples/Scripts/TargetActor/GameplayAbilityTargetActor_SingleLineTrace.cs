using System;
using CycloneGames.GameplayAbilities.Runtime;
using UnityEngine;

namespace CycloneGames.GameplayAbilities.Sample
{
    /// <summary>
    /// A simple implementation of ITargetActor that performs a single line trace (raycast)
    /// from the caster's forward direction to find a target.
    /// </summary>
    public class GameplayAbilityTargetActor_SingleLineTrace : GameplayAbilityTargetActor_TraceBase
    {
        private float traceRange = 20f; // Max range for the trace

        public GameplayAbilityTargetActor_SingleLineTrace(LayerMask layerMask, TargetingQuery query)
            : base(layerMask, query)
        {
            
        }

        public override void StartTargeting()
        {
            PerformTrace();
        }

        protected override void PerformTrace()
        {
            if (OwningAbility?.ActorInfo.AvatarGameObject is GameObject caster)
            {
                // Perform a raycast from the caster's position, forward.
                if (Physics.Raycast(caster.transform.position, caster.transform.forward, out RaycastHit hit, traceRange))
                {
                    var targetData = OwningAbility.AbilitySystemComponent.RentTargetData<GameplayAbilityTargetData_SingleTargetHit>();
                    targetData.Init(hit);
                    BroadcastReady(targetData);
                    return;
                }
            }

            // A failed trace or invalid caster produces no target data, which ends the task through cancellation.
            BroadcastCancelled();
        }

    }
}

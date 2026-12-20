using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.GameplayTags.Core;
using CycloneGames.Logging;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.GameplayAbilities.Sample
{
    public class SampleCombatManager : MonoBehaviour
    {
        private static readonly LogChannel Log = GameplayAbilitiesSampleLog.Channel;

        [Header("Characters")]
        public Character Player;
        public Character Enemy;

        [Header("Setup")]
        [Tooltip("A GameplayEffect used for debugging to grant XP to the player.")]
        public GameplayEffectSO DebugXpEffect;

        [Header("UI")]
        public Button DetailBtn;
        public Text PlayerStatusText;
        public Text EnemyStatusText;
        public Text LogText;
        private GameObject logTextGORef;
        private UILogWriter _uiLogWriter;
        private GASRuntimeContext runtimeContext;
        private AbilitySystemComponent playerDebugTarget;
        private AbilitySystemComponent enemyDebugTarget;
        private bool ownsDebugOverlayLifetime;

        private void Awake()
        {
            runtimeContext = new GASRuntimeContext();
            InitializeCharacter(Player);
            InitializeCharacter(Enemy);

            DetailBtn.onClick.AddListener(ToggleGASInfoDetail);
            logTextGORef = LogText?.gameObject;
            if (LogText != null)
            {
                ILogWriter innerWriter = LogRuntime.Writer;
                _uiLogWriter = new UILogWriter(innerWriter, UpdateLog, 7);
                if (!LogRuntime.TryReplaceWriter(innerWriter, _uiLogWriter))
                {
                    _uiLogWriter.Dispose();
                    _uiLogWriter = null;
                    Log.Warning("SampleCombatManager: The process log writer changed during initialization. UI log capture was not installed.");
                }
            }
            else
            {
                Log.Warning("SampleCombatManager: LogText is not assigned in the Inspector. UI logs will not be displayed.");
            }
        }

        void ToggleGASInfoDetail()
        {
            if (GASDebugOverlay.IsActive)
            {
                GASDebugOverlay.SetEnabled(false);
                return;
            }

            bool overlayWasInitialized = GASDebugOverlay.IsInitialized;
            bool hasTarget = TryAddDebugTarget(Player, ref playerDebugTarget);
            hasTarget |= TryAddDebugTarget(Enemy, ref enemyDebugTarget);
            ownsDebugOverlayLifetime |= !overlayWasInitialized && GASDebugOverlay.IsInitialized;
            GASDebugOverlay.SetEnabled(hasTarget);
        }

        private static bool TryAddDebugTarget(
            Character character,
            ref AbilitySystemComponent registeredTarget)
        {
            if (character == null)
            {
                return false;
            }

            AbilitySystemComponent asc = character.AbilitySystemComponent;
            if (asc == null || asc.IsDisposed || !GASDebugOverlay.TryAddTarget(asc, character.gameObject))
            {
                return false;
            }

            registeredTarget = asc;
            return true;
        }

        void Update()
        {
            _uiLogWriter?.Pump();
            HandleInput();
            UpdateUI();
        }

        void HandleInput()
        {
            if (Input.GetKeyDown(KeyCode.F)) ToggleGASInfoDetail();

            if (Input.GetKeyDown(KeyCode.Alpha1)) TryActivateAbilityByTag(Player, GameplayTagManager.Request(GASSampleTags.Ability_Fireball)); // Fireball
            if (Input.GetKeyDown(KeyCode.Alpha2)) TryActivateAbilityByTag(Player, GameplayTagManager.Request(GASSampleTags.Ability_Purify)); // Purify

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (Enemy != null)
                {
                    Log.Info("DEBUG: Forcing Enemy to cast ability.");
                    TryActivateAbilityByTag(Enemy, GameplayTagManager.Request(GASSampleTags.Ability_PoisonBlade));
                }
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (Player != null && DebugXpEffect != null)
                {
                    var ge = DebugXpEffect.GetGameplayEffect();
                    var spec = GameplayEffectSpec.Create(ge, Player.AbilitySystemComponent);
                    Player.AbilitySystemComponent.ApplyGameplayEffectSpecToSelf(spec);
                    Log.Info("Granted debug XP to player.");
                }
            }
        }

        void TryActivateAbilityByTag(Character character, GameplayTag abilityTag)
        {
            if (character == null || character.AbilitySystemComponent == null)
            {
                return;
            }

            var abilities = character.AbilitySystemComponent.GetActivatableAbilities();
            foreach (var abilitySpec in abilities)
            {
                if (abilitySpec.Ability != null && abilitySpec.Ability.AbilityTags.HasTag(abilityTag))
                {
                    character.AbilitySystemComponent.TryActivateAbility(abilitySpec);
                    return;
                }
            }
            Log.Warning(
                (TagName: abilityTag.Name, CharacterName: character.name),
                static (state, sb) => sb.Append("TryActivateAbilityByTag: No ability found with tag ")
                    .Append(state.TagName).Append(" on character ").Append(state.CharacterName));
        }

        void UpdateUI()
        {
            if (Player != null && PlayerStatusText != null)
            {
                PlayerStatusText.text = GetCharacterStatus(Player);
            }
            if (Enemy != null && EnemyStatusText != null)
            {
                EnemyStatusText.text = GetCharacterStatus(Enemy);
            }
        }

        void UpdateLog(string message)
        {
            if (LogText != null)
            {
                LogText.text = message;
            }
        }

        private void OnDestroy()
        {
            if (DetailBtn != null)
            {
                DetailBtn.onClick.RemoveListener(ToggleGASInfoDetail);
            }

            GASDebugOverlay.RemoveTarget(playerDebugTarget);
            GASDebugOverlay.RemoveTarget(enemyDebugTarget);
            playerDebugTarget = null;
            enemyDebugTarget = null;
            if (ownsDebugOverlayLifetime && GASDebugOverlay.BoundTargetCount == 0)
            {
                GASDebugOverlay.Cleanup();
            }
            ownsDebugOverlayLifetime = false;

            if (_uiLogWriter != null)
            {
                LogRuntime.TryReplaceWriter(_uiLogWriter, _uiLogWriter.InnerWriter);
                _uiLogWriter.Dispose();
            }

            _uiLogWriter = null;

            ShutdownCharacter(Player);
            ShutdownCharacter(Enemy);
            runtimeContext?.Dispose();
            runtimeContext = null;
        }

        private void InitializeCharacter(Character character)
        {
            if (character != null && character.TryGetComponent(out AbilitySystemComponentHolder holder))
            {
                holder.Initialize(runtimeContext);
            }
        }

        private static void ShutdownCharacter(Character character)
        {
            if (character != null && character.TryGetComponent(out AbilitySystemComponentHolder holder))
            {
                holder.Shutdown();
            }
        }

        string GetCharacterStatus(Character character)
        {
            if (character == null) return "N/A";
            var asc = character.AbilitySystemComponent;
            var set = character.AttributeSet;

            var statusBuilder = new System.Text.StringBuilder();

            statusBuilder.AppendLine($"<b>{character.name}</b>");
            int currentLevel = (int)set.GetCurrentValue(set.Level);
            statusBuilder.AppendLine($"LV: {currentLevel:F0}");
            statusBuilder.AppendLine($"HP: {set.GetCurrentValue(set.Health):F1} / {set.GetCurrentValue(set.MaxHealth):F1}");
            statusBuilder.AppendLine($"MP: {set.GetCurrentValue(set.Mana):F1} / {set.GetCurrentValue(set.MaxMana):F1}");

            string expString;
            var levelUpData = character.LevelUpData;
            if (levelUpData != null && levelUpData.Levels.Count > 0)
            {
                int maxLevel = levelUpData.Levels.Count;
                int targetExpIndex = Mathf.Clamp(currentLevel - 1, 0, levelUpData.Levels.Count - 1);
                int targetExp = levelUpData.Levels[targetExpIndex].XpToNextLevel;

                if (currentLevel >= maxLevel)
                {
                    expString = $"EXP: {targetExp} / {targetExp} (MAX)";
                }
                else
                {
                    expString = $"EXP: {set.GetCurrentValue(set.Experience):F1} / {targetExp}";
                }
            }
            else
            {
                expString = $"EXP: {set.GetCurrentValue(set.Experience):F1}";
            }
            statusBuilder.AppendLine($"ATK: {set.GetCurrentValue(set.AttackPower):F1}   |   DEF: {set.GetCurrentValue(set.Defense):F1}  |   {expString}");

            statusBuilder.AppendLine("<b>Active Effects:</b>");
            bool hasEffects = false;
            if (asc.ActiveEffects != null && asc.ActiveEffects.Count > 0)
            {
                foreach (var activeEffect in asc.ActiveEffects)
                {
                    if (activeEffect.Spec.Def.GrantedTags.HasTag(GameplayTagManager.Request("Debuff")))
                    {
                        hasEffects = true;
                        statusBuilder.Append($" - <color=red>{activeEffect.Spec.Def.Name}</color> ");
                        if (activeEffect.Spec.Def.DurationPolicy == EDurationPolicy.HasDuration)
                        {
                            statusBuilder.Append($"({activeEffect.TimeRemaining:F1}s) ");
                        }
                        if (activeEffect.StackCount > 1)
                        {
                            statusBuilder.Append($"[Stacks: {activeEffect.StackCount}]");
                        }
                        statusBuilder.AppendLine();
                    }
                    else
                    {
                        hasEffects = true;
                        statusBuilder.Append($" - {activeEffect.Spec.Def.Name} ");
                        statusBuilder.AppendLine();
                    }
                }
            }

            if (!hasEffects)
            {
                statusBuilder.AppendLine(" - None");
            }
            statusBuilder.AppendLine("<b>Tags:</b>");
            if (asc.CombinedTags.IsEmpty)
            {
                statusBuilder.AppendLine(" - None");
            }
            else
            {
                foreach (var tag in asc.CombinedTags)
                {
                    if (tag.Name.Contains("Debuff"))
                    {
                        statusBuilder.AppendLine($" - <color=yellow>{tag.Name}</color>");
                    }
                    else if (tag.Name.Contains("Dead"))
                    {
                        statusBuilder.AppendLine($" - <color=red>{tag.Name}</color>");
                    }
                    else
                    {
                        statusBuilder.AppendLine($" - {tag.Name}");
                    }
                }
            }

            return statusBuilder.ToString();
        }
    }
}

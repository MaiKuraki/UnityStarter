using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public static class BuildCapabilityIds
    {
        public const string Cheat = "cheat";

        private static readonly string[] Known = { Cheat };

        /// <summary>
        /// True when a build request can actually expose the capability. Gates
        /// accept any syntactically valid id, so an unknown id silently never
        /// matches and is worth reporting during preflight.
        /// </summary>
        internal static bool IsKnown(string capabilityId)
        {
            if (string.IsNullOrWhiteSpace(capabilityId))
            {
                return false;
            }

            string normalized = capabilityId.Trim();
            for (int index = 0; index < Known.Length; index++)
            {
                if (string.Equals(Known[index], normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static string DescribeKnown()
        {
            return string.Join(", ", Known);
        }
    }

    public enum BuildCapabilityGateMode
    {
        Always,
        Enabled,
        Disabled
    }

    /// <summary>
    /// Optional capability condition shared by provider configurations.
    /// Always is the default so existing configurations retain their behavior.
    /// </summary>
    [Serializable]
    public sealed class BuildCapabilityGate
    {
        internal const string CapabilityIdPropertyName = nameof(capabilityId);
        internal const string ModePropertyName = nameof(mode);

        [Tooltip("Capability id defined by the active BuildRequest.")]
        [SerializeField] private string capabilityId = string.Empty;

        [Tooltip("Always ignores the capability. Enabled and Disabled compare it with the active BuildRequest.")]
        [SerializeField] private BuildCapabilityGateMode mode;

        public string CapabilityId => capabilityId?.Trim() ?? string.Empty;
        public BuildCapabilityGateMode Mode => mode;

        public bool IsSatisfied(BuildRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (mode == BuildCapabilityGateMode.Always)
            {
                return true;
            }

            IReadOnlyList<string> errors = ValidateConfiguration(
                "Build capability gate");
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(errors[0]);
            }

            bool enabled = request.IsCapabilityEnabled(CapabilityId);
            return mode == BuildCapabilityGateMode.Enabled
                ? enabled
                : !enabled;
        }

        public IReadOnlyList<string> ValidateConfiguration(string owner)
        {
            var errors = new List<string>();
            if (mode == BuildCapabilityGateMode.Always)
            {
                return errors;
            }

            if (!Enum.IsDefined(typeof(BuildCapabilityGateMode), mode))
            {
                errors.Add(
                    "Build capability gate mode must be Always, Enabled, or Disabled.");
                return errors;
            }

            string displayOwner = string.IsNullOrWhiteSpace(owner)
                ? "Build capability gate"
                : owner;
            try
            {
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    CapabilityId,
                    displayOwner + " capability id");
            }
            catch (ArgumentException exception)
            {
                errors.Add(exception.Message);
            }

            return errors;
        }

        public string Describe()
        {
            return mode == BuildCapabilityGateMode.Always
                ? "Always"
                : mode == BuildCapabilityGateMode.Enabled
                    ? $"requires capability '{CapabilityId}'"
                    : $"requires capability '{CapabilityId}' to be disabled";
        }

        internal void Configure(
            string capabilityId,
            BuildCapabilityGateMode mode)
        {
            this.capabilityId = capabilityId ?? string.Empty;
            this.mode = mode;
        }
    }

    internal static class BuildCapabilityGateExpression
    {
        internal static bool TryParse(
            string expression,
            out BuildCapabilityGate gate,
            out string error)
        {
            gate = new BuildCapabilityGate();
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(expression))
            {
                error = "Capability expression requires 'capability=<id>'.";
                return false;
            }

            string capabilityId = string.Empty;
            BuildCapabilityGateMode mode = BuildCapabilityGateMode.Enabled;
            bool hasCapability = false;
            bool hasMode = false;
            string[] entries = expression.Split(
                new[] { ';' },
                StringSplitOptions.None);
            for (int index = 0; index < entries.Length; index++)
            {
                string entry = entries[index].Trim();
                if (entry.Length == 0)
                {
                    error = "Capability expression may not contain empty entries.";
                    return false;
                }

                int separator = entry.IndexOf('=');
                if (separator <= 0 || separator == entry.Length - 1)
                {
                    error = $"Capability expression entry '{entry}' must use key=value.";
                    return false;
                }

                string key = entry.Substring(0, separator).Trim();
                string value = entry.Substring(separator + 1).Trim();
                if (string.Equals(key, "capability", StringComparison.OrdinalIgnoreCase))
                {
                    if (hasCapability)
                    {
                        error = "Capability expression may define 'capability' only once.";
                        return false;
                    }

                    hasCapability = true;
                    capabilityId = value;
                }
                else if (string.Equals(key, "when", StringComparison.OrdinalIgnoreCase))
                {
                    if (hasMode)
                    {
                        error = "Capability expression may define 'when' only once.";
                        return false;
                    }

                    hasMode = true;
                    if (!TryParseMode(value, out mode))
                    {
                        error = $"Capability expression mode '{value}' must be enabled, disabled, or always.";
                        return false;
                    }
                }
                else
                {
                    error = $"Capability expression key '{key}' is not supported.";
                    return false;
                }
            }

            if (string.IsNullOrWhiteSpace(capabilityId))
            {
                error = "Capability expression requires 'capability=<id>'.";
                return false;
            }

            gate.Configure(capabilityId, mode);
            IReadOnlyList<string> validation = gate.ValidateConfiguration(
                "Capability expression");
            if (validation.Count > 0)
            {
                error = validation[0];
                return false;
            }

            return true;
        }

        private static bool TryParseMode(
            string value,
            out BuildCapabilityGateMode mode)
        {
            if (string.Equals(value, "enabled", StringComparison.OrdinalIgnoreCase))
            {
                mode = BuildCapabilityGateMode.Enabled;
                return true;
            }

            if (string.Equals(value, "disabled", StringComparison.OrdinalIgnoreCase))
            {
                mode = BuildCapabilityGateMode.Disabled;
                return true;
            }

            if (string.Equals(value, "always", StringComparison.OrdinalIgnoreCase))
            {
                mode = BuildCapabilityGateMode.Always;
                return true;
            }

            mode = BuildCapabilityGateMode.Enabled;
            return false;
        }
    }
}

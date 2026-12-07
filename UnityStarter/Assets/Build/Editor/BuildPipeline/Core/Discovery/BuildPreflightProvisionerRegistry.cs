using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Build.Pipeline.Editor
{
    internal static class BuildPreflightProvisionerRegistry
    {
        internal static IReadOnlyList<IBuildPreflightProvisioner> Resolve()
        {
            var provisioners = new List<IBuildPreflightProvisioner>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Type type in TypeCache
                         .GetTypesDerivedFrom<IBuildPreflightProvisioner>()
                         .OrderBy(candidate => candidate.FullName, StringComparer.Ordinal))
            {
                ValidateConstructibleType(type);
                var provisioner = (IBuildPreflightProvisioner)Activator.CreateInstance(type);
                string id = provisioner.ProvisionerId?.Trim();
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    id,
                    "Build preflight provisioner id");
                if (!ids.Add(id))
                {
                    throw new InvalidOperationException(
                        $"Build preflight provisioner id '{id}' is registered more than once.");
                }

                provisioners.Add(provisioner);
            }

            return provisioners;
        }

        private static void ValidateConstructibleType(Type type)
        {
            if (type == null
                || type.IsAbstract
                || type.ContainsGenericParameters
                || type.GetConstructor(Type.EmptyTypes) == null)
            {
                throw new InvalidOperationException(
                    $"Build preflight provisioner '{type?.FullName ?? "<null>"}' " +
                    "must be a concrete type with a public parameterless constructor.");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Build.Pipeline.Editor.Integrations.AtlasPipeline
{
    internal interface IAtlasPipelineBuildApi
    {
        IReadOnlyList<string> ValidateForBuild(
            bool includeNameScan,
            ICollection<string> warnings);

        IReadOnlyList<string> ValidateManifestDrift();

        void RunForBuild(bool throwOnError);

        bool TryGetProjectPaths(
            out string settingsAssetPath,
            out string manifestPath,
            out string failure);
    }

    internal sealed class AtlasPipelineBuildApi : IAtlasPipelineBuildApi
    {
        internal static readonly AtlasPipelineBuildApi Instance =
            new AtlasPipelineBuildApi();

        private AtlasPipelineBuildApi()
        {
        }

        public IReadOnlyList<string> ValidateForBuild(
            bool includeNameScan,
            ICollection<string> warnings)
        {
            AtlasPipelineReflectionContract contract =
                AtlasPipelineReflectionContract.Require();
            return contract.ValidateForBuild(includeNameScan, warnings);
        }

        public IReadOnlyList<string> ValidateManifestDrift()
        {
            AtlasPipelineReflectionContract contract =
                AtlasPipelineReflectionContract.Require();
            return contract.ValidateManifestDrift();
        }

        public void RunForBuild(bool throwOnError)
        {
            AtlasPipelineReflectionContract contract =
                AtlasPipelineReflectionContract.Require();
            contract.RunForBuild(throwOnError);
        }

        public bool TryGetProjectPaths(
            out string settingsAssetPath,
            out string manifestPath,
            out string failure)
        {
            return AtlasPipelineReflectionContract.TryGetProjectPaths(
                out settingsAssetPath,
                out manifestPath,
                out failure);
        }
    }

    internal sealed class AtlasPipelineReflectionContract
    {
        private const string ApiTypeName =
            "CycloneGames.AtlasPipeline.AtlasPipeline";
        private const string ValidateForBuildMethodName = "ValidateForBuild";
        private const string ValidateManifestDriftMethodName =
            "ValidateManifestDrift";
        private const string RunForBuildMethodName = "RunForBuild";
        private const string SettingsAssetPathMemberName = "SettingsAssetPath";
        private const string ManifestPathMemberName = "ManifestPath";
        private static readonly object ResolutionLock = new object();
        private static bool resolutionAttempted;
        private static AtlasPipelineReflectionContract resolvedContract;
        private static string resolutionFailure;

        private readonly Type apiType;
        private readonly MethodInfo validateForBuild;
        private readonly MethodInfo validateManifestDrift;
        private readonly MethodInfo runForBuild;

        private AtlasPipelineReflectionContract(
            Type apiType,
            MethodInfo validateForBuild,
            MethodInfo validateManifestDrift,
            MethodInfo runForBuild)
        {
            this.apiType = apiType;
            this.validateForBuild = validateForBuild;
            this.validateManifestDrift = validateManifestDrift;
            this.runForBuild = runForBuild;
        }

        internal static AtlasPipelineReflectionContract Require()
        {
            if (TryResolve(out AtlasPipelineReflectionContract contract, out string failure))
            {
                return contract;
            }

            throw new InvalidOperationException(failure);
        }

        internal static bool TryResolve(
            out AtlasPipelineReflectionContract contract,
            out string failure)
        {
            lock (ResolutionLock)
            {
                if (!resolutionAttempted)
                {
                    resolutionAttempted = true;
                    resolvedContract = ResolveCore(
                        ApiTypeName,
                        out resolutionFailure);
                }

                contract = resolvedContract;
                failure = resolutionFailure;
                return contract != null;
            }
        }

        internal static bool TryGetProjectPaths(
            out string settingsAssetPath,
            out string manifestPath,
            out string failure)
        {
            settingsAssetPath = string.Empty;
            manifestPath = string.Empty;
            if (!TryResolve(out AtlasPipelineReflectionContract contract, out failure))
            {
                return false;
            }

            if (!TryReadStaticString(
                    contract.apiType,
                    SettingsAssetPathMemberName,
                    out settingsAssetPath,
                    out failure)
                || !TryReadStaticString(
                    contract.apiType,
                    ManifestPathMemberName,
                    out manifestPath,
                    out failure))
            {
                return false;
            }

            return true;
        }

        internal IReadOnlyList<string> ValidateForBuild(
            bool includeNameScan,
            ICollection<string> warnings)
        {
            object result = Invoke(
                validateForBuild,
                includeNameScan,
                warnings ?? new List<string>());
            return ToStringList(result, validateForBuild);
        }

        internal IReadOnlyList<string> ValidateManifestDrift()
        {
            return ToStringList(
                Invoke(validateManifestDrift),
                validateManifestDrift);
        }

        internal void RunForBuild(bool throwOnError)
        {
            Invoke(runForBuild, throwOnError);
        }

        private static AtlasPipelineReflectionContract ResolveCore(
            string typeName,
            out string failure)
        {
            Type apiType = FindType(typeName);
            if (apiType == null)
            {
                failure =
                    $"CycloneGames Atlas Pipeline type '{typeName}' is unavailable. Install a compatible "
                    + "'com.cyclone-games.atlas-pipeline' package or switch the Atlas build step to Disabled.";
                return null;
            }

            MethodInfo validateForBuild = FindStaticMethod(
                apiType,
                ValidateForBuildMethodName,
                typeof(bool),
                typeof(ICollection<string>));
            MethodInfo validateManifestDrift = FindStaticMethod(
                apiType,
                ValidateManifestDriftMethodName);
            MethodInfo runForBuild = FindStaticMethod(
                apiType,
                RunForBuildMethodName,
                typeof(bool));
            if (validateForBuild == null
                || validateManifestDrift == null
                || runForBuild == null)
            {
                failure =
                    $"CycloneGames Atlas Pipeline type '{apiType.FullName}' does not expose the required "
                    + "ValidateForBuild(bool, ICollection<string>), ValidateManifestDrift(), and "
                    + "RunForBuild(bool) APIs.";
                return null;
            }

            failure = null;
            return new AtlasPipelineReflectionContract(
                apiType,
                validateForBuild,
                validateManifestDrift,
                runForBuild);
        }

        private static Type FindType(string typeName)
        {
            IReadOnlyList<Assembly> assemblies;
#if UNITY_6000_7_OR_NEWER
            assemblies = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies();
#else
            assemblies = AppDomain.CurrentDomain.GetAssemblies();
#endif
            for (int assemblyIndex = 0;
                 assemblyIndex < assemblies.Count;
                 assemblyIndex++)
            {
                Type[] types;
                try
                {
                    types = assemblies[assemblyIndex].GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types
                        .Where(type => type != null)
                        .ToArray();
                }
                catch
                {
                    continue;
                }

                for (int typeIndex = 0; typeIndex < types.Length; typeIndex++)
                {
                    Type candidate = types[typeIndex];
                    if (string.Equals(
                            candidate.FullName,
                            typeName,
                            StringComparison.Ordinal))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static MethodInfo FindStaticMethod(
            Type apiType,
            string methodName,
            params Type[] parameterTypes)
        {
            MethodInfo method = apiType.GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: parameterTypes,
                modifiers: null);
            if (method == null)
            {
                return null;
            }

            return string.Equals(
                       methodName,
                       RunForBuildMethodName,
                       StringComparison.Ordinal)
                   || method.ReturnType != typeof(void)
                ? method
                : null;
        }

        private static bool TryReadStaticString(
            Type apiType,
            string memberName,
            out string value,
            out string failure)
        {
            try
            {
                PropertyInfo property = apiType.GetProperty(
                    memberName,
                    BindingFlags.Public | BindingFlags.Static);
                if (property != null
                    && property.PropertyType == typeof(string)
                    && property.GetIndexParameters().Length == 0)
                {
                    value = property.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        failure = null;
                        return true;
                    }
                }

                FieldInfo field = apiType.GetField(
                    memberName,
                    BindingFlags.Public | BindingFlags.Static);
                if (field != null && field.FieldType == typeof(string))
                {
                    value = field.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        failure = null;
                        return true;
                    }
                }
            }
            catch (Exception exception)
            {
                value = null;
                failure =
                    $"CycloneGames Atlas Pipeline member '{memberName}' could not be read: "
                    + exception.Message;
                return false;
            }

            value = null;
            failure =
                $"CycloneGames Atlas Pipeline type '{apiType.FullName}' does not expose "
                + $"a public static string member '{memberName}'.";
            return false;
        }

        private static object Invoke(MethodInfo method, params object[] arguments)
        {
            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }

        private static IReadOnlyList<string> ToStringList(
            object value,
            MethodInfo method)
        {
            if (value is IEnumerable<string> values)
            {
                return values.ToArray();
            }

            throw new InvalidOperationException(
                $"CycloneGames Atlas Pipeline method '{method.DeclaringType?.FullName}.{method.Name}' "
                + "must return IEnumerable<string>.");
        }
    }
}

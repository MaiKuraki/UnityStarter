using System.Collections.Generic;
using CycloneGames.UIFramework.Editor;
using CycloneGames.UIFramework.Editor.Presentation;
using CycloneGames.UIFramework.Presentation;
using CycloneGames.UIFramework.Presentation.UniversalRenderPipeline;
using UnityEditor;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor.Presentation.UniversalRenderPipeline
{
    public class URPCompositionDiagnosticsWindow : EditorWindow
    {
        private const int MaximumSnapshotEntries = 32;
        private const string ProfileSearchFilter = "t:UIPresentationProfile";
        private const string ResourceSearchFilter =
            "t:URPCompositionResources";

        private readonly List<ProfileSnapshot> profileSnapshots =
            new List<ProfileSnapshot>(MaximumSnapshotEntries);
        private readonly List<ResourceSnapshot> resourceSnapshots =
            new List<ResourceSnapshot>(MaximumSnapshotEntries);

        public int SnapshotCount => profileSnapshots.Count;

        public int ResourceSnapshotCount => resourceSnapshots.Count;

        [MenuItem("Tools/CycloneGames/UI Framework/Presentation Composition Diagnostics")]
        public static void Open()
        {
            URPCompositionDiagnosticsWindow window =
                GetWindow<URPCompositionDiagnosticsWindow>();
            window.titleContent = new GUIContent("Presentation Composition");
            window.RefreshSnapshot();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Presentation Composition");
            RefreshSnapshot();
        }

        public void RefreshSnapshot()
        {
            profileSnapshots.Clear();
            resourceSnapshots.Clear();

            string[] profileGuids = AssetDatabase.FindAssets(ProfileSearchFilter);
            for (int index = 0;
                 index < profileGuids.Length
                 && profileSnapshots.Count < MaximumSnapshotEntries;
                 index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(profileGuids[index]);
                UIPresentationProfile profile =
                    AssetDatabase.LoadAssetAtPath<UIPresentationProfile>(path);
                if (profile == null)
                {
                    continue;
                }

                UIPresentationResult result = profile.Validate();
                bool valid = result.Succeeded;
                string error = valid
                    ? string.Empty
                    : result.Failure.ErrorKey.Value + ": " + result.Failure.Detail;
                profileSnapshots.Add(new ProfileSnapshot(
                    string.IsNullOrEmpty(profile.name)
                        ? "Unnamed Profile"
                        : profile.name,
                    string.IsNullOrEmpty(profile.BackendKey)
                        ? "-"
                        : profile.BackendKey,
                    valid,
                    profile.OptInCapabilityKeys.Length > 0,
                    error));
            }

            string[] resourceGuids =
                AssetDatabase.FindAssets(ResourceSearchFilter);
            for (int index = 0;
                 index < resourceGuids.Length
                 && resourceSnapshots.Count < MaximumSnapshotEntries;
                 index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(resourceGuids[index]);
                URPCompositionResources resources =
                    AssetDatabase.LoadAssetAtPath<
                        URPCompositionResources>(path);
                if (resources == null)
                {
                    continue;
                }

                UIPresentationResourceLeaseResult resolved = resources.Resolve(
                    new UIPresentationResourceRequest(
                        string.Empty,
                        URPCompositionResourceKeys.StylizeMaterial));
                string error = string.Empty;
                if (resolved.Succeeded)
                {
                    resolved.Lease.Release();
                }
                else if (resolved.Failure.IsFailure)
                {
                    error = resolved.Failure.ErrorKey.Value
                        + ": "
                        + resolved.Failure.Detail;
                }

                resourceSnapshots.Add(new ResourceSnapshot(
                    string.IsNullOrEmpty(resources.name)
                        ? "Unnamed Resources"
                        : resources.name,
                    resolved.Succeeded,
                    error));
            }
        }

        private void OnGUI()
        {
            InspectorUiUtility.DrawInspectorTitle(
                "Presentation Composition Diagnostics",
                "Read-only snapshot of profiles and injectable resource bindings",
                InspectorUiUtility.RuntimeColor);

            if (GUILayout.Button("Refresh Snapshot"))
            {
                RefreshSnapshot();
            }

            DrawProfiles();
            DrawResources();
        }

        private void DrawProfiles()
        {
            bool expanded = InspectorUiUtility.DrawFoldoutHeader(
                "Presentation Profiles",
                true,
                InspectorUiUtility.SetupColor,
                profileSnapshots.Count.ToString(),
                InspectorUiUtility.KeyColor,
                "Read-only snapshot of presentation profiles discovered on demand.");
            if (!expanded)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            if (profileSnapshots.Count == 0)
            {
                InspectorUiUtility.DrawStatusRow(
                    "Profiles",
                    "None found",
                    InspectorUiUtility.NeutralColor);
            }
            else
            {
                for (int index = 0; index < profileSnapshots.Count; index++)
                {
                    ProfileSnapshot entry = profileSnapshots[index];
                    InspectorUiUtility.DrawStatusRow(
                        entry.DisplayName,
                        entry.Valid ? "Valid" : "Invalid",
                        entry.Valid
                            ? InspectorUiUtility.SuccessColor
                            : InspectorUiUtility.WarningColor);
                    InspectorUiUtility.DrawStatusRow(
                        "  Backend",
                        entry.BackendKey,
                        InspectorUiUtility.RuntimeColor);
                    InspectorUiUtility.DrawStatusRow(
                        "  Opt-in",
                        entry.HasOptIn ? "Enabled" : "None",
                        entry.HasOptIn
                            ? InspectorUiUtility.WarningColor
                            : InspectorUiUtility.NeutralColor);
                    if (!entry.Valid)
                    {
                        InspectorUiUtility.DrawStatusRow(
                            "  Error",
                            string.IsNullOrEmpty(entry.Error)
                                ? "Validation failed"
                                : entry.Error,
                            InspectorUiUtility.WarningColor);
                    }
                }
            }

            InspectorUiUtility.EndPanel();
        }

        private void DrawResources()
        {
            bool expanded = InspectorUiUtility.DrawFoldoutHeader(
                "Resource Providers",
                true,
                InspectorUiUtility.AssetColor,
                resourceSnapshots.Count.ToString(),
                InspectorUiUtility.KeyColor,
                "Read-only snapshot of default URP presentation resource providers.");
            if (!expanded)
            {
                return;
            }

            InspectorUiUtility.BeginPanel();
            if (resourceSnapshots.Count == 0)
            {
                InspectorUiUtility.DrawStatusRow(
                    "Resource assets",
                    "None found",
                    InspectorUiUtility.NeutralColor);
            }
            else
            {
                for (int index = 0; index < resourceSnapshots.Count; index++)
                {
                    ResourceSnapshot entry = resourceSnapshots[index];
                    InspectorUiUtility.DrawStatusRow(
                        entry.DisplayName,
                        entry.Available ? "Available" : "Unavailable",
                        entry.Available
                            ? InspectorUiUtility.SuccessColor
                            : InspectorUiUtility.WarningColor);
                    if (!entry.Available)
                    {
                        InspectorUiUtility.DrawStatusRow(
                            "  Error",
                            string.IsNullOrEmpty(entry.Error)
                                ? "Resource unavailable"
                                : entry.Error,
                            InspectorUiUtility.WarningColor);
                    }
                }
            }

            InspectorUiUtility.DrawStatusRow(
                "Stylize key",
                URPCompositionResourceKeys.StylizeMaterial.Value,
                InspectorUiUtility.AssetColor);
            InspectorUiUtility.EndPanel();
        }

        private readonly struct ProfileSnapshot
        {
            public ProfileSnapshot(
                string displayName,
                string backendKey,
                bool valid,
                bool hasOptIn,
                string error)
            {
                DisplayName = displayName;
                BackendKey = backendKey;
                Valid = valid;
                HasOptIn = hasOptIn;
                Error = error;
            }

            public string DisplayName { get; }

            public string BackendKey { get; }

            public bool Valid { get; }

            public bool HasOptIn { get; }

            public string Error { get; }
        }

        private readonly struct ResourceSnapshot
        {
            public ResourceSnapshot(
                string displayName,
                bool available,
                string error)
            {
                DisplayName = displayName;
                Available = available;
                Error = error;
            }

            public string DisplayName { get; }

            public bool Available { get; }

            public string Error { get; }
        }
    }
}

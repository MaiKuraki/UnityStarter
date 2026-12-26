using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas), typeof(GraphicRaycaster))]
    public sealed class UILayer : MonoBehaviour
    {
        private const int InitialWindowCapacity = 8;

        [SerializeField]
        [Tooltip("Layer definition asset bound to this canvas slot. Each UIRoot must bind a configuration to exactly one UILayer.")]
        private UILayerConfiguration configuration;

        private readonly List<UIWindow> _windows =
            new List<UIWindow>(InitialWindowCapacity);
        private readonly Dictionary<string, UIWindow> _windowById =
            new Dictionary<string, UIWindow>(InitialWindowCapacity, StringComparer.Ordinal);
        private Canvas _canvas;
        private GraphicRaycaster _raycaster;
        private bool _initialized;

        public UILayerConfiguration Configuration => configuration;
        public string LayerID => configuration != null ? configuration.LayerID : string.Empty;
        public string DisplayName => configuration != null ? configuration.DisplayName : string.Empty;
        public Canvas UICanvas => _canvas;
        public GraphicRaycaster WindowGraphicRaycaster => _raycaster;
        public int WindowCount => _windows.Count;
        public bool IsInitialized => _initialized;

        private void Awake() => EnsureInitialized();

        internal void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _canvas = GetComponent<Canvas>();
            _raycaster = GetComponent<GraphicRaycaster>();
            _initialized = true;
        }

        public bool TryGetWindow(string windowId, out UIWindow window)
        {
            if (!string.IsNullOrEmpty(windowId) &&
                _windowById.TryGetValue(windowId, out UIWindow candidate) &&
                candidate != null)
            {
                window = candidate;
                return true;
            }

            window = null;
            return false;
        }

        public void CopyWindows(List<UIWindow> destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            destination.Clear();
            for (int i = 0; i < _windows.Count; i++)
            {
                UIWindow window = _windows[i];
                // Never hand a destroyed window to a caller: a fake-null entry would surface as
                // MissingReferenceException at the first property access.
                if (window != null)
                {
                    destination.Add(window);
                }
            }
        }

        internal void Attach(UIWindow window)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            EnsureInitialized();
            if (TryGetWindow(window.WindowId, out UIWindow existing) && !ReferenceEquals(existing, window))
            {
                throw new InvalidOperationException(
                    $"Layer '{LayerID}' already contains window '{window.WindowId}'.");
            }

            if (_windows.Contains(window))
            {
                return;
            }

            window.transform.SetParent(transform, false);
            window.SetLayer(this);
            if (!string.IsNullOrEmpty(window.WindowId))
            {
                _windowById[window.WindowId] = window;
            }

            InsertSorted(window);
        }

        internal bool Detach(UIWindow window)
        {
            if (ReferenceEquals(window, null))
            {
                return false;
            }

            int index = _windows.IndexOf(window);
            if (index < 0)
            {
                return false;
            }

            _windows.RemoveAt(index);
            if (!string.IsNullOrEmpty(window.WindowId) &&
                _windowById.TryGetValue(window.WindowId, out UIWindow tracked) &&
                ReferenceEquals(tracked, window))
            {
                _windowById.Remove(window.WindowId);
            }

            window.SetLayer(null);
            return true;
        }

        private void InsertSorted(UIWindow window)
        {
            int index = _windows.Count;
            while (index > 0 && _windows[index - 1] != null && _windows[index - 1].Priority > window.Priority)
            {
                index--;
            }

            _windows.Insert(index, window);

            // Invariant: window child order equals _windows order, so draw order follows priority.
            // The sibling index comes from the neighbouring window because the layer may also own
            // non-window children, where a raw _windows index would misplace the window.
            if (window.transform.parent == transform)
            {
                window.transform.SetSiblingIndex(ResolveSiblingIndex(index, window));
            }
        }

        private int ResolveSiblingIndex(int windowIndex, UIWindow window)
        {
            if (windowIndex > 0)
            {
                UIWindow previous = _windows[windowIndex - 1];
                if (previous != null)
                {
                    return previous.transform.GetSiblingIndex() + 1;
                }
            }

            // First window: place it after pre-existing decorations so a background stays behind.
            int childCount = transform.childCount;
            Transform self = window.transform;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (ReferenceEquals(child, self))
                {
                    continue;
                }

                if (child.GetComponent<UIWindow>() != null)
                {
                    return i;
                }
            }

            return Mathf.Max(0, childCount - 1);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _windows.Count; i++)
            {
                UIWindow window = _windows[i];
                if (window != null)
                {
                    window.SetLayer(null);
                }
            }

            _windows.Clear();
            _windowById.Clear();
            _initialized = false;
        }
    }
}

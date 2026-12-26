using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor.Lifecycle
{
    internal static class MatrixDimensions
    {
        public const int DimensionCount = 8;

        public const int SourcePrefabReference = 0;
        public const int SourceAssetReference = 1;
        public const int SourcePathLocation = 2;

        public const int BindersNone = 0;
        public const int BindersSingle = 1;
        public const int BindersThreeWithFailingSecond = 2;

        public const int TransitionNone = 0;
        public const int TransitionSyncSuccess = 1;
        public const int TransitionThrowOnOpen = 2;
        public const int TransitionCancelOnOpen = 3;

        public const int OptionsPlain = 0;
        public const int OptionsContext = 1;
        public const int OptionsOpenerWithContext = 2;
        public const int OptionsOpenerSuppressed = 3;
        public const int OptionsSceneBoundOverrideTrue = 4;
        public const int OptionsSceneBoundOverrideFalse = 5;

        public const int NavigationDisabled = 0;
        public const int NavigationEnabled = 1;

        public const int CanvasInherit = 0;
        public const int CanvasIsolated = 1;

        public const int CullDisabled = 0;
        public const int CullEnabled = 1;

        public const int CapacityBoundarySingleSlot = 0;
        public const int CapacityRelaxed = 1;

        public const string TargetWindowId = "LifecycleTarget";

        public const string OpenerWindowId = "LifecycleOpener";

        public static int DomainSize(int dimension)
        {
            switch (dimension)
            {
                case 0: return 3;
                case 1: return 3;
                case 2: return 4;
                case 3: return 6;
                case 4: return 2;
                case 5: return 2;
                case 6: return 2;
                case 7: return 2;
                default: throw new ArgumentOutOfRangeException(nameof(dimension));
            }
        }

        public static string DimensionName(int dimension)
        {
            switch (dimension)
            {
                case 0: return "1.Source";
                case 1: return "2.Binders";
                case 2: return "3.Transition";
                case 3: return "4.OpenOptions";
                case 4: return "5.Navigation";
                case 5: return "6.Canvas";
                case 6: return "7.CullWhenHidden";
                case 7: return "8.Capacity";
                default: throw new ArgumentOutOfRangeException(nameof(dimension));
            }
        }

        public static string SourceName(int value)
        {
            switch (value)
            {
                case SourcePrefabReference: return "PrefabReference";
                case SourceAssetReference: return "AssetReference";
                case SourcePathLocation: return "PathLocation";
                default: return "Source?" + value;
            }
        }

        public static string BindersName(int value)
        {
            switch (value)
            {
                case BindersNone: return "None";
                case BindersSingle: return "Single";
                case BindersThreeWithFailingSecond: return "ThreeWithFailingSecond";
                default: return "Binders?" + value;
            }
        }

        public static string TransitionName(int value)
        {
            switch (value)
            {
                case TransitionNone: return "Null";
                case TransitionSyncSuccess: return "SyncSuccess";
                case TransitionThrowOnOpen: return "ThrowOnOpen";
                case TransitionCancelOnOpen: return "CancelOnOpen";
                default: return "Transition?" + value;
            }
        }

        public static string OptionsName(int value)
        {
            switch (value)
            {
                case OptionsPlain: return "Plain";
                case OptionsContext: return "Context";
                case OptionsOpenerWithContext: return "OpenerWithContext";
                case OptionsOpenerSuppressed: return "OpenerSuppressed";
                case OptionsSceneBoundOverrideTrue: return "SceneBoundOverrideTrue";
                case OptionsSceneBoundOverrideFalse: return "SceneBoundOverrideFalse";
                default: return "Options?" + value;
            }
        }

        public static string NavigationName(int value)
        {
            return value == NavigationEnabled ? "Enabled" : "Disabled";
        }

        public static string CanvasName(int value)
        {
            return value == CanvasIsolated ? "IsolatedCanvas" : "InheritLayerCanvas";
        }

        public static string CullName(int value)
        {
            return value == CullEnabled ? "Cull" : "NoCull";
        }

        public static string CapacityName(int value)
        {
            return value == CapacityBoundarySingleSlot
                ? "Boundary(MaxActive=1,MaxInstantiatesPerFrame=1)"
                : "Relaxed(MaxActive=8,MaxInstantiatesPerFrame=2)";
        }

        public static int ValueCount(int dimension)
        {
            return DomainSize(dimension);
        }
    }

    internal struct MatrixCase
    {
        public int Source;
        public int Binders;
        public int Transition;
        public int Options;
        public int Navigation;
        public int Canvas;
        public int Cull;
        public int Capacity;

        public MatrixCase(
            int source,
            int binders,
            int transition,
            int options,
            int navigation,
            int canvas,
            int cull,
            int capacity)
        {
            Source = source;
            Binders = binders;
            Transition = transition;
            Options = options;
            Navigation = navigation;
            Canvas = canvas;
            Cull = cull;
            Capacity = capacity;
        }

        public void WriteValues(int[] buffer)
        {
            buffer[0] = Source;
            buffer[1] = Binders;
            buffer[2] = Transition;
            buffer[3] = Options;
            buffer[4] = Navigation;
            buffer[5] = Canvas;
            buffer[6] = Cull;
            buffer[7] = Capacity;
        }

        public bool RequiresPreOpenedOpener()
        {
            return Options == MatrixDimensions.OptionsOpenerWithContext ||
                   Options == MatrixDimensions.OptionsOpenerSuppressed;
        }

        public int EffectiveTransition()
        {
            return Options == MatrixDimensions.OptionsOpenerSuppressed
                ? MatrixDimensions.TransitionNone
                : Transition;
        }

        public string Describe()
        {
            return "D1=" + MatrixDimensions.SourceName(Source) +
                   "|D2=" + MatrixDimensions.BindersName(Binders) +
                   "|D3=" + MatrixDimensions.TransitionName(Transition) +
                   "|D4=" + MatrixDimensions.OptionsName(Options) +
                   "|D5=" + MatrixDimensions.NavigationName(Navigation) +
                   "|D6=" + MatrixDimensions.CanvasName(Canvas) +
                   "|D7=" + MatrixDimensions.CullName(Cull) +
                   "|D8=" + MatrixDimensions.CapacityName(Capacity);
        }
    }

    internal enum ExpectedOpenOutcome
    {
        Success = 0,
        CapacityRejected = 1,
        BinderRejected = 2,
        TransitionThrew = 3,
        TransitionCanceled = 4,
    }

    internal static class OpenOutcomePredictor
    {
        public static ExpectedOpenOutcome Predict(MatrixCase tuple)
        {
            if (tuple.Capacity == MatrixDimensions.CapacityBoundarySingleSlot && tuple.RequiresPreOpenedOpener())
            {
                return ExpectedOpenOutcome.CapacityRejected;
            }

            if (tuple.Binders == MatrixDimensions.BindersThreeWithFailingSecond)
            {
                return ExpectedOpenOutcome.BinderRejected;
            }

            int transition = tuple.EffectiveTransition();
            if (transition == MatrixDimensions.TransitionThrowOnOpen)
            {
                return ExpectedOpenOutcome.TransitionThrew;
            }

            if (transition == MatrixDimensions.TransitionCancelOnOpen)
            {
                return ExpectedOpenOutcome.TransitionCanceled;
            }

            return ExpectedOpenOutcome.Success;
        }
    }

    internal static class PairwiseCases
    {
        public const int MinimumRequiredCases = 48;

        private const int GeneratorSeed = 20240607;

        private static List<MatrixCase> _cachedCases;
        private static int[,] _pairOffset;
        private static int _pairSlotCount;

        public static List<MatrixCase> GetCases()
        {
            if (_cachedCases == null)
            {
                _cachedCases = Build();
            }

            return _cachedCases;
        }

        public static List<MatrixCase> Rebuild()
        {
            return Build();
        }

        public static int PairCount()
        {
            EnsureLayout();
            return _pairSlotCount;
        }

        public static bool VerifyCoverage(List<MatrixCase> cases, out string missing)
        {
            EnsureLayout();
            bool[] covered = new bool[_pairSlotCount];
            int[] values = new int[MatrixDimensions.DimensionCount];
            for (int c = 0; c < cases.Count; c++)
            {
                cases[c].WriteValues(values);
                MarkCovered(covered, values);
            }

            for (int i = 0; i < MatrixDimensions.DimensionCount; i++)
            {
                for (int j = i + 1; j < MatrixDimensions.DimensionCount; j++)
                {
                    int domainJ = MatrixDimensions.DomainSize(j);
                    int offset = _pairOffset[i, j];
                    for (int a = 0; a < MatrixDimensions.DomainSize(i); a++)
                    {
                        for (int b = 0; b < domainJ; b++)
                        {
                            if (!covered[offset + a * domainJ + b])
                            {
                                missing = MatrixDimensions.DimensionName(i) + "=" + a +
                                          " x " + MatrixDimensions.DimensionName(j) + "=" + b;
                                return false;
                            }
                        }
                    }
                }
            }

            missing = null;
            return true;
        }

        private static List<MatrixCase> Build()
        {
            EnsureLayout();
            List<MatrixCase> universe = EnumerateAllTuples();
            List<int> order = ShuffledOrder(universe.Count);
            bool[] covered = new bool[_pairSlotCount];
            bool[] picked = new bool[universe.Count];
            List<MatrixCase> cases = new List<MatrixCase>(MinimumRequiredCases + 16);
            int[] values = new int[MatrixDimensions.DimensionCount];

            int remaining = _pairSlotCount;
            while (remaining > 0)
            {
                int bestIndex = -1;
                int bestGain = 0;
                for (int k = 0; k < order.Count; k++)
                {
                    int candidateIndex = order[k];
                    if (picked[candidateIndex])
                    {
                        continue;
                    }

                    universe[candidateIndex].WriteValues(values);
                    int gain = CountGain(covered, values);
                    if (gain > bestGain)
                    {
                        bestGain = gain;
                        bestIndex = candidateIndex;
                    }
                }

                if (bestIndex < 0 || bestGain == 0)
                {
                    // Unreachable for a well formed domain; break out instead of spinning.
                    break;
                }

                universe[bestIndex].WriteValues(values);
                remaining -= MarkCovered(covered, values);
                picked[bestIndex] = true;
                cases.Add(universe[bestIndex]);
            }

            // Pad with deterministically chosen extra tuples: they add no pairwise value but
            // keep the matrix wide enough for higher-order combinations to show up.
            for (int k = 0; k < order.Count && cases.Count < MinimumRequiredCases; k++)
            {
                int candidateIndex = order[k];
                if (picked[candidateIndex])
                {
                    continue;
                }

                picked[candidateIndex] = true;
                cases.Add(universe[candidateIndex]);
            }

            return cases;
        }

        private static void EnsureLayout()
        {
            if (_pairOffset != null)
            {
                return;
            }

            _pairOffset = new int[MatrixDimensions.DimensionCount, MatrixDimensions.DimensionCount];
            int cursor = 0;
            for (int i = 0; i < MatrixDimensions.DimensionCount; i++)
            {
                for (int j = i + 1; j < MatrixDimensions.DimensionCount; j++)
                {
                    _pairOffset[i, j] = cursor;
                    cursor += MatrixDimensions.DomainSize(i) * MatrixDimensions.DomainSize(j);
                }
            }

            _pairSlotCount = cursor;
        }

        private static int CountGain(bool[] covered, int[] values)
        {
            int gain = 0;
            for (int i = 0; i < MatrixDimensions.DimensionCount; i++)
            {
                for (int j = i + 1; j < MatrixDimensions.DimensionCount; j++)
                {
                    int domainJ = MatrixDimensions.DomainSize(j);
                    int slot = _pairOffset[i, j] + values[i] * domainJ + values[j];
                    if (!covered[slot])
                    {
                        gain++;
                    }
                }
            }

            return gain;
        }

        private static int MarkCovered(bool[] covered, int[] values)
        {
            int marked = 0;
            for (int i = 0; i < MatrixDimensions.DimensionCount; i++)
            {
                for (int j = i + 1; j < MatrixDimensions.DimensionCount; j++)
                {
                    int domainJ = MatrixDimensions.DomainSize(j);
                    int slot = _pairOffset[i, j] + values[i] * domainJ + values[j];
                    if (!covered[slot])
                    {
                        covered[slot] = true;
                        marked++;
                    }
                }
            }

            return marked;
        }

        private static List<MatrixCase> EnumerateAllTuples()
        {
            List<MatrixCase> tuples = new List<MatrixCase>(4096);
            for (int d0 = 0; d0 < MatrixDimensions.DomainSize(0); d0++)
            {
                for (int d1 = 0; d1 < MatrixDimensions.DomainSize(1); d1++)
                {
                    for (int d2 = 0; d2 < MatrixDimensions.DomainSize(2); d2++)
                    {
                        for (int d3 = 0; d3 < MatrixDimensions.DomainSize(3); d3++)
                        {
                            for (int d4 = 0; d4 < MatrixDimensions.DomainSize(4); d4++)
                            {
                                for (int d5 = 0; d5 < MatrixDimensions.DomainSize(5); d5++)
                                {
                                    for (int d6 = 0; d6 < MatrixDimensions.DomainSize(6); d6++)
                                    {
                                        for (int d7 = 0; d7 < MatrixDimensions.DomainSize(7); d7++)
                                        {
                                            tuples.Add(new MatrixCase(d0, d1, d2, d3, d4, d5, d6, d7));
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return tuples;
        }

        private static List<int> ShuffledOrder(int count)
        {
            List<int> order = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                order.Add(i);
            }

            var random = new System.Random(GeneratorSeed);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int swap = random.Next(i + 1);
                int value = order[i];
                order[i] = order[swap];
                order[swap] = value;
            }

            return order;
        }
    }

    internal static class OpenOptionsFactory
    {
        public static UIOpenOptions Create(int variant, object contextPayload, IUIWindowTransitionDriver driver)
        {
            switch (variant)
            {
                case MatrixDimensions.OptionsPlain:
                    return new UIOpenOptions(null, null, null, default, driver, false);
                case MatrixDimensions.OptionsContext:
                    return new UIOpenOptions(null, contextPayload, null, default, driver, false);
                case MatrixDimensions.OptionsOpenerWithContext:
                    return new UIOpenOptions(
                        MatrixDimensions.OpenerWindowId, contextPayload, null, default, driver, false);
                case MatrixDimensions.OptionsOpenerSuppressed:
                    return new UIOpenOptions(
                        MatrixDimensions.OpenerWindowId, null, null, default, driver, true);
                case MatrixDimensions.OptionsSceneBoundOverrideTrue:
                    return new UIOpenOptions(null, contextPayload, true, default, driver, false);
                case MatrixDimensions.OptionsSceneBoundOverrideFalse:
                    return new UIOpenOptions(null, null, false, default, driver, false);
                default:
                    throw new ArgumentOutOfRangeException(nameof(variant));
            }
        }
    }

    internal sealed class TrackingLease<TAsset> : IUIAssetLease<TAsset> where TAsset : UnityEngine.Object
    {
        private readonly TrackingAssetProvider _owner;
        private readonly bool _isConfiguration;

        public TrackingLease(TAsset asset, TrackingAssetProvider owner, bool isConfiguration)
        {
            Asset = asset;
            _owner = owner;
            _isConfiguration = isConfiguration;
        }

        public TAsset Asset { get; }

        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;
            if (_owner != null)
            {
                _owner.NotifyLeaseDisposed(_isConfiguration, DisposeCount);
            }
        }
    }

    internal sealed class TrackingAssetProvider : IUIWindowAssetProvider
    {
        private readonly Dictionary<string, UIWindowConfiguration> _configurations =
            new Dictionary<string, UIWindowConfiguration>(16, StringComparer.Ordinal);
        private readonly Dictionary<string, GameObject> _prefabs =
            new Dictionary<string, GameObject>(16, StringComparer.Ordinal);

        public bool GateConfigurationAcquisition;
        public bool GatePrefabAcquisition;
        public bool IgnoreCancellation;
        public UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>> ConfigurationGate;
        public UniTaskCompletionSource<IUIAssetLease<GameObject>> PrefabGate;

        public int ConfigurationAcquireCount { get; private set; }
        public int PrefabAcquireCount { get; private set; }
        public int ConfigurationDisposeCount { get; private set; }
        public int PrefabDisposeCount { get; private set; }
        public int DoubleDisposeCount { get; private set; }
        public int MissingConfigurationCount { get; private set; }
        public int MissingPrefabCount { get; private set; }
        public string LastConfigurationWindowId { get; private set; }
        public UIAssetReference LastPrefabReference { get; private set; }

        public int ConfigurationOutstanding
        {
            get { return ConfigurationAcquireCount - ConfigurationDisposeCount; }
        }

        public int PrefabOutstanding
        {
            get { return PrefabAcquireCount - PrefabDisposeCount; }
        }

        public void Map(string windowId, UIWindowConfiguration configuration, GameObject prefab)
        {
            if (configuration != null)
            {
                _configurations[windowId] = configuration;
            }

            if (prefab != null)
            {
                _prefabs[PrefabLocation(windowId)] = prefab;
            }
        }

        public static string PrefabLocation(string windowId)
        {
            return "UI/" + windowId;
        }

        public void ResetCounters()
        {
            ConfigurationAcquireCount = 0;
            PrefabAcquireCount = 0;
            ConfigurationDisposeCount = 0;
            PrefabDisposeCount = 0;
            DoubleDisposeCount = 0;
            MissingConfigurationCount = 0;
            MissingPrefabCount = 0;
            LastConfigurationWindowId = null;
            LastPrefabReference = default;
        }

        internal void NotifyLeaseDisposed(bool isConfiguration, int disposeCount)
        {
            if (disposeCount > 1)
            {
                DoubleDisposeCount++;
            }

            if (isConfiguration)
            {
                ConfigurationDisposeCount++;
            }
            else
            {
                PrefabDisposeCount++;
            }
        }

        public UniTask<IUIAssetLease<UIWindowConfiguration>> AcquireConfigurationAsync(
            string windowId,
            UIAssetLoadContext context,
            CancellationToken cancellationToken)
        {
            ConfigurationAcquireCount++;
            LastConfigurationWindowId = windowId;

            if (GateConfigurationAcquisition && ConfigurationGate != null)
            {
                return IgnoreCancellation
                    ? ConfigurationGate.Task
                    : ConfigurationGate.Task.AttachExternalCancellation(cancellationToken);
            }

            UIWindowConfiguration configuration;
            if (string.IsNullOrEmpty(windowId) || !_configurations.TryGetValue(windowId, out configuration))
            {
                MissingConfigurationCount++;
                return Faulted<IUIAssetLease<UIWindowConfiguration>>(new InvalidOperationException(
                    "Lifecycle provider has no configuration mapping for '" + windowId + "'."));
            }

            var lease = new TrackingLease<UIWindowConfiguration>(configuration, this, true);
            return UniTask.FromResult<IUIAssetLease<UIWindowConfiguration>>(lease);
        }

        public UniTask<IUIAssetLease<GameObject>> AcquirePrefabAsync(
            UIAssetReference reference,
            UIAssetLoadContext context,
            CancellationToken cancellationToken)
        {
            PrefabAcquireCount++;
            LastPrefabReference = reference;

            if (GatePrefabAcquisition && PrefabGate != null)
            {
                return IgnoreCancellation
                    ? PrefabGate.Task
                    : PrefabGate.Task.AttachExternalCancellation(cancellationToken);
            }

            GameObject prefab;
            string location = reference.Location;
            if (string.IsNullOrEmpty(location) || !_prefabs.TryGetValue(location, out prefab))
            {
                MissingPrefabCount++;
                return Faulted<IUIAssetLease<GameObject>>(new InvalidOperationException(
                    "Lifecycle provider has no prefab mapping for '" + location + "'."));
            }

            var lease = new TrackingLease<GameObject>(prefab, this, false);
            return UniTask.FromResult<IUIAssetLease<GameObject>>(lease);
        }

        private static UniTask<T> Faulted<T>(Exception exception)
        {
            var source = new UniTaskCompletionSource<T>();
            source.TrySetException(exception);
            return source.Task;
        }
    }

    internal sealed class TrackingBinder : IUIWindowBinder
    {
        private readonly string _name;

        public TrackingBinder(string name)
        {
            _name = name;
            Events = new List<string>(8);
            ThrowOnStage = -1;
            SelfCloseOnStage = -1;
            RecordEvents = true;
        }

        public string Name { get { return _name; } }
        public List<string> Events { get; }

        public bool RecordEvents;

        public bool ThrowOnBind;
        public bool ThrowOnDispose;
        public int ThrowOnStage;
        public string ThrowForWindowId;
        public int SelfCloseOnStage;
        public int FinishedCloseStateValue;

        public int BindCount { get; private set; }

        public int BindFaultCount { get; private set; }

        public int DisposeCount { get; private set; }
        public int CallbackCount { get; private set; }
        public int SelfCloseGuardHitCount { get; private set; }
        public UIWindow LastBoundWindow { get; private set; }

        public IUIWindowBinding Bind(UIWindowBindingContext context)
        {
            BindCount++;
            LastBoundWindow = context.Window;
            if (RecordEvents)
            {
                Events.Add(_name + ":Bind:" + context.Window.WindowId);
            }

            if (ThrowOnBind && Matches(ThrowForWindowId, context.Window.WindowId))
            {
                BindFaultCount++;
                throw new InvalidOperationException(_name + " bind failed.");
            }

            return new Binding(this, context.UIService, context.Window);
        }

        private static bool Matches(string filter, string windowId)
        {
            return filter == null || string.Equals(filter, windowId, StringComparison.Ordinal);
        }

        private sealed class Binding : IUIWindowBinding
        {
            private TrackingBinder _owner;
            private readonly IUIService _uiService;
            private readonly UIWindow _window;
            private readonly string _windowId;

            public Binding(TrackingBinder owner, IUIService uiService, UIWindow window)
            {
                _owner = owner;
                _uiService = uiService;
                _window = window;
                _windowId = window != null ? window.WindowId : string.Empty;
            }

            public void OnWindowStateChanged(WindowStateCallbackType state)
            {
                TrackingBinder owner = _owner;
                if (owner == null)
                {
                    return;
                }

                owner.CallbackCount++;
                if (owner.RecordEvents)
                {
                    owner.Events.Add(owner.Name + ":" + state + ":" + _windowId);
                }

                if (state == WindowStateCallbackType.OnFinishedClose && _window != null)
                {
                    owner.FinishedCloseStateValue = (int)_window.State;
                }

                if (owner.ThrowOnStage == (int)state && Matches(owner.ThrowForWindowId, _windowId))
                {
                    throw new InvalidOperationException(
                        owner.Name + " callback " + state + " failed for '" + _windowId + "'.");
                }

                if (owner.SelfCloseOnStage == (int)state && Matches(owner.SelfCloseForTarget(), _windowId))
                {
                    try
                    {
                        UniTask<bool> reentrant = _uiService.CloseAsync(_windowId);
                        reentrant.Forget();
                    }
                    catch (InvalidOperationException)
                    {
                        owner.SelfCloseGuardHitCount++;
                    }
                }
            }

            public void Dispose()
            {
                TrackingBinder owner = _owner;
                if (owner == null)
                {
                    return;
                }

                _owner = null;
                owner.DisposeCount++;
                if (owner.RecordEvents)
                {
                    owner.Events.Add(owner.Name + ":Dispose:" + _windowId);
                }

                if (owner.ThrowOnDispose)
                {
                    throw new InvalidOperationException(owner.Name + " dispose failed.");
                }
            }
        }

        private string SelfCloseForTarget()
        {
            return ThrowForWindowId;
        }
    }

    internal sealed class ControlledTransitionDriver : IUIWindowTransitionDriver
    {
        public string OpenThrowMessage;
        public string CloseThrowMessage;
        public bool CancelOpen;
        public bool CancelClose;
        public UniTaskCompletionSource CloseGate;

        public int OpenCallCount { get; private set; }
        public int CloseCallCount { get; private set; }

        public UniTask PlayOpenAsync(UIWindow window, CancellationToken cancellationToken)
        {
            OpenCallCount++;
            if (OpenThrowMessage != null)
            {
                throw new InvalidOperationException(OpenThrowMessage);
            }

            if (CancelOpen)
            {
                return UniTask.FromCanceled(new CancellationToken(canceled: true));
            }

            return UniTask.CompletedTask;
        }

        public UniTask PlayCloseAsync(UIWindow window, CancellationToken cancellationToken)
        {
            CloseCallCount++;
            if (CloseThrowMessage != null)
            {
                throw new InvalidOperationException(CloseThrowMessage);
            }

            if (CancelClose)
            {
                return UniTask.FromCanceled(new CancellationToken(canceled: true));
            }

            if (CloseGate != null)
            {
                // Deliberately not cancellation-aware: the test owns release timing.
                return CloseGate.Task;
            }

            return UniTask.CompletedTask;
        }
    }

    internal sealed class ControlledTransitionCoordinator : IUITransitionCoordinator
    {
        public string ThrowMessage;
        public bool Cancel;
        public UniTaskCompletionSource Gate;

        public int CallCount { get; private set; }
        public UIWindow Leaving { get; private set; }
        public UIWindow Entering { get; private set; }
        public NavigationDirection Direction { get; private set; }

        public UniTask TransitionAsync(
            UIWindow leaving,
            UIWindow entering,
            NavigationDirection direction,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            Leaving = leaving;
            Entering = entering;
            Direction = direction;

            if (ThrowMessage != null)
            {
                throw new InvalidOperationException(ThrowMessage);
            }

            if (Cancel)
            {
                return UniTask.FromCanceled(new CancellationToken(canceled: true));
            }

            if (Gate != null)
            {
                return Gate.Task;
            }

            return UniTask.CompletedTask;
        }
    }

    internal sealed class RecordingPresenter : IUIPresenter
    {
        public int DisposeCount { get; private set; }
        public UIWindow View { get; private set; }
        public IUIService Service { get; private set; }

        public void SetView(UIWindow view)
        {
            View = view;
        }

        public void SetUIService(IUIService uiService)
        {
            Service = uiService;
        }

        public void OnViewOpening()
        {
        }

        public void OnViewOpened()
        {
        }

        public void OnViewClosing()
        {
        }

        public void OnViewClosed()
        {
        }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    internal sealed class LifecycleHarness : IDisposable
    {
        private readonly List<UIService> _services = new List<UIService>(4);
        private readonly UIRuntimeTestFixture _fixture;

        public LifecycleHarness()
        {
            _fixture = new UIRuntimeTestFixture("Main");
        }

        public UIRuntimeTestFixture Fixture { get { return _fixture; } }
        public UIRoot Root { get { return _fixture.Root; } }
        public UILayer Layer { get { return _fixture.Layer; } }

        public UINavigationService CreateNavigation(int initialCapacity)
        {
            return new UINavigationService(initialCapacity);
        }

        public TrackingAssetProvider CreateProvider()
        {
            return new TrackingAssetProvider();
        }

        public UIService CreateService(
            TrackingAssetProvider provider,
            UIServiceOptions options,
            IReadOnlyList<IUIWindowBinder> binders)
        {
            var service = new UIService(_fixture.Root, provider, options, binders);
            _services.Add(service);
            return service;
        }

        public UIWindowConfiguration CreateDirect(string windowId, int priority, bool sceneBound)
        {
            return _fixture.CreateDirectConfiguration(windowId, priority, sceneBound);
        }

        public UIWindowConfiguration CreateProviderConfiguration(string windowId, int source, int priority)
        {
            UIWindowConfiguration configuration =
                _fixture.CreateAddressConfiguration(windowId, "UI/" + windowId, priority);
            if (source == MatrixDimensions.SourcePathLocation)
            {
                TestReflection.SetField(
                    configuration,
                    "source",
                    UIWindowConfiguration.PrefabSource.PathLocation);
                TestReflection.SetField(configuration, "prefabLocation", "UI/" + windowId);
            }

            return configuration;
        }

        public GameObject CreatePrefab(string windowId)
        {
            return _fixture.CreateWindowPrefab(windowId);
        }

        public static void ApplyCanvasPolicy(UIWindowConfiguration configuration, int canvas)
        {
            TestReflection.SetField(
                configuration,
                "subCanvasPolicy",
                canvas == MatrixDimensions.CanvasIsolated
                    ? UIWindowConfiguration.SubCanvasPolicy.IsolatedCanvas
                    : UIWindowConfiguration.SubCanvasPolicy.InheritLayerCanvas);
        }

        public static void ApplyCullWhenHidden(UIWindowConfiguration configuration, int cull)
        {
            TestReflection.SetField(configuration, "cullWhenHidden", cull == MatrixDimensions.CullEnabled);
        }

        public static UIServiceOptions CreateOptions(int capacityProfile, IUINavigationService navigation)
        {
            var options = new UIServiceOptions();
            options.NavigationService = navigation;
            if (capacityProfile == MatrixDimensions.CapacityBoundarySingleSlot)
            {
                options.InitialWindowCapacity = 1;
                options.MaxActiveWindows = 1;
                options.MaxInstantiatesPerFrame = 1;
            }
            else
            {
                options.InitialWindowCapacity = 8;
                options.MaxActiveWindows = 8;
                options.MaxInstantiatesPerFrame = 2;
            }

            return options;
        }

        public static int CountAttachedWindowObjects(UILayer layer)
        {
            Transform parent = layer.transform;
            int count = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).GetComponent<UIWindow>() != null)
                {
                    count++;
                }
            }

            return count;
        }

        public void Dispose()
        {
            for (int i = _services.Count - 1; i >= 0; i--)
            {
                UIService service = _services[i];
                if (service == null || service.IsDisposed)
                {
                    continue;
                }

                try
                {
                    service.Dispose();
                }
                catch (Exception exception)
                {
                    // Teardown must never mask the assertion that already failed. Keep the
                    // detail in the log instead of replacing the original exception.
                    TestContext.Progress.WriteLine(
                        "LIFECYCLE-TEARDOWN: UIService.Dispose threw " + exception.GetType().Name +
                        ": " + exception.Message);
                }
            }

            _services.Clear();
            _fixture.Dispose();
        }
    }

    internal static class LifecycleInvariants
    {
        private static readonly List<UINavigationEntry> HistoryScratch =
            new List<UINavigationEntry>(64);

        private static readonly List<UIWindow> ActiveWindowScratch =
            new List<UIWindow>(64);

        public static void AssertSettled(
            UIService service,
            UILayer layer,
            IUINavigationService navigation,
            TrackingAssetProvider provider,
            int expectedActive,
            string context)
        {
            Assert.That(service.IsDisposed, Is.False, context + " | service must not be disposed");

            UIPerformanceStats stats = service.GetPerformanceStats();
            Assert.That(
                service.ActiveWindowCount,
                Is.EqualTo(expectedActive),
                context + " | (a) ActiveWindowCount");

            Assert.That(
                stats.SessionCount,
                Is.EqualTo(expectedActive),
                context + " | (b) session count must equal the active window count; stats=" + Describe(stats));

            Assert.That(
                stats.OpeningWindowCount,
                Is.EqualTo(0),
                context + " | no session may remain in the opening phase; stats=" + Describe(stats));

            Assert.That(
                stats.ClosingWindowCount,
                Is.EqualTo(0),
                context + " | no session may remain in the closing phase; stats=" + Describe(stats));

            Assert.That(
                layer.WindowCount,
                Is.EqualTo(expectedActive),
                context + " | (c) UILayer.WindowCount");

            Assert.That(
                LifecycleHarness.CountAttachedWindowObjects(layer),
                Is.EqualTo(expectedActive),
                context + " | (e) live window GameObjects under the layer");

            int copied = service.CopyActiveWindows(ActiveWindowScratch);
            Assert.That(
                copied,
                Is.EqualTo(expectedActive),
                context + " | CopyActiveWindows must report the expected active windows");

            if (navigation != null)
            {
                int nodes = navigation.CopyHistory(HistoryScratch);
                Assert.That(
                    nodes,
                    Is.EqualTo(expectedActive),
                    context + " | (f) navigation graph node count must equal the active window count");
            }

            if (provider != null)
            {
                AssertLeaseBounds(provider, expectedActive, context);
            }
        }

        public static void AssertLeaseBounds(
            TrackingAssetProvider provider,
            int activeWindows,
            string context)
        {
            if (provider == null)
            {
                return;
            }

            if (provider.DoubleDisposeCount != 0)
            {
                Assert.Fail(
                    context + " | (d) a provider lease was disposed more than once; doubleDispose=" +
                    provider.DoubleDisposeCount);
            }

            int configurationOutstanding = provider.ConfigurationOutstanding;
            if (configurationOutstanding < 0 || configurationOutstanding > activeWindows)
            {
                Assert.Fail(
                    context + " | (d) outstanding configuration leases=" + configurationOutstanding +
                    " is outside [0," + activeWindows + "] (acquired=" +
                    provider.ConfigurationAcquireCount + ", disposed=" +
                    provider.ConfigurationDisposeCount + ")");
            }

            int prefabOutstanding = provider.PrefabOutstanding;
            if (prefabOutstanding < 0 || prefabOutstanding > activeWindows)
            {
                Assert.Fail(
                    context + " | (d) outstanding prefab leases=" + prefabOutstanding +
                    " is outside [0," + activeWindows + "] (acquired=" +
                    provider.PrefabAcquireCount + ", disposed=" + provider.PrefabDisposeCount + ")");
            }
        }

        public static void AssertLeaseAccounting(TrackingAssetProvider provider, string context)
        {
            Assert.That(
                provider.DoubleDisposeCount,
                Is.EqualTo(0),
                context + " | (d) a provider lease was disposed more than once");

            Assert.That(
                provider.ConfigurationDisposeCount,
                Is.EqualTo(provider.ConfigurationAcquireCount),
                context + " | (d) configuration leases: acquired=" + provider.ConfigurationAcquireCount +
                " disposed=" + provider.ConfigurationDisposeCount);

            Assert.That(
                provider.PrefabDisposeCount,
                Is.EqualTo(provider.PrefabAcquireCount),
                context + " | (d) prefab leases: acquired=" + provider.PrefabAcquireCount +
                " disposed=" + provider.PrefabDisposeCount);
        }

        public static void CheckConsistent(
            UIService service,
            UILayer layer,
            IUINavigationService navigation,
            TrackingAssetProvider provider,
            string context)
        {
            int active = service.ActiveWindowCount;
            UIPerformanceStats stats = service.GetPerformanceStats();

            if (stats.SessionCount != active)
            {
                Fail(context + " | session count " + stats.SessionCount +
                     " does not match ActiveWindowCount " + active + " | " + Describe(stats));
            }

            if (stats.OpeningWindowCount != 0 || stats.ClosingWindowCount != 0)
            {
                Fail(context + " | a session stayed in a transitional phase | " + Describe(stats));
            }

            if (active > stats.MaxWindowCapacity)
            {
                Fail(context + " | ActiveWindowCount " + active + " exceeds MaxWindowCapacity " +
                     stats.MaxWindowCapacity);
            }

            if (layer.WindowCount != active)
            {
                Fail(context + " | layer.WindowCount " + layer.WindowCount +
                     " does not match ActiveWindowCount " + active);
            }

            int physical = LifecycleHarness.CountAttachedWindowObjects(layer);
            if (physical != active)
            {
                Fail(context + " | " + physical +
                     " window GameObjects are parented under the layer but ActiveWindowCount is " + active);
            }

            int copied = service.CopyActiveWindows(ActiveWindowScratch);
            if (copied != active)
            {
                Fail(context + " | CopyActiveWindows reported " + copied +
                     " windows but ActiveWindowCount is " + active);
            }

            for (int i = 0; i < ActiveWindowScratch.Count; i++)
            {
                UIWindow window = ActiveWindowScratch[i];
                if (window == null)
                {
                    Fail(context + " | CopyActiveWindows returned a null entry at index " + i);
                }

                UIWindow byService;
                if (!service.TryGetWindow(window.WindowId, out byService) ||
                    !ReferenceEquals(byService, window))
                {
                    Fail(context + " | TryGetWindow(" + window.WindowId +
                         ") does not return the window reported by CopyActiveWindows");
                }

                UIWindow byLayer;
                if (!layer.TryGetWindow(window.WindowId, out byLayer) ||
                    !ReferenceEquals(byLayer, window))
                {
                    Fail(context + " | UILayer.TryGetWindow(" + window.WindowId +
                         ") disagrees with UIService for the same window");
                }

                if (window.State != UIWindowState.Open)
                {
                    Fail(context + " | active window '" + window.WindowId + "' is in state " +
                         window.State + " instead of Open");
                }
            }

            AssertLeaseBounds(provider, active, context);

            if (navigation != null)
            {
                int nodes = navigation.CopyHistory(HistoryScratch);
                if (nodes != active)
                {
                    var detail = new System.Text.StringBuilder(128);
                    detail.Append(context).Append(" | navigation nodes ").Append(nodes)
                        .Append(" do not match ActiveWindowCount ").Append(active)
                        .Append(" | nav=[");
                    for (int i = 0; i < HistoryScratch.Count; i++)
                    {
                        if (i > 0) { detail.Append(','); }
                        detail.Append(HistoryScratch[i].WindowId);
                    }

                    detail.Append("] active=[");
                    for (int i = 0; i < ActiveWindowScratch.Count; i++)
                    {
                        if (i > 0) { detail.Append(','); }
                        UIWindow activeWindow = ActiveWindowScratch[i];
                        detail.Append(activeWindow == null ? "<fake-null>" : activeWindow.WindowId);
                    }

                    detail.Append(']');
                    Fail(detail.ToString());
                }
            }
        }

        public static void CheckSettled(
            UIService service,
            UILayer layer,
            IUINavigationService navigation,
            TrackingAssetProvider provider,
            int expectedActive,
            string context)
        {
            UIPerformanceStats stats = service.GetPerformanceStats();

            if (service.ActiveWindowCount != expectedActive)
            {
                Fail(context + " | (a) ActiveWindowCount=" + service.ActiveWindowCount +
                     " expected " + expectedActive);
            }

            if (stats.SessionCount != expectedActive)
            {
                Fail(context + " | (b) SessionCount=" + stats.SessionCount +
                     " expected " + expectedActive + " | " + Describe(stats));
            }

            if (stats.OpeningWindowCount != 0 || stats.ClosingWindowCount != 0)
            {
                Fail(context + " | a session stayed in a transitional phase | " + Describe(stats));
            }

            if (layer.WindowCount != expectedActive)
            {
                Fail(context + " | (c) layer.WindowCount=" + layer.WindowCount +
                     " expected " + expectedActive);
            }

            if (LifecycleHarness.CountAttachedWindowObjects(layer) != expectedActive)
            {
                Fail(context + " | (e) live window GameObjects under the layer do not match " +
                     expectedActive);
            }

            AssertLeaseBounds(provider, expectedActive, context);

            if (navigation != null)
            {
                int nodes = navigation.CopyHistory(HistoryScratch);
                if (nodes != expectedActive)
                {
                    Fail(context + " | (f) navigation nodes=" + nodes + " expected " + expectedActive);
                }
            }
        }

        public static bool LeaseBalance(TrackingAssetProvider provider)
        {
            return provider.DoubleDisposeCount == 0 &&
                   provider.ConfigurationDisposeCount == provider.ConfigurationAcquireCount &&
                   provider.PrefabDisposeCount == provider.PrefabAcquireCount;
        }

        public static UIWindow AssertWindowSurface(
            UIService service,
            UILayer layer,
            string windowId,
            string context)
        {
            UIWindow fromService;
            bool serviceFound = service.TryGetWindow(windowId, out fromService);
            UIWindow fromLayer;
            bool layerFound = layer.TryGetWindow(windowId, out fromLayer);

            Assert.That(
                serviceFound,
                Is.EqualTo(layerFound),
                context + " | (c) UIService.TryGetWindow and UILayer.TryGetWindow disagree for '" +
                windowId + "'");

            if (serviceFound)
            {
                Assert.That(
                    ReferenceEquals(fromService, fromLayer),
                    Is.True,
                    context + " | (c) both lookup paths must return the same window instance for '" +
                    windowId + "'");
            }

            return fromService;
        }

        public static string Describe(UIPerformanceStats stats)
        {
            return "sessions=" + stats.SessionCount +
                   ",opening=" + stats.OpeningWindowCount +
                   ",open=" + stats.OpenWindowCount +
                   ",closing=" + stats.ClosingWindowCount +
                   ",sceneBound=" + stats.SceneBoundWindowCount +
                   ",binders=" + stats.BinderCount +
                   ",isolated=" + stats.IsolatedWindowCanvasCount +
                   ",layers=" + stats.LayerCount +
                   ",maxWindows=" + stats.MaxWindowCapacity;
        }

        private static void Fail(string message)
        {
            Assert.Fail(message);
        }
    }
}

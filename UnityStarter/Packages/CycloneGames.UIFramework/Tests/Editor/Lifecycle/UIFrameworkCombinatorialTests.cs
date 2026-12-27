using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.UIFramework.Tests.Editor.Lifecycle
{
    [Category("UIFramework.Lifecycle")]
    public sealed class UIFrameworkCombinatorialTests
    {
        private const int CaseTimeoutMilliseconds = 120000;
        private const int SweepTimeoutMilliseconds = 600000;

        [Test]
        public void PairwiseGenerator_CoversEveryTwoDimensionalCombination()
        {
            List<MatrixCase> cases = PairwiseCases.GetCases();

            string missing;
            bool complete = PairwiseCases.VerifyCoverage(cases, out missing);

            Assert.That(
                complete,
                Is.True,
                "Pairwise coverage is incomplete; the first missing combination is " + missing +
                ". Every two-dimensional value pair must appear at least once (" +
                PairwiseCases.PairCount() + " required pairs).");
        }

        [Test]
        public void PairwiseGenerator_MeetsMinimumCaseCount()
        {
            List<MatrixCase> cases = PairwiseCases.GetCases();

            Assert.That(
                cases.Count,
                Is.GreaterThanOrEqualTo(PairwiseCases.MinimumRequiredCases),
                "The lifecycle matrix must contain at least " + PairwiseCases.MinimumRequiredCases +
                " tuples; generated " + cases.Count + ".");
        }

        [Test]
        public void PairwiseGenerator_IsDeterministic()
        {
            List<MatrixCase> first = PairwiseCases.Rebuild();
            List<MatrixCase> second = PairwiseCases.Rebuild();

            Assert.That(
                second.Count,
                Is.EqualTo(first.Count),
                "Two generator runs produced a different case count; the generator is not deterministic.");

            for (int i = 0; i < first.Count; i++)
            {
                Assert.That(
                    second[i].Describe(),
                    Is.EqualTo(first[i].Describe()),
                    "Generator output differs at index " + i +
                    "; the fixed seed must reproduce the same tuple order.");
            }
        }

        [TestCaseSource(nameof(MatrixCaseSource))]
        [Timeout(CaseTimeoutMilliseconds)]
        public async Task MatrixCase_HoldsInvariantsForEveryDimensionCombination(
            int source,
            int binders,
            int transition,
            int options,
            int navigation,
            int canvas,
            int cull,
            int capacity)
        {
            var tuple = new MatrixCase(
                source, binders, transition, options, navigation, canvas, cull, capacity);

            await ExecuteCaseAsync(tuple);
        }

        [Test]
        [Timeout(SweepTimeoutMilliseconds)]
        public async Task Matrix_AllPairwiseCases_InOnePass()
        {
            List<MatrixCase> cases = PairwiseCases.GetCases();
            List<string> failures = new List<string>(8);

            for (int i = 0; i < cases.Count; i++)
            {
                MatrixCase tuple = cases[i];
                try
                {
                    await ExecuteCaseAsync(tuple);
                }
                catch (Exception exception)
                {
                    if (failures.Count < 12)
                    {
                        failures.Add(
                            "case[" + i + "] " + tuple.Describe() + " -> " +
                            exception.GetType().Name + ": " + exception.Message);
                    }
                    else
                    {
                        failures.Add("case[" + i + "] " + tuple.Describe() + " -> (further failures suppressed)");
                    }
                }
            }

            if (failures.Count > 0)
            {
                Assert.Fail(
                    failures.Count + " of " + cases.Count + " matrix cases violated the lifecycle invariants:\n" +
                    string.Join("\n", failures.ToArray()));
            }
        }

        private static IEnumerable<TestCaseData> MatrixCaseSource()
        {
            List<MatrixCase> cases = PairwiseCases.GetCases();
            List<TestCaseData> data = new List<TestCaseData>(cases.Count);
            for (int i = 0; i < cases.Count; i++)
            {
                MatrixCase tuple = cases[i];
                var testCase = new TestCaseData(
                    tuple.Source,
                    tuple.Binders,
                    tuple.Transition,
                    tuple.Options,
                    tuple.Navigation,
                    tuple.Canvas,
                    tuple.Cull,
                    tuple.Capacity);
                testCase.SetName("Matrix_" + i.ToString("D2") + "_" + ShortTag(tuple));
                testCase.SetDescription(tuple.Describe());
                data.Add(testCase);
            }

            return data;
        }

        private static string ShortTag(MatrixCase tuple)
        {
            string source = "src?";
            switch (tuple.Source)
            {
                case MatrixDimensions.SourcePrefabReference: source = "prefabRef"; break;
                case MatrixDimensions.SourceAssetReference: source = "assetRef"; break;
                case MatrixDimensions.SourcePathLocation: source = "pathLoc"; break;
            }

            string binders = "bind?";
            switch (tuple.Binders)
            {
                case MatrixDimensions.BindersNone: binders = "noBinder"; break;
                case MatrixDimensions.BindersSingle: binders = "oneBinder"; break;
                case MatrixDimensions.BindersThreeWithFailingSecond: binders = "threeBindersFail2"; break;
            }

            string transition = "trans?";
            switch (tuple.Transition)
            {
                case MatrixDimensions.TransitionNone: transition = "noTrans"; break;
                case MatrixDimensions.TransitionSyncSuccess: transition = "syncTrans"; break;
                case MatrixDimensions.TransitionThrowOnOpen: transition = "throwTrans"; break;
                case MatrixDimensions.TransitionCancelOnOpen: transition = "cancelTrans"; break;
            }

            string options = "opt?";
            switch (tuple.Options)
            {
                case MatrixDimensions.OptionsPlain: options = "plain"; break;
                case MatrixDimensions.OptionsContext: options = "ctx"; break;
                case MatrixDimensions.OptionsOpenerWithContext: options = "opener"; break;
                case MatrixDimensions.OptionsOpenerSuppressed: options = "suppressed"; break;
                case MatrixDimensions.OptionsSceneBoundOverrideTrue: options = "sboTrue"; break;
                case MatrixDimensions.OptionsSceneBoundOverrideFalse: options = "sboFalse"; break;
            }

            string navigation = tuple.Navigation == MatrixDimensions.NavigationEnabled ? "navOn" : "navOff";
            string canvas = tuple.Canvas == MatrixDimensions.CanvasIsolated ? "isolated" : "inherit";
            string cull = tuple.Cull == MatrixDimensions.CullEnabled ? "cull" : "noCull";
            string capacity = tuple.Capacity == MatrixDimensions.CapacityBoundarySingleSlot ? "cap1" : "cap8";

            return source + "_" + binders + "_" + transition + "_" + options + "_" +
                   navigation + "_" + canvas + "_" + cull + "_" + capacity;
        }

        private static async Task ExecuteCaseAsync(MatrixCase tuple)
        {
            string context = tuple.Describe();
            using (var harness = new LifecycleHarness())
            {
                UILayer layer = harness.Layer;
                Assert.That(
                    layer.WindowCount,
                    Is.EqualTo(0),
                    context + " | the lifecycle layer must start empty");

                UINavigationService navigation = null;
                if (tuple.Navigation == MatrixDimensions.NavigationEnabled)
                {
                    navigation = harness.CreateNavigation(8);
                }

                TrackingAssetProvider provider = harness.CreateProvider();

                UIWindowConfiguration configuration;
                if (tuple.Source == MatrixDimensions.SourcePrefabReference)
                {
                    configuration = harness.CreateDirect(MatrixDimensions.TargetWindowId, 10, false);
                }
                else
                {
                    configuration = harness.CreateProviderConfiguration(
                        MatrixDimensions.TargetWindowId, tuple.Source, 10);
                }

                LifecycleHarness.ApplyCanvasPolicy(configuration, tuple.Canvas);
                LifecycleHarness.ApplyCullWhenHidden(configuration, tuple.Cull);
                provider.Map(
                    MatrixDimensions.TargetWindowId,
                    configuration,
                    harness.CreatePrefab(MatrixDimensions.TargetWindowId));

                // The opener is always a direct PrefabReference window so binder faults can be
                // scoped to the target id and cannot poison the pre-opened opener.
                UIWindowConfiguration openerConfiguration =
                    harness.CreateDirect(MatrixDimensions.OpenerWindowId, 5, false);
                provider.Map(
                    MatrixDimensions.OpenerWindowId,
                    openerConfiguration,
                    harness.CreatePrefab(MatrixDimensions.OpenerWindowId));

                List<TrackingBinder> binders = BuildBinders(tuple.Binders);
                UIServiceOptions options = LifecycleHarness.CreateOptions(tuple.Capacity, navigation);
                UIService service = harness.CreateService(provider, options, binders);

                int expectedActive = 0;
                if (tuple.RequiresPreOpenedOpener())
                {
                    UIOpenOptions openerOptions =
                        new UIOpenOptions(null, null, null, default, null, true);
                    await service.OpenAsync(openerConfiguration, openerOptions);
                    expectedActive = 1;
                    LifecycleInvariants.AssertSettled(
                        service, layer, navigation, provider, 1, context + " | opener pre-open");
                }

                // Lease accounting restarts here so the assertions describe this case only.
                provider.ResetCounters();

                ControlledTransitionDriver driver = BuildDriver(tuple.Transition);
                object payload = new object();
                UIOpenOptions openOptions = OpenOptionsFactory.Create(tuple.Options, payload, driver);

                bool taskProduced = false;
                UniTask<UIWindow> openTask = default(UniTask<UIWindow>);
                Exception synchronousError = null;
                try
                {
                    openTask = tuple.Source == MatrixDimensions.SourcePrefabReference
                        ? service.OpenAsync(configuration, openOptions)
                        : service.OpenAsync(MatrixDimensions.TargetWindowId, openOptions);
                    taskProduced = true;
                }
                catch (Exception exception)
                {
                    synchronousError = exception;
                }

                UIWindow opened = null;
                Exception awaitedError = null;
                if (taskProduced)
                {
                    try
                    {
                        opened = await openTask;
                    }
                    catch (Exception exception)
                    {
                        awaitedError = exception;
                    }
                }

                Exception observed = synchronousError != null ? synchronousError : awaitedError;
                ExpectedOpenOutcome expected = OpenOutcomePredictor.Predict(tuple);
                AssertOutcome(tuple, expected, observed, opened, service, context);

                if (expected == ExpectedOpenOutcome.Success)
                {
                    expectedActive++;
                }

                LifecycleInvariants.AssertSettled(
                    service,
                    layer,
                    navigation,
                    provider,
                    expectedActive,
                    context + " | after the target open attempt (" + expected + ")");

                // Asset acquisition accounting. A capacity rejection happens before any asset
                // work, so provider counters must stay untouched in that path.
                if (expected == ExpectedOpenOutcome.CapacityRejected ||
                    tuple.Source == MatrixDimensions.SourcePrefabReference)
                {
                    Assert.That(
                        provider.ConfigurationAcquireCount,
                        Is.EqualTo(0),
                        context + " | no configuration may be acquired for a direct or capacity-rejected open");
                    Assert.That(
                        provider.PrefabAcquireCount,
                        Is.EqualTo(0),
                        context + " | no prefab may be acquired for a direct or capacity-rejected open");
                }
                else
                {
                    Assert.That(
                        provider.ConfigurationAcquireCount,
                        Is.EqualTo(1),
                        context + " | a provider-sourced open must acquire exactly one configuration lease");
                    Assert.That(
                        provider.PrefabAcquireCount,
                        Is.EqualTo(1),
                        context + " | a provider-sourced open must acquire exactly one prefab lease");
                }

                if (expected == ExpectedOpenOutcome.Success)
                {
                    AssertSuccessSurface(tuple, service, layer, opened, driver, context);

                    bool closed = await service.CloseAsync(
                        MatrixDimensions.TargetWindowId,
                        ChildClosePolicy.Reparent);
                    Assert.That(
                        closed,
                        Is.True,
                        context + " | closing the committed target must report true");
                    expectedActive--;

                    if (binders.Count > 0)
                    {
                        Assert.That(
                            binders[0].FinishedCloseStateValue,
                            Is.EqualTo((int)UIWindowState.Closed),
                            context + " | (g) bindings must observe the window as Closed when " +
                            "OnFinishedClose is dispatched");
                    }

                    LifecycleInvariants.AssertSettled(
                        service,
                        layer,
                        navigation,
                        provider,
                        expectedActive,
                        context + " | after closing the target");
                }

                if (expectedActive > 0)
                {
                    bool openerClosed = await service.CloseAsync(
                        MatrixDimensions.OpenerWindowId,
                        ChildClosePolicy.Reparent);
                    Assert.That(
                        openerClosed,
                        Is.True,
                        context + " | closing the opener must report true");
                    expectedActive = 0;
                    LifecycleInvariants.AssertSettled(
                        service,
                        layer,
                        navigation,
                        provider,
                        0,
                        context + " | after closing the opener");
                }

                service.Dispose();

                Assert.That(
                    service.IsDisposed,
                    Is.True,
                    context + " | Dispose must publish IsDisposed");
                Assert.That(
                    layer.WindowCount,
                    Is.EqualTo(0),
                    context + " | Dispose must detach every window from the layer");
                Assert.That(
                    LifecycleHarness.CountAttachedWindowObjects(layer),
                    Is.EqualTo(0),
                    context + " | (e) every window GameObject must be destroyed after Dispose");

                for (int i = 0; i < binders.Count; i++)
                {
                    Assert.That(
                        binders[i].DisposeCount + binders[i].BindFaultCount,
                        Is.EqualTo(binders[i].BindCount),
                        context + " | every created binding must be disposed exactly once for binder '" +
                        binders[i].Name + "' (bound=" + binders[i].BindCount +
                        " disposed=" + binders[i].DisposeCount +
                        " bindFaults=" + binders[i].BindFaultCount + ")");
                }

                LifecycleInvariants.AssertLeaseAccounting(provider, context + " | final lease accounting");

                if (navigation != null)
                {
                    var history = new List<UINavigationEntry>(8);
                    Assert.That(
                        navigation.CopyHistory(history),
                        Is.EqualTo(0),
                        context + " | (f) the navigation graph must be empty after every window closed");
                }
            }
        }

        private static void AssertOutcome(
            MatrixCase tuple,
            ExpectedOpenOutcome expected,
            Exception observed,
            UIWindow opened,
            UIService service,
            string context)
        {
            switch (expected)
            {
                case ExpectedOpenOutcome.Success:
                    Assert.That(
                        observed,
                        Is.Null,
                        context + " | expected a successful open but observed " + DescribeError(observed));
                    Assert.That(
                        opened,
                        Is.Not.Null,
                        context + " | a successful open must yield a window instance");
                    Assert.That(
                        opened.State,
                        Is.EqualTo(UIWindowState.Open),
                        context + " | (g) a committed window must be in the Open state");
                    break;

                case ExpectedOpenOutcome.CapacityRejected:
                    Assert.That(
                        observed,
                        Is.Not.Null,
                        context + " | opening above MaxActiveWindows must fail");
                    Assert.That(
                        observed,
                        Is.InstanceOf<InvalidOperationException>(),
                        context + " | a capacity overflow must throw InvalidOperationException, observed " +
                        DescribeError(observed));
                    Assert.That(
                        observed.Message.Contains("capacity"),
                        Is.True,
                        context + " | the capacity rejection must name the capacity limit, message='" +
                        observed.Message + "'");
                    Assert.That(
                        service.GetPerformanceStats().MaxWindowCapacity,
                        Is.EqualTo(1),
                        context + " | the boundary profile must configure MaxActiveWindows=1");
                    break;

                case ExpectedOpenOutcome.BinderRejected:
                    Assert.That(
                        observed,
                        Is.Not.Null,
                        context + " | a throwing binder must fail the open");
                    Assert.That(
                        observed,
                        Is.InstanceOf<InvalidOperationException>(),
                        context + " | a binder failure must surface as InvalidOperationException, observed " +
                        DescribeError(observed));
                    Assert.That(
                        observed.Message.Contains("bind failed"),
                        Is.True,
                        context + " | the binder failure must be propagated, message='" +
                        observed.Message + "'");
                    break;

                case ExpectedOpenOutcome.TransitionThrew:
                    Assert.That(
                        observed,
                        Is.Not.Null,
                        context + " | a throwing open transition must fail the open");
                    Assert.That(
                        observed,
                        Is.InstanceOf<InvalidOperationException>(),
                        context + " | a transition fault must surface as InvalidOperationException, observed " +
                        DescribeError(observed));
                    Assert.That(
                        observed.Message.Contains("transition"),
                        Is.True,
                        context + " | the transition fault must be propagated, message='" +
                        observed.Message + "'");
                    break;

                case ExpectedOpenOutcome.TransitionCanceled:
                    Assert.That(
                        observed,
                        Is.Not.Null,
                        context + " | a canceled open transition must fail the open");
                    Assert.That(
                        observed,
                        Is.InstanceOf<OperationCanceledException>(),
                        context + " | a canceled transition must surface as OperationCanceledException, observed " +
                        DescribeError(observed));
                    break;
            }
        }

        private static void AssertSuccessSurface(
            MatrixCase tuple,
            UIService service,
            UILayer layer,
            UIWindow opened,
            ControlledTransitionDriver driver,
            string context)
        {
            Assert.That(
                opened.WindowId,
                Is.EqualTo(MatrixDimensions.TargetWindowId),
                context + " | the committed window must carry the requested id");

            UIWindow fromService = LifecycleInvariants.AssertWindowSurface(
                service, layer, MatrixDimensions.TargetWindowId, context);
            Assert.That(
                ReferenceEquals(fromService, opened),
                Is.True,
                context + " | (c) the lookup surface must return the committed instance");

            bool isolated = tuple.Canvas == MatrixDimensions.CanvasIsolated;
            Assert.That(
                opened.GetComponent<Canvas>() != null,
                Is.EqualTo(isolated),
                context + " | D6 " + MatrixDimensions.CanvasName(tuple.Canvas) +
                " must add a Canvas only for the isolated policy");
            Assert.That(
                service.GetPerformanceStats().IsolatedWindowCanvasCount,
                Is.EqualTo(isolated ? 1 : 0),
                context + " | D6 isolated canvas accounting");

            bool sceneBound = tuple.Options == MatrixDimensions.OptionsSceneBoundOverrideTrue;
            Assert.That(
                opened.IsSceneBound,
                Is.EqualTo(sceneBound),
                context + " | D4 SceneBoundOverride must decide the scene-bound flag");
#if UNITY_6000_6_OR_NEWER
            int activeSceneHandle = unchecked((int)SceneManager.GetActiveScene().handle.GetRawData());
#else
            int activeSceneHandle = SceneManager.GetActiveScene().handle;
#endif
            Assert.That(
                opened.BoundSceneHandle,
                Is.EqualTo(sceneBound ? activeSceneHandle : -1),
                context + " | D4 scene-bound windows must capture the requesting scene handle");
            Assert.That(
                service.GetPerformanceStats().SceneBoundWindowCount,
                Is.EqualTo(sceneBound ? 1 : 0),
                context + " | D4 scene-bound accounting");

            bool transitionSuppressed = tuple.Options == MatrixDimensions.OptionsOpenerSuppressed;
            if (driver != null)
            {
                Assert.That(
                    driver.OpenCallCount,
                    Is.EqualTo(transitionSuppressed ? 0 : 1),
                    context + " | D3/D4 the open transition driver must run exactly once unless " +
                    "SuppressWindowTransition is set");
            }

            bool cull = tuple.Cull == MatrixDimensions.CullEnabled;
            opened.SetVisible(false);
            Assert.That(
                opened.gameObject.activeSelf,
                Is.EqualTo(!cull),
                context + " | D7 CullWhenHidden=false must keep the GameObject active while hidden");
            opened.SetVisible(true);
            Assert.That(
                opened.gameObject.activeSelf,
                Is.True,
                context + " | D7 showing the window again must reactivate the GameObject");
        }

        private static List<TrackingBinder> BuildBinders(int shape)
        {
            var binders = new List<TrackingBinder>(3);
            if (shape == MatrixDimensions.BindersNone)
            {
                return binders;
            }

            binders.Add(new TrackingBinder("TrackingBinderB0"));
            if (shape == MatrixDimensions.BindersSingle)
            {
                return binders;
            }

            var failing = new TrackingBinder("TrackingBinderB1");
            failing.ThrowOnBind = true;
            failing.ThrowForWindowId = MatrixDimensions.TargetWindowId;
            binders.Add(failing);
            binders.Add(new TrackingBinder("TrackingBinderB2"));
            return binders;
        }

        private static ControlledTransitionDriver BuildDriver(int transition)
        {
            switch (transition)
            {
                case MatrixDimensions.TransitionSyncSuccess:
                    return new ControlledTransitionDriver();
                case MatrixDimensions.TransitionThrowOnOpen:
                    var throwing = new ControlledTransitionDriver();
                    throwing.OpenThrowMessage = "Lifecycle open transition failure.";
                    return throwing;
                case MatrixDimensions.TransitionCancelOnOpen:
                    var canceling = new ControlledTransitionDriver();
                    canceling.CancelOpen = true;
                    return canceling;
                default:
                    return null;
            }
        }

        private static string DescribeError(Exception exception)
        {
            return exception == null
                ? "<no exception>"
                : exception.GetType().Name + ": " + exception.Message;
        }
    }

    [Category("UIFramework.Lifecycle")]
    public sealed class UIFrameworkSemanticBoundaryTests
    {
        private const string ClosedWindowId = "SemanticWindow";

        [Test]
        public async Task DuplicateOpen_IdenticalConfigurationAndOptions_SharesOneInstance()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);

                UIWindow first = await service.OpenAsync(configuration);
                UIWindow second = await service.OpenAsync(configuration);

                Assert.That(
                    ReferenceEquals(first, second),
                    Is.True,
                    "A duplicate open with identical configuration and identical options must join " +
                    "the committed session instead of instantiating a second window.");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(1), "only one window may be active");
                Assert.That(
                    LifecycleHarness.CountAttachedWindowObjects(harness.Layer),
                    Is.EqualTo(1),
                    "exactly one window GameObject may exist under the layer");

                await service.CloseAsync(ClosedWindowId);
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, null, provider, 0, "duplicate open cleanup");
            }
        }

        [Test]
        public async Task DuplicateOpen_DifferentConfigurationInstance_Throws()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration firstConfiguration = harness.CreateDirect(ClosedWindowId, 0, false);
                UIWindowConfiguration secondConfiguration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);

                await service.OpenAsync(firstConfiguration);

                InvalidOperationException observed = Assert.Throws<InvalidOperationException>(
                    () => service.OpenAsync(secondConfiguration),
                    "A duplicate open from a different configuration instance must reject " +
                    "synchronously on the caller stack with InvalidOperationException.");
                Assert.That(
                    observed.Message.Contains("different configuration"),
                    Is.True,
                    "the rejection must name the configuration mismatch, message='" + observed.Message + "'");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(1), "the first session must survive");

                Assert.That(
                    await service.CloseAsync(ClosedWindowId),
                    Is.True,
                    "the surviving session must still close");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(0), "the closed session must release its slot");
            }
        }

        [Test]
        public async Task DuplicateOpen_DifferentContextReference_Throws()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);

                await service.OpenAsync(configuration, new UIOpenOptions(context: new object()));

                InvalidOperationException observed = Assert.Throws<InvalidOperationException>(
                    () => service.OpenAsync(configuration, new UIOpenOptions(context: new object())),
                    "A duplicate open whose Context reference differs must reject " +
                    "synchronously on the caller stack with InvalidOperationException.");
                Assert.That(
                    observed.Message.Contains("different options"),
                    Is.True,
                    "the rejection must name the option mismatch, message='" + observed.Message + "'");

                await service.CloseAsync(ClosedWindowId);
            }
        }

        [Test]
        public async Task Capacity_BoundaryProfile_RejectsThenAcceptsAfterClose()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration first = harness.CreateDirect("CapacityFirst", 0, false);
                UIWindowConfiguration second = harness.CreateDirect("CapacitySecond", 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityBoundarySingleSlot, null), null);

                await service.OpenAsync(first);

                Assert.Throws<InvalidOperationException>(
                    () => service.OpenAsync(second),
                    "opening past MaxActiveWindows=1 must reject synchronously " +
                    "on the caller stack with InvalidOperationException.");
                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(1),
                    "a rejected open must not increase the active window count");

                await service.CloseAsync("CapacityFirst");
                UIWindow reopened = await service.OpenAsync(second);
                Assert.That(
                    reopened.WindowId,
                    Is.EqualTo("CapacitySecond"),
                    "a closed session must release its capacity slot");

                await service.CloseAsync("CapacitySecond");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "capacity boundary");
            }
        }

        [Test]
        public async Task Close_UnknownWindowId_ReturnsFalse()
        {
            using (var harness = new LifecycleHarness())
            {
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);

                Assert.That(
                    await service.CloseAsync("NeverOpened"),
                    Is.False,
                    "closing an unknown window id must report false");
                Assert.That(
                    await service.CloseAsync(null),
                    Is.False,
                    "closing a null window id must report false");
                Assert.That(
                    await service.CloseAsync(string.Empty),
                    Is.False,
                    "closing an empty window id must report false");
            }
        }

        [Test]
        public async Task Close_DuringCloseInFlight_IsIdempotentAndCleansUpOnce()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                var driver = new ControlledTransitionDriver();
                driver.CloseGate = new UniTaskCompletionSource();
                UIServiceOptions options = LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null);
                options.DefaultTransitionDriver = driver;
                var binder = new TrackingBinder("CloseProbe");
                UIService service = harness.CreateService(provider, options, new[] { binder });

                await service.OpenAsync(configuration);

                UniTask<bool> firstClose = service.CloseAsync(ClosedWindowId);
                Assert.That(
                    firstClose.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "the gated close transition must keep the close in flight");

                UniTask<bool> secondClose = service.CloseAsync(ClosedWindowId);
                Assert.That(
                    secondClose.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "a close requested while another close is in flight must join it, not start a second cleanup");

                driver.CloseGate.TrySetResult();

                Assert.That(await firstClose, Is.True, "the first close must complete successfully");
                Assert.That(await secondClose, Is.True, "the joined close must complete successfully");
                Assert.That(
                    binder.DisposeCount,
                    Is.EqualTo(1),
                    "exactly one binding dispose is allowed; a double cleanup would dispose twice");
                Assert.That(driver.CloseCallCount, Is.EqualTo(1), "the close transition must run exactly once");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "idempotent close");
            }
        }

        [Test]
        public async Task Open_WhileCloseIsInFlight_Throws()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                var driver = new ControlledTransitionDriver();
                driver.CloseGate = new UniTaskCompletionSource();
                UIServiceOptions options = LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null);
                options.DefaultTransitionDriver = driver;
                UIService service = harness.CreateService(provider, options, null);

                await service.OpenAsync(configuration);
                UniTask<bool> close = service.CloseAsync(ClosedWindowId);

                InvalidOperationException observed = Assert.Throws<InvalidOperationException>(
                    () => service.OpenAsync(configuration),
                    "opening a window that is still closing must reject synchronously " +
                    "on the caller stack with InvalidOperationException.");
                Assert.That(
                    observed.Message.Contains("closing"),
                    Is.True,
                    "the rejection must name the closing state, message='" + observed.Message + "'");

                driver.CloseGate.TrySetResult();
                Assert.That(await close, Is.True, "the original close must still complete");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "open during close");
            }
        }

        [Test]
        public async Task Close_DuringOpenInFlight_WaitsForConvergenceWithoutDoubleCleanup()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    ClosedWindowId, MatrixDimensions.SourceAssetReference, 0);
                TrackingAssetProvider provider = harness.CreateProvider();
                provider.Map(ClosedWindowId, configuration, harness.CreatePrefab(ClosedWindowId));
                provider.GateConfigurationAcquisition = true;
                provider.IgnoreCancellation = true;
                provider.ConfigurationGate =
                    new UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>>();

                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);

                UniTask<UIWindow> open = service.OpenAsync(ClosedWindowId);
                Assert.That(
                    open.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "the gated provider must hold the open in flight");
                Assert.That(
                    service.GetPerformanceStats().OpeningWindowCount,
                    Is.EqualTo(1),
                    "the in-flight session must be reported as opening");

                UniTask<bool> close = service.CloseAsync(ClosedWindowId);
                Assert.That(
                    close.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "the close must wait for the in-flight open to converge");

                var lateLease = new TrackingLease<UIWindowConfiguration>(configuration, provider, true);
                provider.ConfigurationGate.TrySetResult(lateLease);

                Assert.That(await close, Is.True, "the close must complete once the open converges");

                Exception openError = null;
                try
                {
                    await open;
                }
                catch (Exception exception)
                {
                    openError = exception;
                }

                Assert.That(
                    openError,
                    Is.InstanceOf<OperationCanceledException>(),
                    "the superseded open must be canceled, observed " + DescribeError(openError));
                Assert.That(
                    lateLease.DisposeCount,
                    Is.EqualTo(1),
                    "the late provider lease must be released exactly once; a double cleanup would " +
                    "dispose it twice");
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, null, provider, 0, "close during open");
            }
        }

        [Test]
        public async Task Binder_ThrowOnBind_RollsBackOpenWithoutLeaking()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    ClosedWindowId, MatrixDimensions.SourceAssetReference, 0);
                TrackingAssetProvider provider = harness.CreateProvider();
                provider.Map(ClosedWindowId, configuration, harness.CreatePrefab(ClosedWindowId));
                var failing = new TrackingBinder("BindFailure");
                failing.ThrowOnBind = true;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { failing });

                Exception observed = null;
                try
                {
                    await service.OpenAsync(ClosedWindowId);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<InvalidOperationException>(),
                    "a throwing binder must fail the open, observed " + DescribeError(observed));
                Assert.That(observed.Message.Contains("bind failed"), Is.True, "the binder fault must propagate");
                Assert.That(failing.BindCount, Is.EqualTo(1), "the failing binder must be invoked once");
                Assert.That(failing.DisposeCount, Is.EqualTo(0), "no binding was created, so none can be disposed");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "binder bind failure");
                Assert.That(
                    provider.ConfigurationDisposeCount,
                    Is.EqualTo(1),
                    "the configuration lease acquired before the failure must be released");
            }
        }

        [Test]
        public async Task Binder_ThrowOnStartOpen_RollsBackOpenWithoutLeaking()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    ClosedWindowId, MatrixDimensions.SourceAssetReference, 0);
                TrackingAssetProvider provider = harness.CreateProvider();
                provider.Map(ClosedWindowId, configuration, harness.CreatePrefab(ClosedWindowId));
                var failing = new TrackingBinder("StartOpenFailure");
                failing.ThrowOnStage = (int)WindowStateCallbackType.OnStartOpen;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { failing });

                Exception observed = null;
                try
                {
                    await service.OpenAsync(ClosedWindowId);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<InvalidOperationException>(),
                    "an OnStartOpen failure must fail the open, observed " + DescribeError(observed));
                Assert.That(
                    failing.DisposeCount,
                    Is.EqualTo(1),
                    "the binding created before the OnStartOpen failure must be disposed exactly once");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "OnStartOpen failure");
            }
        }

        [Test]
        public async Task Binder_ThrowOnFinishedOpen_RollsBackCommittedOpen()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    ClosedWindowId, MatrixDimensions.SourceAssetReference, 0);
                TrackingAssetProvider provider = harness.CreateProvider();
                provider.Map(ClosedWindowId, configuration, harness.CreatePrefab(ClosedWindowId));
                var failing = new TrackingBinder("FinishedOpenFailure");
                failing.ThrowOnStage = (int)WindowStateCallbackType.OnFinishedOpen;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { failing });

                Exception observed = null;
                try
                {
                    await service.OpenAsync(ClosedWindowId);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<InvalidOperationException>(),
                    "an OnFinishedOpen failure must roll the committed open back, observed " +
                    DescribeError(observed));
                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(0),
                    "the window must not stay committed after an OnFinishedOpen failure");
                Assert.That(
                    failing.DisposeCount,
                    Is.EqualTo(1),
                    "the binding must be disposed exactly once during rollback");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "OnFinishedOpen failure");
            }
        }

        [Test]
        public async Task Binder_ThrowOnStartClose_CloseStillCompletesCleanupAndReportsFailure()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    ClosedWindowId, MatrixDimensions.SourceAssetReference, 0);
                TrackingAssetProvider provider = harness.CreateProvider();
                provider.Map(ClosedWindowId, configuration, harness.CreatePrefab(ClosedWindowId));
                var failing = new TrackingBinder("StartCloseFailure");
                failing.ThrowOnStage = (int)WindowStateCallbackType.OnStartClose;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { failing });

                await service.OpenAsync(ClosedWindowId);

                Exception observed = null;
                try
                {
                    await service.CloseAsync(ClosedWindowId);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<InvalidOperationException>(),
                    "a single close-stage binder failure is reported unwrapped, observed " +
                    DescribeError(observed));
                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(0),
                    "continueOnFailure=true requires the close to complete cleanup despite the fault");
                Assert.That(
                    provider.ConfigurationDisposeCount,
                    Is.EqualTo(1),
                    "cleanup must still release the configuration lease exactly once");
                Assert.That(
                    provider.PrefabDisposeCount,
                    Is.EqualTo(1),
                    "cleanup must still release the prefab lease exactly once");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "OnStartClose failure");
            }
        }

        [Test]
        public async Task Binder_ThrowOnBothCloseStages_ReportsAggregateException()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                var startFailure = new TrackingBinder("StartCloseFailure");
                startFailure.ThrowOnStage = (int)WindowStateCallbackType.OnStartClose;
                var finishedFailure = new TrackingBinder("FinishedCloseFailure");
                finishedFailure.ThrowOnStage = (int)WindowStateCallbackType.OnFinishedClose;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { startFailure, finishedFailure });

                await service.OpenAsync(configuration);

                Exception observed = null;
                try
                {
                    await service.CloseAsync(ClosedWindowId);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<AggregateException>(),
                    "two close-stage failures must be aggregated, observed " + DescribeError(observed));
                var aggregate = (AggregateException)observed;
                Assert.That(
                    aggregate.InnerExceptions.Count,
                    Is.EqualTo(2),
                    "both close-stage failures must be preserved in the aggregate");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(0), "cleanup must complete despite both faults");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "both close faults");
            }
        }

        [Test]
        public async Task ReentrantClose_FromBinderStartClose_IsRejectedSynchronously()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                var binder = new TrackingBinder("SelfCloseProbe");
                binder.ThrowForWindowId = ClosedWindowId;
                binder.SelfCloseOnStage = (int)WindowStateCallbackType.OnStartClose;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { binder });

                await service.OpenAsync(configuration);
                Assert.That(
                    await service.CloseAsync(ClosedWindowId),
                    Is.True,
                    "the close must still succeed after rejecting the re-entrant request");

                Assert.That(
                    binder.SelfCloseGuardHitCount,
                    Is.EqualTo(1),
                    "closing the same window from inside its OnStartClose dispatch must throw " +
                    "InvalidOperationException synchronously instead of being deferred");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "re-entrant close");
            }
        }

        [Test]
        public async Task ReentrantClose_FromBinderFinishedClose_IsRejectedSynchronously()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                var binder = new TrackingBinder("SelfCloseFinishedProbe");
                binder.ThrowForWindowId = ClosedWindowId;
                binder.SelfCloseOnStage = (int)WindowStateCallbackType.OnFinishedClose;
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null),
                    new IUIWindowBinder[] { binder });

                await service.OpenAsync(configuration);
                Assert.That(await service.CloseAsync(ClosedWindowId), Is.True, "the close must succeed");

                Assert.That(
                    binder.SelfCloseGuardHitCount,
                    Is.EqualTo(1),
                    "closing the same window from inside its OnFinishedClose dispatch must throw " +
                    "InvalidOperationException synchronously");
                LifecycleInvariants.AssertSettled(service, harness.Layer, null, provider, 0, "re-entrant close finished");
            }
        }

        [Test]
        public async Task BinderRegistration_IsRejectedWhileSessionsAreActive()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration configuration = harness.CreateDirect(ClosedWindowId, 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);
                await service.OpenAsync(configuration);

                Exception observed = null;
                try
                {
                    service.RegisterBinder(new TrackingBinder("LateBinder"));
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<InvalidOperationException>(),
                    "changing the binder set while a session lives would silently skip existing windows; " +
                    "it must throw, observed " + DescribeError(observed));

                await service.CloseAsync(ClosedWindowId);
                service.RegisterBinder(new TrackingBinder("LateBinder"));
            }
        }

        [Test]
        public void Navigation_RegisterRejectsDuplicateSelfReferenceAndMissingOpener()
        {
            var navigation = new UINavigationService(8);

            Assert.That(navigation.Register("Root"), Is.True, "the first registration must succeed");
            Assert.That(navigation.Register("Root"), Is.False, "a duplicate registration must be rejected");
            Assert.That(navigation.Register("Self", "Self"), Is.False, "a self-referencing edge must be rejected");
            Assert.That(
                navigation.Register("Orphan", "Missing"),
                Is.False,
                "an edge to a non-active opener must be rejected");
            Assert.That(navigation.Register(null), Is.False, "a null id must be rejected");
            Assert.That(navigation.Register(string.Empty), Is.False, "an empty id must be rejected");

            var history = new List<UINavigationEntry>(4);
            Assert.That(
                navigation.CopyHistory(history),
                Is.EqualTo(1),
                "rejected registrations must not mutate the graph");
        }

        [Test]
        public async Task Navigation_ReparentMovesChildrenToGrandparent()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);

                await service.OpenAsync(harness.CreateDirect("NavA", 0, false), new UIOpenOptions());
                await service.OpenAsync(
                    harness.CreateDirect("NavB", 0, false), new UIOpenOptions(openerId: "NavA"));
                await service.OpenAsync(
                    harness.CreateDirect("NavC", 0, false), new UIOpenOptions(openerId: "NavB"));

                Assert.That(navigation.GetOpener("NavC"), Is.EqualTo("NavB"), "NavC must start under NavB");

                await service.CloseAsync("NavB", ChildClosePolicy.Reparent);

                Assert.That(navigation.GetOpener("NavC"), Is.EqualTo("NavA"), "Reparent must reconnect NavC to NavA");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(2), "Reparent must keep the children alive");
                var children = new List<string>(4);
                Assert.That(navigation.CopyChildren("NavA", children), Is.EqualTo(1), "NavA must adopt NavC");
                Assert.That(children[0], Is.EqualTo("NavC"), "NavA's only child must be NavC");

                await service.CloseAsync("NavA", ChildClosePolicy.Reparent);
                await service.CloseAsync("NavC", ChildClosePolicy.Reparent);
                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "reparent");
            }
        }

        [Test]
        public async Task Navigation_DetachClearsChildOpener()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);

                await service.OpenAsync(harness.CreateDirect("NavA", 0, false), new UIOpenOptions());
                await service.OpenAsync(
                    harness.CreateDirect("NavB", 0, false), new UIOpenOptions(openerId: "NavA"));
                await service.OpenAsync(
                    harness.CreateDirect("NavC", 0, false), new UIOpenOptions(openerId: "NavB"));

                await service.CloseAsync("NavB", ChildClosePolicy.Detach);

                Assert.That(navigation.GetOpener("NavC"), Is.Null, "Detach must turn children into root nodes");
                Assert.That(
                    navigation.ResolveBackTarget("NavC"),
                    Is.Null,
                    "a detached child must have no back target");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(2), "Detach must keep the children alive");

                await service.CloseAsync("NavA", ChildClosePolicy.Detach);
                await service.CloseAsync("NavC", ChildClosePolicy.Detach);
                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "detach");
            }
        }

        [Test]
        public async Task Navigation_CascadeClosesEntireSubtreeChildrenFirst()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trace = new TrackingBinder("CascadeTrace");
                UIService service = harness.CreateService(
                    provider,
                    LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation),
                    new IUIWindowBinder[] { trace });

                await service.OpenAsync(harness.CreateDirect("NavA", 0, false), new UIOpenOptions());
                await service.OpenAsync(
                    harness.CreateDirect("NavB", 0, false), new UIOpenOptions(openerId: "NavA"));
                await service.OpenAsync(
                    harness.CreateDirect("NavC", 0, false), new UIOpenOptions(openerId: "NavB"));
                Assert.That(service.ActiveWindowCount, Is.EqualTo(3), "three windows must be active");

                // Reset the trace so only close-stage events are ordered below.
                trace.Events.Clear();

                Assert.That(
                    await service.CloseAsync("NavA", ChildClosePolicy.Cascade),
                    Is.True,
                    "cascade close must report true");

                Assert.That(service.ActiveWindowCount, Is.EqualTo(0), "cascade must close the whole subtree");
                var history = new List<UINavigationEntry>(4);
                Assert.That(navigation.CopyHistory(history), Is.EqualTo(0), "cascade must empty the graph");

                var closeOrder = new List<string>(3);
                for (int i = 0; i < trace.Events.Count; i++)
                {
                    string entry = trace.Events[i];
                    if (entry.StartsWith("CascadeTrace:OnStartClose:", StringComparison.Ordinal))
                    {
                        closeOrder.Add(entry.Substring("CascadeTrace:OnStartClose:".Length));
                    }
                }

                CollectionAssert.AreEqual(
                    new[] { "NavC", "NavB", "NavA" },
                    closeOrder,
                    "cascade must start descendant close notifications before their parent (children-first start order)");

                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "cascade");
            }
        }

        [Test]
        public async Task Navigation_SecondConcurrentNavigateThrows()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);
                await service.OpenAsync(harness.CreateDirect("NavLeaving", 0, false), new UIOpenOptions());
                await service.OpenAsync(harness.CreateDirect("NavEntering", 0, false), new UIOpenOptions());

                var gated = new ControlledTransitionCoordinator();
                gated.Gate = new UniTaskCompletionSource();
                UniTask<UIWindow> first = service.NavigateAsync(
                    "NavLeaving", "NavEntering", gated);
                Assert.That(
                    first.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "the gated coordinator must hold the navigation in flight");

                InvalidOperationException observed = Assert.Throws<InvalidOperationException>(
                    () => service.NavigateAsync("NavLeaving", "NavEntering", new ControlledTransitionCoordinator()),
                    "a second coordinated navigation must be rejected synchronously " +
                    "on the caller stack with InvalidOperationException.");
                Assert.That(
                    observed.Message.Contains("already in progress"),
                    Is.True,
                    "the rejection must name the in-flight navigation, message='" + observed.Message + "'");

                gated.Gate.TrySetResult();
                UIWindow entering = await first;
                Assert.That(entering.WindowId, Is.EqualTo("NavEntering"), "the first navigation must commit");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(1), "navigation must leave exactly one window");
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 1, "after the gated navigation");
            }
        }

        [Test]
        public async Task Navigation_CoordinatorCancelRollsBackEnteringWindow()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIWindowConfiguration enteringConfiguration =
                    harness.CreateProviderConfiguration("NavEntering", MatrixDimensions.SourceAssetReference, 0);
                provider.Map(
                    "NavEntering", enteringConfiguration, harness.CreatePrefab("NavEntering"));
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);
                UIWindow leaving = await service.OpenAsync(
                    harness.CreateDirect("NavLeaving", 0, false), new UIOpenOptions());

                var coordinator = new ControlledTransitionCoordinator();
                coordinator.Cancel = true;
                Exception observed = null;
                try
                {
                    await service.NavigateAsync("NavLeaving", "NavEntering", coordinator);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<OperationCanceledException>(),
                    "a canceled coordinated transition must surface as OperationCanceledException, observed " +
                    DescribeError(observed));
                Assert.That(
                    referenceEqualsWindow(service, "NavLeaving", leaving),
                    Is.True,
                    "the leaving window must survive a canceled navigation");
                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(1),
                    "the entering window must be rolled back");
                var history = new List<UINavigationEntry>(4);
                Assert.That(
                    navigation.CopyHistory(history),
                    Is.EqualTo(1),
                    "the rolled back entering window must be removed from the navigation graph");
                Assert.That(history[0].WindowId, Is.EqualTo("NavLeaving"), "only the leaving window may remain");
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 1, "after a canceled navigation");
            }
        }

        [Test]
        public async Task Navigation_CoordinatorThrowRollsBackAndAllowsNextNavigation()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIWindowConfiguration enteringConfiguration =
                    harness.CreateProviderConfiguration("NavEntering", MatrixDimensions.SourceAssetReference, 0);
                provider.Map(
                    "NavEntering", enteringConfiguration, harness.CreatePrefab("NavEntering"));
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);
                await service.OpenAsync(harness.CreateDirect("NavLeaving", 0, false), new UIOpenOptions());

                var throwing = new ControlledTransitionCoordinator();
                throwing.ThrowMessage = "Controlled coordinator failure.";
                Exception observed = null;
                try
                {
                    await service.NavigateAsync("NavLeaving", "NavEntering", throwing);
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(
                    observed,
                    Is.InstanceOf<InvalidOperationException>(),
                    "a coordinator fault must surface unchanged, observed " + DescribeError(observed));
                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(1),
                    "the entering window must be rolled back after a coordinator fault");

                // The _isNavigating flag must be reset by the rollback path.
                var retry = new ControlledTransitionCoordinator();
                UIWindow entering = await service.NavigateAsync("NavLeaving", "NavEntering", retry);
                Assert.That(
                    entering.WindowId,
                    Is.EqualTo("NavEntering"),
                    "a navigation after a coordinator fault must be allowed to run");
                Assert.That(retry.CallCount, Is.EqualTo(1), "the retry must reach the coordinator");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(1), "only the entering window may remain");
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 1, "after a coordinator fault retry");
            }
        }

        [Test]
        public async Task Shutdown_Immediate_ReleasesEverythingAndIsIdempotent()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIWindowConfiguration first = harness.CreateProviderConfiguration(
                    "ShutdownA", MatrixDimensions.SourceAssetReference, 0);
                provider.Map("ShutdownA", first, harness.CreatePrefab("ShutdownA"));
                UIWindowConfiguration second = harness.CreateProviderConfiguration(
                    "ShutdownB", MatrixDimensions.SourcePathLocation, 0);
                provider.Map("ShutdownB", second, harness.CreatePrefab("ShutdownB"));
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);

                await service.OpenAsync("ShutdownA");
                await service.OpenAsync("ShutdownB");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(2), "two windows must be active");

                await service.ShutdownAsync(UIShutdownMode.Immediate);

                Assert.That(service.IsDisposed, Is.True, "immediate shutdown must dispose the service");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(0), "no window may survive shutdown");
                Assert.That(harness.Layer.WindowCount, Is.EqualTo(0), "the layer must be emptied");
                Assert.That(
                    LifecycleHarness.CountAttachedWindowObjects(harness.Layer),
                    Is.EqualTo(0),
                    "(e) every window GameObject must be destroyed");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(2), "both configuration leases released");
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(2), "both prefab leases released");
                var history = new List<UINavigationEntry>(4);
                Assert.That(navigation.CopyHistory(history), Is.EqualTo(0), "(f) the graph must be cleared");

                // Second shutdown must be a completed no-op, not a fault.
                await service.ShutdownAsync(UIShutdownMode.Immediate);
                await service.ShutdownAsync(UIShutdownMode.Animated);
                Assert.That(service.IsDisposed, Is.True, "repeated shutdown must stay idempotent");
            }
        }

        [Test]
        public async Task Shutdown_Animated_ClosesThroughTransitionsThenDisposes()
        {
            using (var harness = new LifecycleHarness())
            {
                UIWindowConfiguration first = harness.CreateDirect("AnimatedA", 0, false);
                UIWindowConfiguration second = harness.CreateDirect("AnimatedB", 0, false);
                TrackingAssetProvider provider = harness.CreateProvider();
                var driver = new ControlledTransitionDriver();
                UIServiceOptions options = LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null);
                options.DefaultTransitionDriver = driver;
                UIService service = harness.CreateService(provider, options, null);

                await service.OpenAsync(first);
                await service.OpenAsync(second);
                Assert.That(driver.OpenCallCount, Is.EqualTo(2), "both opens must run the transition");

                await service.ShutdownAsync(UIShutdownMode.Animated);

                Assert.That(
                    driver.CloseCallCount,
                    Is.EqualTo(2),
                    "animated shutdown must run a close transition for every window");
                Assert.That(service.IsDisposed, Is.True, "animated shutdown must dispose the service");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(0), "no window may survive shutdown");
                Assert.That(harness.Layer.WindowCount, Is.EqualTo(0), "the layer must be emptied");
            }
        }

        [Test]
        public async Task ExternalDestroy_OfWindowGameObject_IsObservedAndCleanedUp()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    "ExternalDestroy", MatrixDimensions.SourceAssetReference, 0);
                provider.Map("ExternalDestroy", configuration, harness.CreatePrefab("ExternalDestroy"));
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);
                UIWindow window = await service.OpenAsync("ExternalDestroy");

                UnityEngine.Object.DestroyImmediate(window.gameObject);
                // The service reconciles destroyed windows on its next public touch; Editor batch
                // runs cannot rely on Unity delivering OnDestroy for DestroyImmediate.
                service.ReconcileDestroyedWindows();

                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(0),
                    "an externally destroyed window must be removed from the session table");
                Assert.That(
                    service.GetPerformanceStats().SessionCount,
                    Is.EqualTo(0),
                    "the session must be released when the window GameObject is destroyed externally");
                Assert.That(harness.Layer.WindowCount, Is.EqualTo(0), "the layer must detach the destroyed window");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(1), "the configuration lease must be released");
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(1), "the prefab lease must be released");
                var history = new List<UINavigationEntry>(4);
                Assert.That(navigation.CopyHistory(history), Is.EqualTo(0), "(f) the graph must drop the window");

                Assert.That(
                    await service.CloseAsync("ExternalDestroy"),
                    Is.False,
                    "closing an already externally destroyed window must report false");
            }
        }

        [Test]
        public async Task SceneBound_WindowWithMismatchedHandle_IsClosedBySceneSweep()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);

                // SceneBoundOverride=true makes the window bind to the active scene without
                // switching scenes, which keeps this test deterministic in EditMode.
                UIWindow window = await service.OpenAsync(
                    harness.CreateDirect("SceneBoundWindow", 0, false),
                    new UIOpenOptions(null, null, true, default, null, false));

#if UNITY_6000_6_OR_NEWER
                int activeHandle = unchecked((int)SceneManager.GetActiveScene().handle.GetRawData());
#else
                int activeHandle = SceneManager.GetActiveScene().handle;
#endif
                Assert.That(window.IsSceneBound, Is.True, "the override must mark the window as scene bound");
                Assert.That(window.BoundSceneHandle, Is.EqualTo(activeHandle), "the window must capture the active handle");

                int foreignHandle = activeHandle == 0 ? 1 : activeHandle + 1;
                await InvokeSceneSweepAsync(service, foreignHandle);

                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(0),
                    "a scene-bound window whose owner scene changed must be closed by the sweep");
                Assert.That(harness.Layer.WindowCount, Is.EqualTo(0), "the layer must be emptied");
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 0, "scene-bound sweep closed the window");
            }
        }

        [Test]
        public async Task SceneBound_WindowWithMatchingHandle_IsKeptBySceneSweep()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, navigation), null);

                UIWindow window = await service.OpenAsync(
                    harness.CreateDirect("SceneBoundKeeper", 0, false),
                    new UIOpenOptions(null, null, true, default, null, false));
#if UNITY_6000_6_OR_NEWER
                int activeHandle = unchecked((int)SceneManager.GetActiveScene().handle.GetRawData());
#else
                int activeHandle = SceneManager.GetActiveScene().handle;
#endif

                await InvokeSceneSweepAsync(service, activeHandle);

                Assert.That(
                    service.ActiveWindowCount,
                    Is.EqualTo(1),
                    "a scene-bound window that still belongs to the active scene must survive the sweep");
                Assert.That(
                    referenceEqualsWindow(service, "SceneBoundKeeper", window),
                    Is.True,
                    "the surviving instance must be the original window");
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 1, "scene-bound sweep kept the window");

                await service.CloseAsync("SceneBoundKeeper");
            }
        }

        [Test]
        public async Task SceneBoundOverrideFalse_ClearsSceneBindingOfAConfiguredBoundWindow()
        {
            using (var harness = new LifecycleHarness())
            {
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, LifecycleHarness.CreateOptions(MatrixDimensions.CapacityRelaxed, null), null);
                UIWindowConfiguration configuration = harness.CreateDirect("BoundByConfiguration", 0, true);
                Assert.That(configuration.IsSceneBound, Is.True, "the configuration must request scene binding");

                UIWindow window = await service.OpenAsync(
                    configuration,
                    new UIOpenOptions(null, null, false, default, null, false));

                Assert.That(window.IsSceneBound, Is.False, "SceneBoundOverride=false must win over the configuration");
                Assert.That(window.BoundSceneHandle, Is.EqualTo(-1), "an unbound window must report handle -1");
                Assert.That(
                    service.GetPerformanceStats().SceneBoundWindowCount,
                    Is.EqualTo(0),
                    "scene-bound accounting must follow the effective flag");

                await service.CloseAsync("BoundByConfiguration");
            }
        }

        [Test]
        public async Task Close_CascadeConcurrent_StartsAllTransitionsBeforeAnyCompletesInDeterministicOrder()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trace = new TrackingBinder("BatchTrace");
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), new IUIWindowBinder[] { trace });

                string[] windowIds = { "Root", "ChildA", "GrandChild", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA", "Root" };
                var drivers = new List<CloseTransitionGateDriver>(4);
                var transitionStartLog = new List<string>(4);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);
                trace.Events.Clear();

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);

                Assert.That(batch.Status, Is.EqualTo(UniTaskStatus.Pending));
                Assert.That(
                    CountInFlight(drivers),
                    Is.EqualTo(4),
                    "all four close transitions must be in flight concurrently before any gate is released");
                CollectionAssert.AreEqual(
                    new[] { "ChildB", "GrandChild", "ChildA", "Root" },
                    transitionStartLog,
                    "transition start order must follow reverse DFS order (descendants before ancestors)");
                CollectionAssert.AreEqual(
                    new[] { "ChildB", "GrandChild", "ChildA", "Root" },
                    CollectWindowEvents(trace.Events, "BatchTrace:OnStartClose:"),
                    "OnStartClose dispatch start order must be deterministic children-first");

                var graphNodes = new List<UINavigationEntry>(8);
                Assert.That(
                    navigation.CopyHistory(graphNodes),
                    Is.EqualTo(0),
                    "the whole subtree must leave the navigation graph at call start before any transition completes");
                Assert.That(service.ActiveWindowCount, Is.EqualTo(4));

                // Complete the parent first to prove completion order follows each transition's own duration.
                ReleaseWindowGates(windowIds, drivers, "Root");
                int rootFinishedIndex = -1;
                for (int i = 0; i < 32 && rootFinishedIndex < 0; i++)
                {
                    await UniTask.Yield();
                    rootFinishedIndex = trace.Events.IndexOf("BatchTrace:OnFinishedClose:Root");
                }

                Assert.That(rootFinishedIndex, Is.GreaterThanOrEqualTo(0), "Root must finish once its gate is released");
                Assert.That(
                    trace.Events.IndexOf("BatchTrace:OnFinishedClose:ChildA"),
                    Is.LessThan(0),
                    "an unreleased child must not dispatch OnFinishedClose early");
                Assert.That(
                    batch.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "batch CloseAsync must not complete while any affected session is still closing");

                ReleaseWindowGates(windowIds, drivers, "GrandChild", "ChildA", "ChildB");
                Assert.That(await batch, Is.True, "batch close must report true once all sessions clean up");

                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "concurrent cascade");
                Assert.That(trace.DisposeCount, Is.EqualTo(4), "each window binding must be disposed exactly once");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(4));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(4));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task Close_CascadeConcurrent_ArbitraryCompletionOrders_ConvergeAllSessionsAndLeases(
            int permutationIndex)
        {
            string[][] releaseOrders =
            {
                new[] { "Root", "ChildA", "GrandChild", "ChildB" },
                new[] { "ChildA", "Root", "ChildB", "GrandChild" },
                new[] { "ChildB", "GrandChild", "ChildA", "Root" },
            };
            string[] releaseOrder = releaseOrders[permutationIndex];

            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trace = new TrackingBinder("BatchTrace");
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), new IUIWindowBinder[] { trace });

                string[] windowIds = { "Root", "ChildA", "GrandChild", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA", "Root" };
                var drivers = new List<CloseTransitionGateDriver>(4);
                var transitionStartLog = new List<string>(4);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(4));

                for (int released = 0; released < releaseOrder.Length; released++)
                {
                    DriverAt(drivers, windowIds, releaseOrder[released]).Gate.TrySetResult();
                    int expectedCompleted = released + 1;
                    for (int pump = 0; pump < 32; pump++)
                    {
                        List<string> completed = CollectWindowEvents(trace.Events, "BatchTrace:OnFinishedClose:");
                        if (completed.Count >= expectedCompleted)
                        {
                            break;
                        }
                        await UniTask.Yield();
                    }

                    List<string> completedNow = CollectWindowEvents(trace.Events, "BatchTrace:OnFinishedClose:");
                    Assert.That(
                        completedNow.Count,
                        Is.EqualTo(expectedCompleted),
                        "exactly the released windows must have completed after step " + released);
                    for (int k = 0; k <= released; k++)
                    {
                        Assert.That(
                            completedNow.Contains(releaseOrder[k]),
                            Is.True,
                            "released window '" + releaseOrder[k] + "' must be among the completed set");
                    }
                }

                Assert.That(await batch, Is.True);
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 0, "interleaved release " + permutationIndex);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Close_ConcurrentExternalAndCascadeCloseOfSameWindow_ExecutesCloseOnceAndBothComplete(
            bool externalCloseFirst)
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trace = new TrackingBinder("BatchTrace");
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), new IUIWindowBinder[] { trace });

                string[] windowIds = { "Root", "Child" };
                string[] openerIds = { null, "Root" };
                var drivers = new List<CloseTransitionGateDriver>(2);
                var transitionStartLog = new List<string>(2);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);
                trace.Events.Clear();

                UniTask<bool> firstTask;
                UniTask<bool> secondTask;
                if (externalCloseFirst)
                {
                    firstTask = service.CloseAsync("Child", ChildClosePolicy.Reparent);
                    secondTask = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                }
                else
                {
                    firstTask = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                    secondTask = service.CloseAsync("Child", ChildClosePolicy.Reparent);
                }

                Assert.That(DriverAt(drivers, windowIds, "Child").CloseCallCount, Is.EqualTo(1));
                Assert.That(DriverAt(drivers, windowIds, "Root").CloseCallCount, Is.EqualTo(1));
                Assert.That(
                    CollectWindowEvents(trace.Events, "BatchTrace:OnStartClose:").Count,
                    Is.EqualTo(2),
                    "each of the two windows must receive OnStartClose exactly once");

                ReleaseWindowGates(windowIds, drivers, "Root", "Child");
                Assert.That(await firstTask, Is.True);
                Assert.That(await secondTask, Is.True);

                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "merged close");
                Assert.That(trace.DisposeCount, Is.EqualTo(2));
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(2));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(2));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_CascadePartialFailure_ThrowsSingleFaultUnchangedAndCleansAllWindows()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trace = new TrackingBinder("BatchTrace");
                var failing = new TrackingBinder("SingleFaultBinder")
                {
                    ThrowOnStage = (int)WindowStateCallbackType.OnStartClose,
                    ThrowForWindowId = "ChildA",
                };
                UIService service = harness.CreateService(
                    provider,
                    CreateBatchOptions(navigation),
                    new IUIWindowBinder[] { trace, failing });

                string[] windowIds = { "Root", "ChildA", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA" };
                var drivers = new List<CloseTransitionGateDriver>(3);
                var transitionStartLog = new List<string>(3);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(3));
                ReleaseWindowGates(windowIds, drivers, "Root", "ChildA", "ChildB");

                Exception observed = null;
                try
                {
                    await batch;
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                Assert.That(observed, Is.InstanceOf<InvalidOperationException>(), DescribeError(observed));
                Assert.That(
                    observed.Message.Contains("SingleFaultBinder") &&
                    observed.Message.Contains("ChildA"),
                    Is.True,
                    "single window close failure must surface unchanged: " + DescribeError(observed));

                CollectionAssert.AreEquivalent(
                    new[] { "Root", "ChildA", "ChildB" },
                    CollectWindowEvents(trace.Events, "BatchTrace:OnFinishedClose:"),
                    "OnFinishedClose must still run for every affected window including the failing one");
                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "single close fault");
                Assert.That(trace.DisposeCount, Is.EqualTo(3));
                Assert.That(failing.DisposeCount, Is.EqualTo(3));
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(3));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(3));
            }
        }

        [Test]
        public async Task Close_CascadeMultipleFailures_AggregatesErrorsInDeterministicOrderAndCleansAll()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trace = new TrackingBinder("BatchTrace");
                var startFailure = new TrackingBinder("StartFailureBinder")
                {
                    ThrowOnStage = (int)WindowStateCallbackType.OnStartClose,
                    ThrowForWindowId = "ChildB",
                };
                var finishFailure = new TrackingBinder("FinishFailureBinder")
                {
                    ThrowOnStage = (int)WindowStateCallbackType.OnFinishedClose,
                    ThrowForWindowId = "ChildA",
                };
                UIService service = harness.CreateService(
                    provider,
                    CreateBatchOptions(navigation),
                    new IUIWindowBinder[] { trace, startFailure, finishFailure });

                string[] windowIds = { "Root", "ChildA", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA" };
                var drivers = new List<CloseTransitionGateDriver>(3);
                var transitionStartLog = new List<string>(3);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(3));

                // Complete in reverse launch order so failure completion chronology differs from launch order.
                ReleaseWindowGates(windowIds, drivers, "Root", "ChildA", "ChildB");

                Exception observed = null;
                try
                {
                    await batch;
                }
                catch (Exception exception)
                {
                    observed = exception;
                }

                var aggregate = observed as AggregateException;
                Assert.That(aggregate, Is.Not.Null, DescribeError(observed));
                Assert.That(aggregate.InnerExceptions.Count, Is.EqualTo(2));
                Assert.That(
                    aggregate.InnerExceptions[0].Message.Contains("ChildB") &&
                    aggregate.InnerExceptions[0].Message.Contains("StartFailureBinder"),
                    Is.True,
                    "first aggregated error must follow deterministic launch order: " + DescribeError(aggregate.InnerExceptions[0]));
                Assert.That(
                    aggregate.InnerExceptions[1].Message.Contains("ChildA") &&
                    aggregate.InnerExceptions[1].Message.Contains("FinishFailureBinder"),
                    Is.True,
                    "second aggregated error must follow deterministic launch order: " + DescribeError(aggregate.InnerExceptions[1]));

                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 0, "multiple close faults");
                Assert.That(trace.DisposeCount, Is.EqualTo(3));
                Assert.That(startFailure.DisposeCount, Is.EqualTo(3));
                Assert.That(finishFailure.DisposeCount, Is.EqualTo(3));
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(3));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(3));
            }
        }

        [Test]
        public async Task Close_CascadeInFlightExternalCancel_StopsCallerWaitOnlyAndAuthoritativeCloseContinues()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "Root", "ChildA", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA" };
                var drivers = new List<CloseTransitionGateDriver>(3);
                var transitionStartLog = new List<string>(3);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                using (var callerCts = new CancellationTokenSource())
                {
                    UniTask<bool> callerWait = service.CloseAsync(
                        "Root", ChildClosePolicy.Cascade, callerCts.Token);
                    Assert.That(CountInFlight(drivers), Is.EqualTo(3));

                    callerCts.Cancel();
                    Exception observed = null;
                    try
                    {
                        await callerWait;
                    }
                    catch (Exception exception)
                    {
                        observed = exception;
                    }

                    Assert.That(observed, Is.InstanceOf<OperationCanceledException>(), DescribeError(observed));
                    Assert.That(service.IsDisposed, Is.False);
                    Assert.That(service.IsShuttingDown, Is.False);
                    Assert.That(
                        CountInFlight(drivers),
                        Is.EqualTo(3),
                        "caller cancellation must not cancel the authoritative close transitions already started");

                    ReleaseWindowGates(windowIds, drivers, "ChildB", "Root", "ChildA");
                    for (int pump = 0; pump < 32 && service.ActiveWindowCount > 0; pump++)
                    {
                        await UniTask.Yield();
                    }

                    Assert.That(service.ActiveWindowCount, Is.EqualTo(0));
                    LifecycleInvariants.AssertSettled(
                        service, harness.Layer, navigation, provider, 0, "authoritative close after caller cancel");
                    Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(3));
                    Assert.That(provider.PrefabDisposeCount, Is.EqualTo(3));
                    Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
                }
            }
        }

        [Test]
        public async Task Close_CascadeInFlightImmediateShutdown_DrainsWithoutHangOrLeak()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "Root", "ChildA", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA" };
                var drivers = new List<CloseTransitionGateDriver>(3);
                var transitionStartLog = new List<string>(3);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(3));

                UniTask shutdown = service.ShutdownAsync(UIShutdownMode.Immediate);
                for (int pump = 0; pump < 32 && !service.IsDisposed; pump++)
                {
                    await UniTask.Yield();
                }

                Assert.That(service.IsDisposed, Is.True, "Immediate shutdown must dispose the service promptly");
                await shutdown;

                Exception batchError = null;
                try
                {
                    await batch;
                }
                catch (Exception exception)
                {
                    batchError = exception;
                }

                Assert.That(batchError, Is.Not.Null, "in-flight close interrupted by Immediate shutdown must be cancelled");
                AssertOnlyCancellationFaults(batchError);

                ReleaseWindowGates(windowIds, drivers, "Root", "ChildA", "ChildB");
                for (int pump = 0; pump < 8; pump++)
                {
                    await UniTask.Yield();
                }

                Assert.That(service.IsDisposed, Is.True);
                Assert.That(service.ActiveWindowCount, Is.EqualTo(0));
                Assert.That(service.GetPerformanceStats().SessionCount, Is.EqualTo(0));
                Assert.That(harness.Layer.WindowCount, Is.EqualTo(0));
                Assert.That(LifecycleHarness.CountAttachedWindowObjects(harness.Layer), Is.EqualTo(0));
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(3));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(3));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_CascadeInFlightAnimatedShutdown_JoinsInFlightClosesThenDisposes()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "Root", "ChildA", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA" };
                var drivers = new List<CloseTransitionGateDriver>(3);
                var transitionStartLog = new List<string>(3);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(3));

                UniTask shutdown = service.ShutdownAsync(UIShutdownMode.Animated);
                for (int pump = 0; pump < 4; pump++)
                {
                    await UniTask.Yield();
                }

                Assert.That(batch.Status, Is.EqualTo(UniTaskStatus.Pending));
                Assert.That(shutdown.Status, Is.EqualTo(UniTaskStatus.Pending));
                for (int i = 0; i < drivers.Count; i++)
                {
                    Assert.That(
                        drivers[i].CloseCallCount,
                        Is.EqualTo(1),
                        "animated shutdown must join an in-flight batch close instead of running its transition twice");
                }

                ReleaseWindowGates(windowIds, drivers, "Root", "ChildA", "ChildB");
                Assert.That(await batch, Is.True);
                await shutdown;

                Assert.That(service.IsDisposed, Is.True);
                Assert.That(service.ActiveWindowCount, Is.EqualTo(0));
                Assert.That(harness.Layer.WindowCount, Is.EqualTo(0));
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(3));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(3));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_CascadeInFlightExternalDestroyOfOneWindow_ConvergesRemainingClosesAndLeases()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "Root", "ChildA", "ChildB" };
                string[] openerIds = { null, "Root", "ChildA" };
                var drivers = new List<CloseTransitionGateDriver>(3);
                var transitionStartLog = new List<string>(3);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(3));

                Assert.That(service.TryGetWindow("ChildA", out UIWindow childWindow), Is.True);
                UnityEngine.Object.DestroyImmediate(childWindow.gameObject);
                service.ReconcileDestroyedWindows();

                ReleaseWindowGates(windowIds, drivers, "ChildB", "Root", "ChildA");
                for (int pump = 0; pump < 32 && batch.Status == UniTaskStatus.Pending; pump++)
                {
                    await UniTask.Yield();
                }

                Assert.That(batch.Status, Is.Not.EqualTo(UniTaskStatus.Pending), "batch close must converge without hanging");
                Assert.That(await batch, Is.True);
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 0, "external destroy during batch close");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(3));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(3));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_CascadeBatch_DoesNotBlockUnrelatedInFlightOpenAsyncAndBothConverge()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "Root", "Child" };
                string[] openerIds = { null, "Root" };
                var drivers = new List<CloseTransitionGateDriver>(2);
                var transitionStartLog = new List<string>(2);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UIWindowConfiguration newPopConfig = harness.CreateProviderConfiguration(
                    "NewPop", MatrixDimensions.SourceAssetReference, 0);
                provider.Map("NewPop", newPopConfig, harness.CreatePrefab("NewPop"));
                provider.GateConfigurationAcquisition = true;
                provider.IgnoreCancellation = true;
                provider.ConfigurationGate =
                    new UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>>();

                UniTask<UIWindow> openNew = service.OpenAsync("NewPop");
                Assert.That(openNew.Status, Is.EqualTo(UniTaskStatus.Pending));

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                Assert.That(CountInFlight(drivers), Is.EqualTo(2));
                ReleaseWindowGates(windowIds, drivers, "Child", "Root");

                for (int pump = 0; pump < 32 && batch.Status == UniTaskStatus.Pending; pump++)
                {
                    await UniTask.Yield();
                }

                Assert.That(await batch, Is.True);
                Assert.That(
                    openNew.Status,
                    Is.EqualTo(UniTaskStatus.Pending),
                    "an unrelated in-flight provider acquisition must not be disturbed by batch close");

                provider.ConfigurationGate.TrySetResult(
                    new TrackingLease<UIWindowConfiguration>(newPopConfig, provider, true));
                UIWindow opened = await openNew;
                Assert.That(opened, Is.Not.Null);
                Assert.That(opened.WindowId, Is.EqualTo("NewPop"));

                LifecycleInvariants.AssertSettled(service, harness.Layer, navigation, provider, 1, "batch plus unrelated open");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(2));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(2));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_CascadeWhileChildOpenInFlight_ChildOpenRejectsRemovedOpenerAndReleasesLeases()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "Root" };
                string[] openerIds = { null };
                var drivers = new List<CloseTransitionGateDriver>(1);
                var transitionStartLog = new List<string>(1);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UIWindowConfiguration childConfig = harness.CreateProviderConfiguration(
                    "PendingChild", MatrixDimensions.SourceAssetReference, 0);
                provider.Map("PendingChild", childConfig, harness.CreatePrefab("PendingChild"));
                provider.GateConfigurationAcquisition = true;
                provider.IgnoreCancellation = true;
                provider.ConfigurationGate =
                    new UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>>();

                UniTask<UIWindow> childOpen = service.OpenAsync(
                    "PendingChild", new UIOpenOptions(openerId: "Root"));
                Assert.That(childOpen.Status, Is.EqualTo(UniTaskStatus.Pending));

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);
                ReleaseWindowGates(windowIds, drivers, "Root");
                Assert.That(await batch, Is.True);

                provider.ConfigurationGate.TrySetResult(
                    new TrackingLease<UIWindowConfiguration>(childConfig, provider, true));

                Exception openError = null;
                try
                {
                    await childOpen;
                }
                catch (Exception exception)
                {
                    openError = exception;
                }

                Assert.That(openError, Is.InstanceOf<InvalidOperationException>(), DescribeError(openError));
                Assert.That(openError.Message.Contains("Navigation rejected registration"), Is.True, openError.Message);
                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 0, "in-flight child open after cascade parent close");
                Assert.That(provider.ConfigurationAcquireCount, Is.EqualTo(2));
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(2));
                Assert.That(provider.PrefabAcquireCount, Is.EqualTo(2));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(2));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_ConcurrentBatchClosesFromIndependentTrees_DoNotCorruptSharedScratch()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                UIService service = harness.CreateService(
                    provider, CreateBatchOptions(navigation), null);

                string[] windowIds = { "RootA", "A1", "RootB", "B1" };
                string[] openerIds = { null, "RootA", null, "RootB" };
                var drivers = new List<CloseTransitionGateDriver>(4);
                var transitionStartLog = new List<string>(4);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);

                UniTask<bool> firstBatch = service.CloseAsync("RootA", ChildClosePolicy.Cascade);
                UniTask<bool> secondBatch = service.CloseAsync("RootB", ChildClosePolicy.Cascade);

                Assert.That(CountInFlight(drivers), Is.EqualTo(4));
                CollectionAssert.AreEqual(
                    new[] { "A1", "RootA", "B1", "RootB" },
                    transitionStartLog);

                ReleaseWindowGates(windowIds, drivers, "A1", "B1", "RootA", "RootB");
                Assert.That(await firstBatch, Is.True);
                Assert.That(await secondBatch, Is.True);

                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 0, "two overlapping batch closes");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(4));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(4));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task Close_ReentrantCrossWindowCloseFromStartClose_MergesWithoutScratchCorruptionOrDoubleExecution()
        {
            using (var harness = new LifecycleHarness())
            {
                UINavigationService navigation = harness.CreateNavigation(8);
                TrackingAssetProvider provider = harness.CreateProvider();
                var trigger = new CrossWindowCloseTriggerBinder("ChildA", "Root");
                UIService service = harness.CreateService(
                    provider,
                    CreateBatchOptions(navigation),
                    new IUIWindowBinder[] { trigger });

                string[] windowIds = { "Root", "ChildA" };
                string[] openerIds = { null, "Root" };
                var drivers = new List<CloseTransitionGateDriver>(2);
                var transitionStartLog = new List<string>(2);
                await OpenBatchWindowsAsync(
                    service, provider, harness, windowIds, openerIds, drivers, transitionStartLog);
                trigger.CrossCloseTask = default;

                UniTask<bool> batch = service.CloseAsync("Root", ChildClosePolicy.Cascade);

                Assert.That(trigger.Triggered, Is.True, "OnStartClose trigger must have fired during the launch loop");
                Assert.That(DriverAt(drivers, windowIds, "ChildA").CloseCallCount, Is.EqualTo(1));
                Assert.That(DriverAt(drivers, windowIds, "Root").CloseCallCount, Is.EqualTo(1));

                ReleaseWindowGates(windowIds, drivers, "ChildA", "Root");
                Assert.That(await batch, Is.True);
                Assert.That(await trigger.CrossCloseTask, Is.True);

                LifecycleInvariants.AssertSettled(
                    service, harness.Layer, navigation, provider, 0, "reentrant cross-window close merge");
                Assert.That(provider.ConfigurationDisposeCount, Is.EqualTo(2));
                Assert.That(provider.PrefabDisposeCount, Is.EqualTo(2));
                Assert.That(provider.DoubleDisposeCount, Is.EqualTo(0));
            }
        }

        private sealed class CloseTransitionGateDriver : IUIWindowTransitionDriver
        {
            private readonly List<string> _startLog;

            public CloseTransitionGateDriver(List<string> startLog)
            {
                _startLog = startLog;
            }

            public readonly UniTaskCompletionSource Gate = new UniTaskCompletionSource();
            public int CloseCallCount { get; private set; }
            public bool InFlight { get; private set; }

            public UniTask PlayOpenAsync(UIWindow window, CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public async UniTask PlayCloseAsync(UIWindow window, CancellationToken cancellationToken)
            {
                CloseCallCount++;
                if (_startLog != null)
                {
                    _startLog.Add(window.WindowId);
                }

                InFlight = true;
                try
                {
                    await Gate.Task;
                }
                finally
                {
                    InFlight = false;
                }
            }
        }

        private sealed class CrossWindowCloseTriggerBinder : IUIWindowBinder
        {
            private readonly string _triggerWindowId;
            private readonly string _targetWindowId;
            private IUIService _service;

            public CrossWindowCloseTriggerBinder(string triggerWindowId, string targetWindowId)
            {
                _triggerWindowId = triggerWindowId;
                _targetWindowId = targetWindowId;
            }

            public bool Triggered { get; private set; }
            public UniTask<bool> CrossCloseTask;

            public IUIWindowBinding Bind(UIWindowBindingContext context)
            {
                _service = context.UIService;
                return new Binding(this, context.Window.WindowId);
            }

            private sealed class Binding : IUIWindowBinding
            {
                private CrossWindowCloseTriggerBinder _owner;
                private readonly string _windowId;

                public Binding(CrossWindowCloseTriggerBinder owner, string windowId)
                {
                    _owner = owner;
                    _windowId = windowId;
                }

                public void OnWindowStateChanged(WindowStateCallbackType state)
                {
                    CrossWindowCloseTriggerBinder owner = _owner;
                    if (owner == null ||
                        state != WindowStateCallbackType.OnStartClose ||
                        owner.Triggered ||
                        !string.Equals(_windowId, owner._triggerWindowId, StringComparison.Ordinal))
                    {
                        return;
                    }

                    owner.Triggered = true;
                    owner.CrossCloseTask = owner._service.CloseAsync(
                        owner._targetWindowId, ChildClosePolicy.Reparent);
                }

                public void Dispose()
                {
                    _owner = null;
                }
            }
        }

        private static UIServiceOptions CreateBatchOptions(UINavigationService navigation)
        {
            return new UIServiceOptions
            {
                NavigationService = navigation,
                InitialWindowCapacity = 16,
                MaxActiveWindows = 32,
                MaxInstantiatesPerFrame = 16,
            };
        }

        private static async UniTask OpenBatchWindowsAsync(
            UIService service,
            TrackingAssetProvider provider,
            LifecycleHarness harness,
            string[] windowIds,
            string[] openerIds,
            List<CloseTransitionGateDriver> drivers,
            List<string> transitionStartLog)
        {
            for (int i = 0; i < windowIds.Length; i++)
            {
                UIWindowConfiguration configuration = harness.CreateProviderConfiguration(
                    windowIds[i], MatrixDimensions.SourceAssetReference, 0);
                provider.Map(windowIds[i], configuration, harness.CreatePrefab(windowIds[i]));
                var driver = new CloseTransitionGateDriver(transitionStartLog);
                drivers.Add(driver);
                var options = new UIOpenOptions(openerIds[i], null, null, default, driver, false);
                await service.OpenAsync(windowIds[i], options);
            }
        }

        private static CloseTransitionGateDriver DriverAt(
            List<CloseTransitionGateDriver> drivers,
            string[] windowIds,
            string windowId)
        {
            for (int i = 0; i < windowIds.Length; i++)
            {
                if (string.Equals(windowIds[i], windowId, StringComparison.Ordinal))
                {
                    return drivers[i];
                }
            }

            throw new InvalidOperationException("No close gate driver for window '" + windowId + "'.");
        }

        private static void ReleaseWindowGates(
            string[] windowIds,
            List<CloseTransitionGateDriver> drivers,
            params string[] idsToRelease)
        {
            for (int i = 0; i < idsToRelease.Length; i++)
            {
                DriverAt(drivers, windowIds, idsToRelease[i]).Gate.TrySetResult();
            }
        }

        private static int CountInFlight(List<CloseTransitionGateDriver> drivers)
        {
            int count = 0;
            for (int i = 0; i < drivers.Count; i++)
            {
                if (drivers[i].InFlight)
                {
                    count++;
                }
            }

            return count;
        }

        private static List<string> CollectWindowEvents(List<string> events, string prefix)
        {
            var result = new List<string>(events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].StartsWith(prefix, StringComparison.Ordinal))
                {
                    result.Add(events[i].Substring(prefix.Length));
                }
            }

            return result;
        }

        private static void AssertOnlyCancellationFaults(Exception exception)
        {
            var aggregate = exception as AggregateException;
            if (aggregate != null)
            {
                for (int i = 0; i < aggregate.InnerExceptions.Count; i++)
                {
                    AssertOnlyCancellationFaults(aggregate.InnerExceptions[i]);
                }
                return;
            }

            Assert.That(exception, Is.InstanceOf<OperationCanceledException>(), DescribeError(exception));
        }

        // The window model stores scene handles as int; tests narrow the native handle the same way.
        private static int ToHandleValue(Scene scene)
        {
#if UNITY_6000_6_OR_NEWER
            return unchecked((int)scene.handle.GetRawData());
#else
            return scene.handle;
#endif
        }

        private static UniTask InvokeSceneSweepAsync(UIService service, int activeSceneHandle)
        {
            object result = TestReflection.Invoke(service, "CloseSceneBoundWindowsAsync", activeSceneHandle);
            return (UniTask)result;
        }

        private static bool referenceEqualsWindow(UIService service, string windowId, UIWindow expected)
        {
            UIWindow found;
            if (!service.TryGetWindow(windowId, out found))
            {
                return false;
            }

            return ReferenceEquals(found, expected);
        }

        private static string DescribeError(Exception exception)
        {
            return exception == null
                ? "<no exception>"
                : exception.GetType().Name + ": " + exception.Message;
        }
    }
}

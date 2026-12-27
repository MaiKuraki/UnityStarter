using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class UIServicePreloadTests
    {
        private sealed class ConfigAcquirePlan
        {
            public bool Gate;
            public bool IgnoreCancellation;
            public bool GateAllCalls;
            public Exception ThrowOnCall;
            public bool NullAsset;
            public int CallCount;
            public UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>> GateSource;
        }

        private sealed class PrefabAcquirePlan
        {
            public bool Gate;
            public bool IgnoreCancellation;
            public Exception ThrowOnCall;
            public bool NullAsset;
            public UniTaskCompletionSource<IUIAssetLease<GameObject>> GateSource;
        }

        private sealed class PreloadFakeProvider : IUIWindowAssetProvider
        {
            public readonly Dictionary<string, UIWindowConfiguration> Configs =
                new Dictionary<string, UIWindowConfiguration>(StringComparer.Ordinal);
            public readonly Dictionary<string, GameObject> PrefabsByLocation =
                new Dictionary<string, GameObject>(StringComparer.Ordinal);
            public readonly Dictionary<string, ConfigAcquirePlan> ConfigPlans =
                new Dictionary<string, ConfigAcquirePlan>(StringComparer.Ordinal);
            public readonly Dictionary<string, PrefabAcquirePlan> PrefabPlans =
                new Dictionary<string, PrefabAcquirePlan>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> ConfigAcquireCounts =
                new Dictionary<string, int>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> PrefabAcquireCounts =
                new Dictionary<string, int>(StringComparer.Ordinal);
            public readonly List<UIAssetLoadContext> ConfigContexts = new List<UIAssetLoadContext>();
            public readonly List<UIAssetLoadContext> PrefabContexts = new List<UIAssetLoadContext>();
            public readonly List<UIAssetReference> PrefabReferences = new List<UIAssetReference>();
            public readonly List<CancellationToken> ConfigTokens = new List<CancellationToken>();
            public readonly List<TestAssetLease<UIWindowConfiguration>> IssuedConfigLeases =
                new List<TestAssetLease<UIWindowConfiguration>>();
            public readonly List<TestAssetLease<GameObject>> IssuedPrefabLeases =
                new List<TestAssetLease<GameObject>>();

            private readonly List<UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>>> _configGates =
                new List<UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>>>();
            private readonly List<UniTaskCompletionSource<IUIAssetLease<GameObject>>> _prefabGates =
                new List<UniTaskCompletionSource<IUIAssetLease<GameObject>>>();

            public UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>> CreateConfigGate()
            {
                var source = new UniTaskCompletionSource<IUIAssetLease<UIWindowConfiguration>>();
                _configGates.Add(source);
                return source;
            }

            public UniTaskCompletionSource<IUIAssetLease<GameObject>> CreatePrefabGate()
            {
                var source = new UniTaskCompletionSource<IUIAssetLease<GameObject>>();
                _prefabGates.Add(source);
                return source;
            }

            public void CancelAllPendingGates()
            {
                for (int i = 0; i < _configGates.Count; i++)
                {
                    _configGates[i].TrySetCanceled();
                }

                for (int i = 0; i < _prefabGates.Count; i++)
                {
                    _prefabGates[i].TrySetCanceled();
                }

                _configGates.Clear();
                _prefabGates.Clear();
            }

            public int ConfigAcquireCount(string windowId)
            {
                return ConfigAcquireCounts.TryGetValue(windowId, out int count) ? count : 0;
            }

            public int PrefabAcquireCount(string location)
            {
                return PrefabAcquireCounts.TryGetValue(location, out int count) ? count : 0;
            }

            public UniTask<IUIAssetLease<UIWindowConfiguration>> AcquireConfigurationAsync(
                string windowId,
                UIAssetLoadContext context,
                CancellationToken cancellationToken)
            {
                ConfigAcquireCounts.TryGetValue(windowId, out int count);
                ConfigAcquireCounts[windowId] = count + 1;
                ConfigContexts.Add(context);
                ConfigTokens.Add(cancellationToken);

                ConfigPlans.TryGetValue(windowId, out ConfigAcquirePlan plan);
                if (plan != null)
                {
                    plan.CallCount++;
                    if (plan.ThrowOnCall != null)
                    {
                        throw plan.ThrowOnCall;
                    }

                    if (plan.Gate && (plan.GateAllCalls || plan.CallCount == 1))
                    {
                        return plan.IgnoreCancellation
                            ? plan.GateSource.Task
                            : plan.GateSource.Task.AttachExternalCancellation(cancellationToken);
                    }
                }

                Configs.TryGetValue(windowId, out UIWindowConfiguration config);
                var lease = new TestAssetLease<UIWindowConfiguration>(
                    plan != null && plan.NullAsset ? null : config);
                IssuedConfigLeases.Add(lease);
                return UniTask.FromResult<IUIAssetLease<UIWindowConfiguration>>(lease);
            }

            public UniTask<IUIAssetLease<GameObject>> AcquirePrefabAsync(
                UIAssetReference reference,
                UIAssetLoadContext context,
                CancellationToken cancellationToken)
            {
                string location = reference.Location;
                PrefabAcquireCounts.TryGetValue(location, out int count);
                PrefabAcquireCounts[location] = count + 1;
                PrefabContexts.Add(context);
                PrefabReferences.Add(reference);

                PrefabPlans.TryGetValue(location, out PrefabAcquirePlan plan);
                if (plan != null)
                {
                    if (plan.ThrowOnCall != null)
                    {
                        throw plan.ThrowOnCall;
                    }

                    if (plan.Gate)
                    {
                        return plan.IgnoreCancellation
                            ? plan.GateSource.Task
                            : plan.GateSource.Task.AttachExternalCancellation(cancellationToken);
                    }
                }

                PrefabsByLocation.TryGetValue(location, out GameObject prefab);
                var lease = new TestAssetLease<GameObject>(
                    plan != null && plan.NullAsset ? null : prefab);
                IssuedPrefabLeases.Add(lease);
                return UniTask.FromResult<IUIAssetLease<GameObject>>(lease);
            }
        }

        private readonly List<UIService> _services = new List<UIService>(8);
        private readonly List<PreloadFakeProvider> _providers = new List<PreloadFakeProvider>(8);
        private UIRuntimeTestFixture _fixture;

        [SetUp]
        public void SetUp()
        {
            _fixture = new UIRuntimeTestFixture();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _providers.Count; i++)
            {
                _providers[i].CancelAllPendingGates();
            }

            for (int i = _services.Count - 1; i >= 0; i--)
            {
                _services[i]?.Dispose();
            }

            _services.Clear();
            _providers.Clear();
            _fixture?.Dispose();
        }

        [Test]
        public void MaxPreloadedWindows_DefaultAndRangeValidation()
        {
            Assert.AreEqual(8, new UIServiceOptions().MaxPreloadedWindows);

            new UIService(_fixture.Root, null, new UIServiceOptions { MaxPreloadedWindows = 0 }).Dispose();
            new UIService(_fixture.Root, null, new UIServiceOptions { MaxPreloadedWindows = 64 }).Dispose();

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _ = new UIService(_fixture.Root, null, new UIServiceOptions { MaxPreloadedWindows = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _ = new UIService(_fixture.Root, null, new UIServiceOptions { MaxPreloadedWindows = 65 }));
        }

        [Test]
        public void PreloadDisabledByZeroCapacity_ThrowsWithoutCallingProvider()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "DisabledWindow";
            provider.Configs[id] = _fixture.CreateDirectConfiguration(id);
            UIService service = NewService(provider, maxPreloaded: 0);

            Assert.Throws<InvalidOperationException>(() => { _ = service.PreloadWindowAsync(id); });
            Assert.AreEqual(0, provider.ConfigAcquireCount(id));
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);
            service.ReleasePreload(id);
        }

        [Test]
        public async Task Preload_InvalidArgumentsMissingProviderAndNonMainThread_AreRejectedSynchronously()
        {
            PreloadFakeProvider provider = NewProvider();
            UIService service = NewService(provider);

            Assert.Throws<ArgumentException>(() => { _ = service.PreloadWindowAsync(null); });
            Assert.Throws<ArgumentException>(() => { _ = service.PreloadWindowAsync(""); });
            Assert.Throws<ArgumentException>(() => { _ = service.PreloadWindowAsync("   "); });

            UIService noProviderService = new UIService(_fixture.Root);
            _services.Add(noProviderService);
            Assert.Throws<InvalidOperationException>(() =>
                { _ = noProviderService.PreloadWindowAsync("NoProviderWindow"); });

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            Assert.Catch<OperationCanceledException>(() =>
                service.PreloadWindowAsync("CanceledTokenWindow", cts.Token).GetAwaiter().GetResult());

            Assert.IsFalse(service.IsPreloaded(null));
            Assert.IsFalse(service.IsPreloaded(""));
            service.ReleasePreload(null);
            service.ReleasePreload("");
            Assert.AreEqual(0, service.PreloadedWindowCount);

            int[] workerCounts = await Task.Run(() =>
            {
                int invalid = 0;
                int other = 0;
                Action[] calls =
                {
                    () => service.PreloadWindowAsync("WorkerCall"),
                    () => service.IsPreloaded("WorkerCall"),
                    () => service.ReleasePreload("WorkerCall"),
                    () => { _ = service.PreloadedWindowCount; },
                };
                foreach (Action call in calls)
                {
                    try
                    {
                        call();
                        other++;
                    }
                    catch (InvalidOperationException)
                    {
                        invalid++;
                    }
                    catch
                    {
                        other++;
                    }
                }

                return new[] { invalid, other };
            });

            Assert.AreEqual(4, workerCounts[0]);
            Assert.AreEqual(0, workerCounts[1]);
            Assert.AreEqual(0, TotalConfigAcquires(provider));
        }

        [Test]
        public void IUIService_PreloadContractShape_AndProviderInterfaceUnchanged()
        {
            PropertyInfo countProperty = typeof(IUIService).GetProperty("PreloadedWindowCount");
            Assert.IsNotNull(countProperty);
            Assert.AreEqual(typeof(int), countProperty.PropertyType);

            MethodInfo preload = typeof(IUIService).GetMethod("PreloadWindowAsync", new[]
            {
                typeof(string), typeof(CancellationToken)
            });
            Assert.IsNotNull(preload);
            Assert.AreEqual(typeof(UniTask), preload.ReturnType);

            MethodInfo release = typeof(IUIService).GetMethod("ReleasePreload", new[] { typeof(string) });
            Assert.IsNotNull(release);
            Assert.AreEqual(typeof(void), release.ReturnType);

            MethodInfo isPreloaded = typeof(IUIService).GetMethod("IsPreloaded", new[] { typeof(string) });
            Assert.IsNotNull(isPreloaded);
            Assert.AreEqual(typeof(bool), isPreloaded.ReturnType);

            Assert.AreEqual(2, typeof(IUIWindowAssetProvider).GetMethods().Length);

            IUIService viaInterface = NewService(NewProvider());
            Assert.AreEqual(0, viaInterface.PreloadedWindowCount);
            Assert.IsFalse(viaInterface.IsPreloaded("Anything"));
        }

        [Test]
        public async Task Preload_AddressConfiguration_AcquiresConfigAndPrefabWithOpenEquivalentContext()
        {
            var defaultContext = new UIAssetLoadContext(
                "DefCfgBucket", "DefCfgTag", "DefCfgOwner",
                "DefPrefabBucket", "DefPrefabTag", "DefPrefabOwner");
            var rootContext = new UIAssetLoadContext(
                "RootCfgBucket", null, "RootCfgOwner",
                null, "RootPrefabTag", null);

            var rootGo = new GameObject("PreloadCtxRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                rootGo.SetActive(false);
                UIRoot root = rootGo.AddComponent<UIRoot>();
                UIAssetContextProvider contextProvider = rootGo.AddComponent<UIAssetContextProvider>();
                TestReflection.SetField(contextProvider, "useEmbeddedSnapshot", true);
                TestReflection.SetField(contextProvider, "snapshotConfigBucket", rootContext.ConfigBucket);
                TestReflection.SetField(contextProvider, "snapshotConfigTag", rootContext.ConfigTag);
                TestReflection.SetField(contextProvider, "snapshotConfigOwner", rootContext.ConfigOwner);
                TestReflection.SetField(contextProvider, "snapshotPrefabBucket", rootContext.PrefabBucket);
                TestReflection.SetField(contextProvider, "snapshotPrefabTag", rootContext.PrefabTag);
                TestReflection.SetField(contextProvider, "snapshotPrefabOwner", rootContext.PrefabOwner);
                var layerGo = new GameObject("PreloadCtxLayer", typeof(RectTransform), typeof(Canvas));
                layerGo.transform.SetParent(rootGo.transform, false);
                UILayer layer = layerGo.AddComponent<UILayer>();
                TestReflection.SetField(layer, "configuration", _fixture.LayerConfiguration);
                TestReflection.SetField(root, "rootCanvas", rootGo.GetComponent<Canvas>());
                TestReflection.SetField(root, "layerList", new List<UILayer> { layer });
                rootGo.SetActive(true);

                string id = "ContextWindow";
                PreloadFakeProvider preloadProvider = NewProvider();
                UIWindowConfiguration config = RegisterAddressWindow(preloadProvider, id);
                string location = config.EffectiveAssetReference.Location;

                UIService preloadService = NewService(
                    preloadProvider,
                    options: new UIServiceOptions
                    {
                        MaxPreloadedWindows = 4,
                        DefaultAssetLoadContext = defaultContext,
                    },
                    root: root);

                await AwaitWithTimeoutAsync(preloadService.PreloadWindowAsync(id));

                Assert.IsTrue(preloadService.IsPreloaded(id));
                Assert.AreEqual(1, preloadService.PreloadedWindowCount);
                Assert.AreEqual(1, preloadProvider.ConfigAcquireCount(id));
                Assert.AreEqual(1, preloadProvider.PrefabAcquireCount(location));
                Assert.AreEqual(config.EffectiveAssetReference.Location,
                    preloadProvider.PrefabReferences[0].Location);

                PreloadFakeProvider openProvider = NewProvider();
                UIWindowConfiguration openConfig = _fixture.CreateAddressConfiguration(id);
                openProvider.Configs[id] = openConfig;
                openProvider.PrefabsByLocation[openConfig.EffectiveAssetReference.Location] =
                    _fixture.CreateWindowPrefab(id);

                UIService openService = new UIService(root, openProvider, new UIServiceOptions
                {
                    DefaultAssetLoadContext = defaultContext,
                });
                try
                {
                    UIWindow opened = await AwaitWithTimeoutAsync(openService.OpenAsync(id));
                    Assert.IsNotNull(opened);
                    UIAssetLoadContext preloadCtx = preloadProvider.ConfigContexts[0];
                    UIAssetLoadContext openCtx = openProvider.ConfigContexts[0];
                    Assert.AreEqual(openCtx.ConfigBucket, preloadCtx.ConfigBucket);
                    Assert.AreEqual(openCtx.ConfigTag, preloadCtx.ConfigTag);
                    Assert.AreEqual(openCtx.ConfigOwner, preloadCtx.ConfigOwner);
                    Assert.AreEqual(openCtx.PrefabBucket, preloadCtx.PrefabBucket);
                    Assert.AreEqual(openCtx.PrefabTag, preloadCtx.PrefabTag);
                    Assert.AreEqual(openCtx.PrefabOwner, preloadCtx.PrefabOwner);
                    Assert.AreEqual("RootCfgBucket", preloadCtx.ConfigBucket);
                    Assert.AreEqual("DefCfgTag", preloadCtx.ConfigTag);
                    Assert.AreEqual("RootCfgOwner", preloadCtx.ConfigOwner);
                    Assert.AreEqual("DefPrefabBucket", preloadCtx.PrefabBucket);
                    Assert.AreEqual("RootPrefabTag", preloadCtx.PrefabTag);
                    Assert.AreEqual("DefPrefabOwner", preloadCtx.PrefabOwner);
                }
                finally
                {
                    openService.Dispose();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rootGo);
            }
        }

        [Test]
        public async Task Preload_PrefabReferenceConfiguration_SkipsPrefabAcquire()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "DirectRefPreload";
            UIWindowConfiguration config = _fixture.CreateDirectConfiguration(id);
            provider.Configs[id] = config;
            UIService service = NewService(provider);

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));

            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.AreEqual(0, TotalPrefabAcquires(provider));
            Assert.AreEqual(1, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_DuplicateAndConcurrentCalls_AcquireOnceAndAllCallersSucceed()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "SharedPreload";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            string location = config.EffectiveAssetReference.Location;
            var plan = new ConfigAcquirePlan
            {
                Gate = true,
                GateAllCalls = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id] = plan;
            UIService service = NewService(provider);

            Task<Exception> c1 = CaptureAsync(service.PreloadWindowAsync(id));
            Task<Exception> c2 = CaptureAsync(service.PreloadWindowAsync(id));
            Task<Exception> c3 = CaptureAsync(service.PreloadWindowAsync(id));

            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.AreEqual(1, service.PreloadedWindowCount);
            Assert.IsFalse(service.IsPreloaded(id), "In-flight preload must not report IsPreloaded before all leases are held.");

            plan.Gate = false;
            var configLease = new TestAssetLease<UIWindowConfiguration>(config);
            plan.GateSource.TrySetResult(configLease);

            Assert.IsNull(await AwaitWithTimeoutAsyncTask(c1));
            Assert.IsNull(await AwaitWithTimeoutAsyncTask(c2));
            Assert.IsNull(await AwaitWithTimeoutAsyncTask(c3));

            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(1, service.PreloadedWindowCount);
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.AreEqual(1, provider.PrefabAcquireCount(location));

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.AreEqual(1, provider.PrefabAcquireCount(location));
            Assert.AreEqual(0, configLease.DisposeCount);
        }

        [Test]
        public async Task Preload_FifoEvictsOldestAtCapacity_AndQueriesNeverRefreshOrder()
        {
            PreloadFakeProvider provider = NewProvider();
            UIService service = NewService(provider, maxPreloaded: 3);

            var ids = new[] { "FifoA", "FifoB", "FifoC", "FifoD", "FifoE" };
            var locations = new string[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                locations[i] = RegisterAddressWindow(provider, ids[i]).EffectiveAssetReference.Location;
            }

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(ids[0]));
            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(ids[1]));
            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(ids[2]));

            Assert.IsTrue(service.IsPreloaded(ids[0]));
            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(ids[1]));
            Assert.AreEqual(1, provider.ConfigAcquireCount(ids[1]));

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(ids[3]));

            Assert.AreEqual(3, service.PreloadedWindowCount);
            Assert.IsFalse(service.IsPreloaded(ids[0]), "Oldest inserted key A must be evicted first despite queries on A and B.");
            Assert.IsTrue(service.IsPreloaded(ids[1]));
            Assert.IsTrue(service.IsPreloaded(ids[2]));
            Assert.IsTrue(service.IsPreloaded(ids[3]));

            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(1, provider.IssuedPrefabLeases[0].DisposeCount);
            for (int i = 1; i <= 2; i++)
            {
                Assert.AreEqual(0, provider.IssuedConfigLeases[i].DisposeCount, "Surviving config lease " + i + " must not be disposed.");
                Assert.AreEqual(0, provider.IssuedPrefabLeases[i].DisposeCount, "Surviving prefab lease " + i + " must not be disposed.");
            }

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(ids[4]));

            Assert.IsFalse(service.IsPreloaded(ids[1]), "Next FIFO victim must be B, not C (C was never queried).");
            Assert.IsTrue(service.IsPreloaded(ids[2]));
            Assert.IsTrue(service.IsPreloaded(ids[3]));
            Assert.IsTrue(service.IsPreloaded(ids[4]));
            Assert.AreEqual(1, provider.IssuedConfigLeases[1].DisposeCount);
            Assert.AreEqual(1, provider.IssuedPrefabLeases[1].DisposeCount);
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount, "Already evicted lease must never be disposed a second time.");
            Assert.AreEqual(3, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_ReleasePreload_IsIdempotentAndAllowsCleanRePreload()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "ReleaseTarget";
            RegisterAddressWindow(provider, id);
            UIService service = NewService(provider);

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));
            Assert.IsTrue(service.IsPreloaded(id));
            TestAssetLease<UIWindowConfiguration> cfg1 = provider.IssuedConfigLeases[0];
            TestAssetLease<GameObject> pref1 = provider.IssuedPrefabLeases[0];

            service.ReleasePreload(id);
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);
            Assert.AreEqual(1, cfg1.DisposeCount);
            Assert.AreEqual(1, pref1.DisposeCount);

            service.ReleasePreload(id);
            service.ReleasePreload("NeverPreloaded");
            Assert.AreEqual(1, cfg1.DisposeCount);
            Assert.AreEqual(1, pref1.DisposeCount);

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));
            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(2, provider.ConfigAcquireCount(id));
            Assert.AreEqual(1, cfg1.DisposeCount);
            Assert.AreEqual(0, provider.IssuedConfigLeases[1].DisposeCount);
        }

        [Test]
        public async Task Preload_PrefabAcquireFailure_ReleasesConfigLeaseOnceAndAllowsRetry()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "FlakyWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            string location = config.EffectiveAssetReference.Location;
            var failure = new InvalidOperationException("Injected prefab failure.");
            provider.PrefabPlans[location] = new PrefabAcquirePlan { ThrowOnCall = failure };
            UIService service = NewService(provider);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            Exception error = await AwaitWithTimeoutAsyncTask(CaptureAsync(service.PreloadWindowAsync(id)));

            Assert.AreSame(failure, error);
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(ownerThread, provider.IssuedConfigLeases[0].DisposeThreadId);
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);

            service.ReleasePreload(id);
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);

            provider.PrefabPlans.Remove(location);
            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));
            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(2, provider.ConfigAcquireCount(id));
            Assert.AreEqual(2, provider.PrefabAcquireCount(location));
            Assert.AreEqual(0, provider.IssuedConfigLeases[1].DisposeCount);
            Assert.AreEqual(0, provider.IssuedPrefabLeases[0].DisposeCount);
        }

        [Test]
        public async Task Preload_PrefabLeaseWithNullAsset_FailsAndReleasesBothLeasesOnce()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "NullPrefabAsset";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            string location = config.EffectiveAssetReference.Location;
            provider.PrefabPlans[location] = new PrefabAcquirePlan { NullAsset = true };
            UIService service = NewService(provider);

            Exception error = await AwaitWithTimeoutAsyncTask(CaptureAsync(service.PreloadWindowAsync(id)));

            Assert.IsInstanceOf<InvalidOperationException>(error);
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(1, provider.IssuedPrefabLeases[0].DisposeCount);
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_InvalidConfiguration_DoesNotAcquirePrefabAndReleasesConfigLeaseOnce()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "MismatchConfig";
            UIWindowConfiguration otherConfig = _fixture.CreateAddressConfiguration("DifferentId");
            provider.Configs[id] = otherConfig;
            UIService service = NewService(provider);

            Exception mismatchError = await AwaitWithTimeoutAsyncTask(CaptureAsync(service.PreloadWindowAsync(id)));
            Assert.IsInstanceOf<InvalidOperationException>(mismatchError);
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(0, TotalPrefabAcquires(provider));
            Assert.AreEqual(0, service.PreloadedWindowCount);

            provider.ConfigPlans[id] = new ConfigAcquirePlan { NullAsset = true };
            Exception nullError = await AwaitWithTimeoutAsyncTask(CaptureAsync(service.PreloadWindowAsync(id)));
            Assert.IsInstanceOf<InvalidOperationException>(nullError);
            Assert.AreEqual(1, provider.IssuedConfigLeases[1].DisposeCount);
            Assert.AreEqual(0, TotalPrefabAcquires(provider));
            Assert.AreEqual(0, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_ConfigAcquireFailure_LeavesNoStateAndCanRetry()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "ConfigFailWindow";
            RegisterAddressWindow(provider, id);
            var failure = new InvalidOperationException("Injected config failure.");
            provider.ConfigPlans[id] = new ConfigAcquirePlan { ThrowOnCall = failure };
            UIService service = NewService(provider);

            Exception error = await AwaitWithTimeoutAsyncTask(CaptureAsync(service.PreloadWindowAsync(id)));

            Assert.AreSame(failure, error);
            Assert.AreEqual(0, provider.IssuedConfigLeases.Count);
            Assert.AreEqual(0, TotalPrefabAcquires(provider));
            Assert.AreEqual(0, service.PreloadedWindowCount);
            Assert.IsFalse(service.IsPreloaded(id));

            provider.ConfigPlans.Remove(id);
            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));
            Assert.IsTrue(service.IsPreloaded(id));
        }

        [Test]
        public async Task Preload_ReleaseDuringInflight_IgnoringCancellation_LateLeaseDisposedOnMainThread()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "LateConfigWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            var plan = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id] = plan;
            UIService service = NewService(provider);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            Task<Exception> caller = CaptureAsync(service.PreloadWindowAsync(id));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));

            service.ReleasePreload(id);
            Exception cancel = await AwaitWithTimeoutAsyncTask(caller);

            Assert.IsInstanceOf<OperationCanceledException>(cancel,
                "ReleasePreload must complete waiting callers immediately without waiting for a cancellation-ignoring provider.");
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);

            var lateLease = new TestAssetLease<UIWindowConfiguration>(config);
            await Task.Run(() => plan.GateSource.TrySetResult(lateLease));
            await PumpUntilAsync(() => lateLease.DisposeCount > 0);

            Assert.AreEqual(1, lateLease.DisposeCount);
            Assert.AreEqual(ownerThread, lateLease.DisposeThreadId);
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_ReleaseDuringInflightPrefabStep_CancelsWaiterAndDisposesBothLeasesOnce()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "LatePrefabWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            string location = config.EffectiveAssetReference.Location;
            var prefabPlan = new PrefabAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateSource = provider.CreatePrefabGate(),
            };
            provider.PrefabPlans[location] = prefabPlan;
            UIService service = NewService(provider);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            Task<Exception> caller = CaptureAsync(service.PreloadWindowAsync(id));
            Assert.AreEqual(1, provider.PrefabAcquireCount(location));
            Assert.AreEqual(1, provider.IssuedConfigLeases.Count);
            TestAssetLease<UIWindowConfiguration> cfgLease = provider.IssuedConfigLeases[0];
            Assert.AreEqual(0, cfgLease.DisposeCount);

            service.ReleasePreload(id);
            Exception cancel = await AwaitWithTimeoutAsyncTask(caller);

            Assert.IsInstanceOf<OperationCanceledException>(cancel);
            Assert.AreEqual(1, cfgLease.DisposeCount, "Already acquired config lease must be released synchronously on release.");
            Assert.AreEqual(ownerThread, cfgLease.DisposeThreadId);
            Assert.IsFalse(service.IsPreloaded(id));

            var latePrefabLease = new TestAssetLease<GameObject>(_fixture.CreateWindowPrefab("LatePrefabObj"));
            await Task.Run(() => prefabPlan.GateSource.TrySetResult(latePrefabLease));
            await PumpUntilAsync(() => latePrefabLease.DisposeCount > 0);

            Assert.AreEqual(1, latePrefabLease.DisposeCount);
            Assert.AreEqual(ownerThread, latePrefabLease.DisposeThreadId);
            Assert.AreEqual(1, cfgLease.DisposeCount, "Config lease must not be disposed twice after late prefab return.");
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_InFlightConcurrencyHardCap_PreventsUnboundedChurnAfterRelease()
        {
            PreloadFakeProvider provider = NewProvider();
            string id1 = "InflightCap1";
            string id2 = "InflightCap2";
            string id3 = "InflightCap3";
            UIWindowConfiguration c1 = RegisterAddressWindow(provider, id1);
            UIWindowConfiguration c2 = RegisterAddressWindow(provider, id2);
            RegisterAddressWindow(provider, id3);

            var plan1 = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateAllCalls = true,
                GateSource = provider.CreateConfigGate(),
            };
            var plan2 = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateAllCalls = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id1] = plan1;
            provider.ConfigPlans[id2] = plan2;
            UIService service = NewService(provider, maxPreloaded: 2);

            Task<Exception> w1 = CaptureAsync(service.PreloadWindowAsync(id1));
            Task<Exception> w2 = CaptureAsync(service.PreloadWindowAsync(id2));
            Assert.AreEqual(2, service.PreloadedWindowCount);

            service.ReleasePreload(id1);
            service.ReleasePreload(id2);
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(w1));
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(w2));
            Assert.AreEqual(0, service.PreloadedWindowCount, "Released entries vacate resident slots immediately.");

            Assert.Throws<InvalidOperationException>(() => { _ = service.PreloadWindowAsync(id3); });
            Assert.AreEqual(0, provider.ConfigAcquireCount(id3),
                "New preload must be rejected while all MaxPreloadedWindows acquisitions are still in flight.");

            var late1 = new TestAssetLease<UIWindowConfiguration>(c1);
            await Task.Run(() => plan1.GateSource.TrySetResult(late1));
            await PumpUntilAsync(() => late1.DisposeCount > 0);
            Assert.AreEqual(1, late1.DisposeCount);

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id3));
            Assert.IsTrue(service.IsPreloaded(id3));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id3));

            var late2 = new TestAssetLease<UIWindowConfiguration>(c2);
            await Task.Run(() => plan2.GateSource.TrySetResult(late2));
            await PumpUntilAsync(() => late2.DisposeCount > 0);
            Assert.AreEqual(1, late2.DisposeCount);
            Assert.IsTrue(service.IsPreloaded(id3), "Late completion of a released entry must never evict or disturb current residents.");
        }

        [Test]
        public async Task Preload_FifoEvictionOfInflightEntry_CancelsAndDisposesLateLease()
        {
            PreloadFakeProvider provider = NewProvider();
            string id1 = "EvictInflight1";
            string id2 = "EvictInflightReady";
            string id3 = "EvictInflightNew";
            UIWindowConfiguration c1 = RegisterAddressWindow(provider, id1);
            RegisterAddressWindow(provider, id2);
            RegisterAddressWindow(provider, id3);
            var plan1 = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id1] = plan1;
            UIService service = NewService(provider, maxPreloaded: 2);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            Task<Exception> pending1 = CaptureAsync(service.PreloadWindowAsync(id1));
            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id2));
            Assert.AreEqual(2, service.PreloadedWindowCount);

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id3));

            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(pending1));
            Assert.IsTrue(service.IsPreloaded(id2));
            Assert.IsTrue(service.IsPreloaded(id3));
            Assert.IsFalse(service.IsPreloaded(id1));
            Assert.AreEqual(2, service.PreloadedWindowCount);

            var late1 = new TestAssetLease<UIWindowConfiguration>(c1);
            await Task.Run(() => plan1.GateSource.TrySetResult(late1));
            await PumpUntilAsync(() => late1.DisposeCount > 0);

            Assert.AreEqual(1, late1.DisposeCount);
            Assert.AreEqual(ownerThread, late1.DisposeThreadId);
            Assert.IsTrue(service.IsPreloaded(id2));
            Assert.IsTrue(service.IsPreloaded(id3));
            Assert.IsFalse(service.IsPreloaded(id1));
            Assert.AreEqual(2, service.PreloadedWindowCount);
        }

        [Test]
        public async Task Preload_Shutdown_CancelsInflightPreloadsBlocksNewOnesAndDrainsToCompletion()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "ShutdownDrainWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            var plan = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id] = plan;
            UIService service = NewService(provider);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            Task<Exception> caller = CaptureAsync(service.PreloadWindowAsync(id));
            UniTask shutdown = service.ShutdownAsync(UIShutdownMode.Immediate);

            Assert.IsTrue(service.IsDisposed,
                "Immediate shutdown disposes UIService synchronously before awaiting provider drain.");
            Assert.AreEqual(UniTaskStatus.Pending, shutdown.Status,
                "Shutdown task must stay pending until the cancellation-ignoring preload acquisition drains.");
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(caller));
            Assert.Throws<ObjectDisposedException>(() => { _ = service.PreloadWindowAsync("AfterShutdown"); });
            Assert.IsTrue(service.IsDisposed, "Immediate shutdown disposes UIService before waiting for provider drain.");

            var lateLease = new TestAssetLease<UIWindowConfiguration>(config);
            await Task.Run(() => plan.GateSource.TrySetResult(lateLease));
            await AwaitWithTimeoutAsync(shutdown);

            Assert.AreEqual(1, lateLease.DisposeCount);
            Assert.AreEqual(ownerThread, lateLease.DisposeThreadId);
            Assert.IsFalse(service.IsShuttingDown);
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(0, service.PreloadedWindowCount);
        }

        [Test]
        public async Task EvictionCannotOverbookCapacityWhenLeaseStartsAnotherPreload()
        {
            PreloadFakeProvider provider = NewProvider();
            RegisterAddressWindow(provider, "A");
            RegisterAddressWindow(provider, "B");
            RegisterAddressWindow(provider, "C");
            var gate = provider.CreateConfigGate();
            provider.ConfigPlans["C"] = new ConfigAcquirePlan { Gate = true, GateSource = gate };
            UIService service = NewService(provider, maxPreloaded: 1);
            await service.PreloadWindowAsync("A");
            Task<Exception> nested = null;
            provider.IssuedConfigLeases[0].OnDispose = () => nested = CaptureAsync(service.PreloadWindowAsync("C"));

            Assert.Throws<InvalidOperationException>(() => service.PreloadWindowAsync("B"));
            Assert.AreEqual(1, service.PreloadedWindowCount);
            Assert.AreEqual(0, provider.ConfigAcquireCount("B"));
            Assert.AreEqual(1, provider.ConfigAcquireCount("C"));
            service.ReleasePreload("C");
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(nested));
        }

        [TestCase(UIShutdownMode.Animated)]
        [TestCase(UIShutdownMode.Immediate)]
        public async Task ShutdownSharesOneDeadlineAcrossHungWindowsAndPreloads(UIShutdownMode mode)
        {
            PreloadFakeProvider provider = NewProvider();
            string[] ids = { "First", "Second", "Preload" };
            foreach (string id in ids)
            {
                RegisterAddressWindow(provider, id);
                provider.ConfigPlans[id] = new ConfigAcquirePlan
                {
                    Gate = true, IgnoreCancellation = true, GateSource = provider.CreateConfigGate(),
                };
            }

            UIService service = NewService(provider, drainSeconds: 1);
            Task<Exception> first = CaptureAsync(service.OpenAsync(ids[0]).AsUniTask());
            Task<Exception> second = CaptureAsync(service.OpenAsync(ids[1]).AsUniTask());
            Task<Exception> preload = CaptureAsync(service.PreloadWindowAsync(ids[2]));

            await AwaitWithTimeoutAsync(service.ShutdownAsync(mode), timeoutMs: 2500);
            Assert.IsTrue(service.IsDisposed);
            foreach (var pending in new[] { first, second, preload })
            {
                Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(pending));
            }

            int thread = Thread.CurrentThread.ManagedThreadId;
            foreach (string id in ids)
            {
                var late = new TestAssetLease<UIWindowConfiguration>(provider.Configs[id]);
                Assert.IsTrue(provider.ConfigPlans[id].GateSource.TrySetResult(late));
                await PumpUntilAsync(() => late.DisposeCount > 0, maxFrames: 120);
                Assert.AreEqual(1, late.DisposeCount);
                Assert.AreEqual(thread, late.DisposeThreadId);
            }
        }

        [Test]
        public async Task Preload_ShutdownDrainBoundTimeout_AbandonsWaitAndLateLeaseStillReleasedOnMainThread()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "DrainTimeoutWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            var plan = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id] = plan;
            UIService service = NewService(provider, drainSeconds: 1);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            Task<Exception> caller = CaptureAsync(service.PreloadWindowAsync(id));
            UniTask shutdown = service.ShutdownAsync(UIShutdownMode.Immediate);
            await AwaitWithTimeoutAsync(shutdown, timeoutMs: 8000);
            Assert.IsTrue(service.IsDisposed);
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(caller));
            Assert.AreEqual(UniTaskStatus.Pending, plan.GateSource.Task.Status,
                "Test gate must still be uncompleted when shutdown abandons drain.");

            var lateLease = new TestAssetLease<UIWindowConfiguration>(config);
            await Task.Run(() => plan.GateSource.TrySetResult(lateLease));
            await PumpUntilAsync(() => lateLease.DisposeCount > 0, maxFrames: 120);

            Assert.AreEqual(1, lateLease.DisposeCount);
            Assert.AreEqual(ownerThread, lateLease.DisposeThreadId);
        }

        [Test]
        public async Task Preload_Dispose_IsIdempotentAndReleasesReadyImmediatelyAndLateLeasesOnReturn()
        {
            PreloadFakeProvider provider = NewProvider();
            string readyId = "DisposeReadyWindow";
            string pendingId = "DisposePendingWindow";
            RegisterAddressWindow(provider, readyId);
            UIWindowConfiguration pendingConfig = RegisterAddressWindow(provider, pendingId);
            var pendingPlan = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[pendingId] = pendingPlan;
            UIService service = NewService(provider);
            int ownerThread = Thread.CurrentThread.ManagedThreadId;

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(readyId));
            Task<Exception> pendingCaller = CaptureAsync(service.PreloadWindowAsync(pendingId));
            Assert.AreEqual(2, service.PreloadedWindowCount);

            service.Dispose();
            service.Dispose();

            Assert.IsTrue(service.IsDisposed);
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(1, provider.IssuedPrefabLeases[0].DisposeCount);
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(pendingCaller));
            Assert.IsFalse(service.IsPreloaded(readyId));
            Assert.AreEqual(0, service.PreloadedWindowCount);
            service.ReleasePreload(readyId);

            var lateLease = new TestAssetLease<UIWindowConfiguration>(pendingConfig);
            await Task.Run(() => pendingPlan.GateSource.TrySetResult(lateLease));
            await PumpUntilAsync(() => lateLease.DisposeCount > 0);

            Assert.AreEqual(1, lateLease.DisposeCount);
            Assert.AreEqual(ownerThread, lateLease.DisposeThreadId);
        }

        [Test]
        public async Task Preload_CallerCancellationOnlyCancelsOwnWaitAndKeepsSharedWarmResult()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "SharedCancelWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            var plan = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = false,
                GateAllCalls = true,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id] = plan;
            UIService service = NewService(provider);

            using var callerCts = new CancellationTokenSource();
            Task<Exception> callerA = CaptureAsync(service.PreloadWindowAsync(id, callerCts.Token));
            Task<Exception> callerB = CaptureAsync(service.PreloadWindowAsync(id, CancellationToken.None));

            callerCts.Cancel();
            Exception cancelA = await AwaitWithTimeoutAsyncTask(callerA);

            Assert.IsInstanceOf<OperationCanceledException>(cancelA);
            Assert.IsFalse(provider.ConfigTokens[0].IsCancellationRequested,
                "Caller token cancellation must never cancel the shared preload acquisition token.");
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.IsFalse(IsTaskCompleted(callerB));

            plan.Gate = false;
            var lease = new TestAssetLease<UIWindowConfiguration>(config);
            plan.GateSource.TrySetResult(lease);

            Assert.IsNull(await AwaitWithTimeoutAsyncTask(callerB));
            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.AreEqual(0, lease.DisposeCount);
        }

        [Test]
        public async Task Preload_AndOpenAsync_HoldIndependentLeasesThatReleaseIndependently()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "CoexistWindow";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            string location = config.EffectiveAssetReference.Location;
            UIService service = NewService(provider);

            await AwaitWithTimeoutAsync(service.PreloadWindowAsync(id));
            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));
            Assert.AreEqual(1, provider.PrefabAcquireCount(location));

            UIWindow window = await AwaitWithTimeoutAsync(service.OpenAsync(id));
            Assert.IsNotNull(window);
            Assert.AreEqual(UIWindowState.Open, window.State);
            Assert.AreEqual(2, provider.ConfigAcquireCount(id),
                "OpenAsync must run its own provider Acquire rather than adopting or reusing the preload lease.");
            Assert.AreEqual(2, provider.PrefabAcquireCount(location));

            Assert.IsTrue(service.IsPreloaded(id));
            Assert.AreEqual(0, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(0, provider.IssuedPrefabLeases[0].DisposeCount);
            Assert.AreEqual(0, provider.IssuedConfigLeases[1].DisposeCount);
            Assert.AreEqual(0, provider.IssuedPrefabLeases[1].DisposeCount);
            Assert.AreEqual(2, CountActiveLeases(provider.IssuedConfigLeases));
            Assert.AreEqual(2, CountActiveLeases(provider.IssuedPrefabLeases));

            bool closed = await AwaitWithTimeoutAsync(service.CloseAsync(id));
            Assert.IsTrue(closed);
            Assert.IsTrue(service.IsPreloaded(id), "Preload must remain warm after the window session closes.");
            Assert.AreEqual(1, provider.IssuedConfigLeases[1].DisposeCount);
            Assert.AreEqual(1, provider.IssuedPrefabLeases[1].DisposeCount);
            Assert.AreEqual(0, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(0, provider.IssuedPrefabLeases[0].DisposeCount);
            Assert.AreEqual(1, CountActiveLeases(provider.IssuedConfigLeases));
            Assert.AreEqual(1, CountActiveLeases(provider.IssuedPrefabLeases));

            service.ReleasePreload(id);
            Assert.IsFalse(service.IsPreloaded(id));
            Assert.AreEqual(1, provider.IssuedConfigLeases[0].DisposeCount);
            Assert.AreEqual(1, provider.IssuedPrefabLeases[0].DisposeCount);
            Assert.AreEqual(0, CountActiveLeases(provider.IssuedConfigLeases));
            Assert.AreEqual(0, CountActiveLeases(provider.IssuedPrefabLeases));
        }

        [Test]
        public async Task Preload_InFlightDoesNotInterceptOrBlockOpenAsync()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "InFlightOpenCoexist";
            UIWindowConfiguration config = RegisterAddressWindow(provider, id);
            string location = config.EffectiveAssetReference.Location;
            var plan = new ConfigAcquirePlan
            {
                Gate = true,
                IgnoreCancellation = true,
                GateAllCalls = false,
                GateSource = provider.CreateConfigGate(),
            };
            provider.ConfigPlans[id] = plan;
            UIService service = NewService(provider);

            Task<Exception> preloadCaller = CaptureAsync(service.PreloadWindowAsync(id));
            Assert.AreEqual(1, provider.ConfigAcquireCount(id));

            UIWindow window = await AwaitWithTimeoutAsync(service.OpenAsync(id));
            Assert.IsNotNull(window);
            Assert.AreEqual(2, provider.ConfigAcquireCount(id),
                "OpenAsync must not join a hung preload; it acquires its own session leases.");
            Assert.AreEqual(1, provider.PrefabAcquireCount(location));
            Assert.IsFalse(service.IsPreloaded(id));

            service.ReleasePreload(id);
            var unusedLate = new TestAssetLease<UIWindowConfiguration>(config);
            plan.GateSource.TrySetResult(unusedLate);
            Assert.IsInstanceOf<OperationCanceledException>(await AwaitWithTimeoutAsyncTask(preloadCaller));
            await PumpUntilAsync(() => unusedLate.DisposeCount > 0);

            Assert.AreEqual(1, unusedLate.DisposeCount);
            Assert.IsTrue(service.TryGetWindow(id, out UIWindow stillOpen));
            Assert.IsTrue(ReferenceEquals(window, stillOpen));
        }

        [Test]
        public async Task Preload_FailedWithoutLiveAwaiter_DoesNotPublishUnobservedException()
        {
            PreloadFakeProvider provider = NewProvider();
            string id = "UnobservedProbeWindow";
            RegisterAddressWindow(provider, id);
            var expected = new InvalidOperationException("Intentional unawaited preload failure.");
            provider.ConfigPlans[id] = new ConfigAcquirePlan { ThrowOnCall = expected };
            UIService service = NewService(provider);

            var unobserved = new List<Exception>();
            Action<Exception> handler = ex => unobserved.Add(ex);
            UniTaskScheduler.UnobservedTaskException += handler;
            try
            {
                _ = service.PreloadWindowAsync(id);

                for (int round = 0; round < 3; round++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    for (int frame = 0; frame < 8; frame++)
                    {
                        await UniTask.Yield();
                    }
                }

                Assert.AreEqual(0, unobserved.Count,
                    "Unawaited failed preloads must mark their exception observed instead of publishing UnobservedTaskException.");

                using var cts = new CancellationTokenSource();
                UniTask detached = service.PreloadWindowAsync(id, cts.Token);
                cts.Cancel();
                _ = detached;

                for (int round = 0; round < 3; round++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    for (int frame = 0; frame < 8; frame++)
                    {
                        await UniTask.Yield();
                    }
                }

                Assert.AreEqual(0, unobserved.Count,
                    "Preload failure after external caller cancellation must not publish an unobserved exception either.");
            }
            finally
            {
                UniTaskScheduler.UnobservedTaskException -= handler;
            }
        }

        private PreloadFakeProvider NewProvider()
        {
            var provider = new PreloadFakeProvider();
            _providers.Add(provider);
            return provider;
        }

        private UIService NewService(
            IUIWindowAssetProvider provider,
            int maxPreloaded = 8,
            int drainSeconds = 5,
            UIServiceOptions options = null,
            UIRoot root = null)
        {
            options ??= new UIServiceOptions
            {
                MaxPreloadedWindows = maxPreloaded,
                MaxProviderDrainSeconds = drainSeconds,
            };
            var service = new UIService(root != null ? root : _fixture.Root, provider, options);
            _services.Add(service);
            return service;
        }

        private UIWindowConfiguration RegisterAddressWindow(PreloadFakeProvider provider, string id)
        {
            UIWindowConfiguration config = _fixture.CreateAddressConfiguration(id);
            provider.Configs[id] = config;
            provider.PrefabsByLocation[config.EffectiveAssetReference.Location] =
                _fixture.CreateWindowPrefab(id);
            return config;
        }

        private static int TotalConfigAcquires(PreloadFakeProvider provider)
        {
            int total = 0;
            foreach (KeyValuePair<string, int> kv in provider.ConfigAcquireCounts)
            {
                total += kv.Value;
            }

            return total;
        }

        private static int TotalPrefabAcquires(PreloadFakeProvider provider)
        {
            int total = 0;
            foreach (KeyValuePair<string, int> kv in provider.PrefabAcquireCounts)
            {
                total += kv.Value;
            }

            return total;
        }

        private static int CountActiveLeases<T>(List<TestAssetLease<T>> leases)
            where T : UnityEngine.Object
        {
            int active = 0;
            for (int i = 0; i < leases.Count; i++)
            {
                if (leases[i].DisposeCount == 0)
                {
                    active++;
                }
            }

            return active;
        }

        private static bool IsTaskCompleted(Task task) => task.IsCompleted;

        private static async Task<Exception> CaptureAsync(UniTask task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private static async UniTask AwaitWithTimeoutAsync(UniTask task, int timeoutMs = 10000)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(timeoutMs));
            await task.AttachExternalCancellation(cts.Token);
        }

        private static async UniTask<T> AwaitWithTimeoutAsync<T>(UniTask<T> task, int timeoutMs = 10000)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(timeoutMs));
            return await task.AttachExternalCancellation(cts.Token);
        }

        private static async Task<T> AwaitWithTimeoutAsyncTask<T>(Task<T> task, int timeoutMs = 10000)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (!task.IsCompleted && stopwatch.ElapsedMilliseconds < timeoutMs)
            {
                await UniTask.Delay(10, DelayType.Realtime);
            }

            if (!task.IsCompleted)
            {
                Assert.Fail("Timed out waiting for task completion after " + timeoutMs + " ms.");
            }

            return await task;
        }

        private static async UniTask PumpUntilAsync(Func<bool> condition, int maxFrames = 60)
        {
            for (int i = 0; i < maxFrames && !condition(); i++)
            {
                await UniTask.Yield();
            }
        }
    }
}

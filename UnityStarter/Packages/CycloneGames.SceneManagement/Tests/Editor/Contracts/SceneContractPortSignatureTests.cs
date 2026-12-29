using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneContractPortSignatureTests
    {
        private const string UniTaskName = "Cysharp.Threading.Tasks.UniTask";
        private const string UniTaskGenericName = "Cysharp.Threading.Tasks.UniTask`1";

        private static readonly Type[] Ports =
        {
            typeof(ISceneLease),
            typeof(ISceneLeaseProvider),
            typeof(IPersistentSceneProvider),
            typeof(ISceneLifecycle),
            typeof(ISceneLifecycleRegistry),
            typeof(ISceneTransitionProgressSink),
            typeof(ISceneTransitionPresenter),
            typeof(ISceneMemoryReclaim),
            typeof(ISceneRootHost),
            typeof(ISceneFlowDiagnostics),
        };

        [Test]
        public void Ports_AreNonGenericInterfaces()
        {
            for (int i = 0; i < Ports.Length; i++)
            {
                Type port = Ports[i];
                Assert.That(port.IsInterface, Is.True, port.Name + " must stay an interface.");
                Assert.That(port.IsGenericType, Is.False, port.Name + " must stay non generic.");

                MethodInfo[] methods = port.GetMethods();
                for (int m = 0; m < methods.Length; m++)
                {
                    Assert.That(
                        methods[m].IsGenericMethodDefinition,
                        Is.False,
                        port.Name + "." + methods[m].Name + " must stay non generic.");
                }
            }
        }

        [Test]
        public void SceneLease_IsNotDisposable()
        {
            Assert.That(typeof(IDisposable).IsAssignableFrom(typeof(ISceneLease)), Is.False);
        }

        [Test]
        public void SceneLease_KeepsFrozenMembers()
        {
            AssertProperty(typeof(ISceneLease), "SceneID", typeof(string));
            AssertProperty(typeof(ISceneLease), "Scene", typeof(Scene));
            AssertProperty(typeof(ISceneLease), "IsLoaded", typeof(bool));

            MethodInfo unload = GetMethod(typeof(ISceneLease), "UnloadAsync");
            AssertParameters(unload, typeof(CancellationToken));
            AssertUniTaskReturn(unload);
        }

        [Test]
        public void SceneLeaseProvider_KeepsFrozenMembers()
        {
            MethodInfo load = GetMethod(typeof(ISceneLeaseProvider), "LoadAsync");
            AssertParameters(load, typeof(SceneLoadRequest), typeof(CancellationToken));
            AssertUniTaskOfReturn(load, typeof(ISceneLease));
        }

        [Test]
        public void PersistentSceneProvider_KeepsFrozenMembers()
        {
            AssertProperty(typeof(IPersistentSceneProvider), "Mode", typeof(PersistentSceneMode));
            AssertProperty(typeof(IPersistentSceneProvider), "HasPersistentScene", typeof(bool));
            AssertProperty(typeof(IPersistentSceneProvider), "PersistentScene", typeof(Scene));

            MethodInfo ensure = GetMethod(typeof(IPersistentSceneProvider), "EnsureAsync");
            AssertParameters(ensure, typeof(CancellationToken));
            AssertUniTaskReturn(ensure);

            MethodInfo replace = GetMethod(typeof(IPersistentSceneProvider), "ReplaceAsync");
            AssertParameters(replace, typeof(CancellationToken));
            AssertUniTaskReturn(replace);

            MethodInfo release = GetMethod(typeof(IPersistentSceneProvider), "ReleaseAsync");
            AssertParameters(release, typeof(CancellationToken));
            AssertUniTaskReturn(release);
        }

        [Test]
        public void SceneLifecycle_KeepsFrozenMembers()
        {
            MethodInfo initialize = GetMethod(typeof(ISceneLifecycle), "OnInitializeAsync");
            AssertParameters(
                initialize,
                typeof(ISceneLease),
                typeof(ISceneTransitionProgressSink),
                typeof(CancellationToken));
            AssertUniTaskReturn(initialize);

            MethodInfo enter = GetMethod(typeof(ISceneLifecycle), "OnEnterAsync");
            AssertParameters(enter, typeof(ISceneLease), typeof(CancellationToken));
            AssertUniTaskReturn(enter);

            MethodInfo exit = GetMethod(typeof(ISceneLifecycle), "OnExitAsync");
            AssertParameters(exit, typeof(ISceneLease), typeof(CancellationToken));
            AssertUniTaskReturn(exit);

            MethodInfo finalize = GetMethod(typeof(ISceneLifecycle), "OnFinalizeAsync");
            AssertParameters(finalize, typeof(ISceneLease), typeof(CancellationToken));
            AssertUniTaskReturn(finalize);
        }

        [Test]
        public void SceneLifecycleRegistry_KeepsFrozenMembers()
        {
            MethodInfo register = GetMethod(typeof(ISceneLifecycleRegistry), "Register");
            AssertParameters(register, typeof(string), typeof(ISceneLifecycle));
            Assert.That(register.ReturnType, Is.EqualTo(typeof(bool)));

            MethodInfo unregister = GetMethod(typeof(ISceneLifecycleRegistry), "Unregister");
            AssertParameters(unregister, typeof(string));
            Assert.That(unregister.ReturnType, Is.EqualTo(typeof(bool)));

            MethodInfo tryGet = GetMethod(typeof(ISceneLifecycleRegistry), "TryGet");
            ParameterInfo[] parameters = AssertParameters(tryGet, typeof(string), typeof(ISceneLifecycle));
            Assert.That(parameters[1].IsOut, Is.True, "TryGet must expose the lifecycle as an out parameter.");
            Assert.That(tryGet.ReturnType, Is.EqualTo(typeof(bool)));
        }

        [Test]
        public void SceneTransitionProgressSink_KeepsFrozenMembers()
        {
            MethodInfo report = GetMethod(typeof(ISceneTransitionProgressSink), "Report");
            ParameterInfo[] parameters = AssertParameters(report, typeof(SceneTransitionProgress));
            AssertInParameter(parameters[0], typeof(SceneTransitionProgress));
            Assert.That(report.ReturnType, Is.EqualTo(typeof(void)));
        }

        [Test]
        public void SceneTransitionPresenter_KeepsFrozenMembers()
        {
            MethodInfo show = GetMethod(typeof(ISceneTransitionPresenter), "ShowAsync");
            AssertParameters(show, typeof(string), typeof(CancellationToken));
            AssertUniTaskReturn(show);

            MethodInfo hide = GetMethod(typeof(ISceneTransitionPresenter), "HideAsync");
            AssertParameters(hide, typeof(CancellationToken));
            AssertUniTaskReturn(hide);

            MethodInfo recover = GetMethod(typeof(ISceneTransitionPresenter), "RecoverAsync");
            AssertParameters(recover, typeof(SceneFailureCode), typeof(CancellationToken));
            AssertUniTaskReturn(recover);

            MethodInfo reportProgress = GetMethod(typeof(ISceneTransitionPresenter), "ReportProgress");
            ParameterInfo[] parameters = AssertParameters(reportProgress, typeof(SceneTransitionProgress));
            AssertInParameter(parameters[0], typeof(SceneTransitionProgress));
            Assert.That(reportProgress.ReturnType, Is.EqualTo(typeof(void)));
        }

        [Test]
        public void SceneMemoryReclaim_KeepsFrozenMembers()
        {
            MethodInfo execute = GetMethod(typeof(ISceneMemoryReclaim), "ExecuteAsync");
            AssertParameters(execute, typeof(CancellationToken));
            AssertUniTaskReturn(execute);
        }

        [Test]
        public void SceneRootHost_KeepsFrozenMembers()
        {
            AssertProperty(typeof(ISceneRootHost), "HostScene", typeof(Scene));

            MethodInfo register = GetMethod(typeof(ISceneRootHost), "TryRegister");
            AssertParameters(register, typeof(GameObject));
            Assert.That(register.ReturnType, Is.EqualTo(typeof(bool)));

            MethodInfo unregister = GetMethod(typeof(ISceneRootHost), "TryUnregister");
            AssertParameters(unregister, typeof(GameObject));
            Assert.That(unregister.ReturnType, Is.EqualTo(typeof(bool)));
        }

        [Test]
        public void SceneFlowDiagnostics_KeepsFrozenMembers()
        {
            MethodInfo started = GetMethod(typeof(ISceneFlowDiagnostics), "OnTransitionStarted");
            AssertParameters(started, typeof(string));
            Assert.That(started.ReturnType, Is.EqualTo(typeof(void)));

            MethodInfo commitPoint = GetMethod(typeof(ISceneFlowDiagnostics), "OnCommitPointReached");
            AssertParameters(commitPoint, typeof(string));
            Assert.That(commitPoint.ReturnType, Is.EqualTo(typeof(void)));

            MethodInfo finished = GetMethod(typeof(ISceneFlowDiagnostics), "OnTransitionFinished");
            ParameterInfo[] finishedParameters = AssertParameters(finished, typeof(SceneTransitionResult));
            AssertInParameter(finishedParameters[0], typeof(SceneTransitionResult));
            Assert.That(finished.ReturnType, Is.EqualTo(typeof(void)));

            MethodInfo portException = GetMethod(typeof(ISceneFlowDiagnostics), "OnPortException");
            AssertParameters(portException, typeof(string), typeof(SceneFailureCode), typeof(Exception));
            Assert.That(portException.ReturnType, Is.EqualTo(typeof(void)));
        }

        private static void AssertProperty(Type owner, string name, Type expectedType)
        {
            PropertyInfo property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(property, Is.Not.Null, owner.Name + "." + name + " must exist.");
            Assert.That(property.PropertyType, Is.EqualTo(expectedType));
            Assert.That(property.GetSetMethod(), Is.Null, owner.Name + "." + name + " must stay read only.");
        }

        private static MethodInfo GetMethod(Type owner, string name)
        {
            MethodInfo method = owner.GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(method, Is.Not.Null, owner.Name + "." + name + " must exist.");
            return method;
        }

        private static ParameterInfo[] AssertParameters(MethodInfo method, params Type[] expected)
        {
            ParameterInfo[] parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(expected.Length), method.Name + " parameter count");

            for (int i = 0; i < expected.Length; i++)
            {
                Type actual = parameters[i].ParameterType;
                Type expectedType = expected[i];
                if (actual.IsByRef)
                {
                    Type actualElement = actual.GetElementType();
                    Type expectedElement = expectedType.IsByRef ? expectedType.GetElementType() : expectedType;
                    Assert.That(
                        actualElement,
                        Is.EqualTo(expectedElement),
                        method.Name + " parameter " + i + " element type");
                }
                else
                {
                    Assert.That(expectedType.IsByRef, Is.False, method.Name + " parameter " + i);
                    Assert.That(actual, Is.EqualTo(expectedType), method.Name + " parameter " + i);
                }
            }

            return parameters;
        }

        private static void AssertInParameter(ParameterInfo parameter, Type expectedElementType)
        {
            Assert.That(parameter.ParameterType.IsByRef, Is.True);
            Assert.That(parameter.ParameterType.GetElementType(), Is.EqualTo(expectedElementType));
            Assert.That(parameter.IsOut, Is.False, parameter.Name + " must not be an out parameter.");

            Type[] requiredModifiers = parameter.GetRequiredCustomModifiers();
            bool isReadOnly = false;
            for (int i = 0; i < requiredModifiers.Length; i++)
            {
                if (requiredModifiers[i] == typeof(InAttribute))
                {
                    isReadOnly = true;
                }
            }

            Assert.That(isReadOnly, Is.True, parameter.Name + " must be declared as an in parameter.");
        }

        private static void AssertUniTaskReturn(MethodInfo method)
        {
            Assert.That(method.ReturnType.FullName, Is.EqualTo(UniTaskName), method.Name);
        }

        private static void AssertUniTaskOfReturn(MethodInfo method, Type argument)
        {
            Assert.That(method.ReturnType.IsGenericType, Is.True, method.Name);
            Assert.That(
                method.ReturnType.GetGenericTypeDefinition().FullName,
                Is.EqualTo(UniTaskGenericName),
                method.Name);
            Assert.That(method.ReturnType.GetGenericArguments()[0], Is.EqualTo(argument), method.Name);
        }
    }
}

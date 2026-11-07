#if IBM_FIREBASE
using System;
using System.Collections.Generic;
using IBM.Analytics;
using IBM.Integrations.Firebase;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class FirebaseAnalyticsProviderTests
    {
        sealed class Sdk : IFirebaseAnalyticsSdk
        {
            public Action<bool> Completion;
            public bool Enabled, Throw;
            public int Resets;
            public readonly List<(string Name, IReadOnlyDictionary<string, object> Values)> Events = new List<(string, IReadOnlyDictionary<string, object>)>();
            public void Initialize(Action<bool> completion) { Completion = completion; }
            public void SetCollectionEnabled(bool enabled) { Enabled = enabled; }
            public void ResetAnalyticsData() { Resets++; }
            public void LogEvent(string name, IReadOnlyDictionary<string, object> values)
            { if (Throw) throw new InvalidOperationException("SDK failure"); Events.Add((name, values)); }
        }

        static AnalyticsEnvelope Event(EventDefinition definition)
        {
            var fields = new Dictionary<string, object>();
            foreach (var field in definition.Fields)
                fields[field.Name] = field.Type == "string" ? (object)(field.Name == "env" ? "prod" : new string('x', 100)) : field.Type == "int" ? (object)long.MaxValue : 0.125d;
            fields["schema_v"] = (long)EventSchema.Version;
            return EventFactory.Create(definition.Name, fields);
        }

        [Test]
        public void EveryCanonicalEventRetainsAllFieldsAndTypes()
        {
            var sdk = new Sdk(); var provider = new FirebaseAnalyticsProvider(sdk);
            using (var router = new ProviderRouter(new FakeClock(), new AnalyticsDiagnostics()))
            {
                router.Register(provider, "profile", "prod", true);
                Assert.That(sdk.Enabled, Is.False);
                sdk.Completion(true); router.Pump(budgetMilliseconds: 1000);
                Assert.That(sdk.Enabled, Is.True);
                foreach (var definition in EventSchema.All)
                {
                    var envelope = Event(definition);
                    Assert.That(provider.TrySubmit(envelope), Is.EqualTo(SubmitResult.AcceptedBySdk), definition.Name);
                    var actual = sdk.Events[sdk.Events.Count - 1];
                    Assert.That(actual.Name, Is.EqualTo(envelope.Name));
                    Assert.That(actual.Values, Is.SameAs(envelope.Values));
                }
                Assert.That(sdk.Events.Count, Is.EqualTo(EventSchema.All.Length));
            }
            Assert.That(sdk.Enabled, Is.False);
        }

        [Test]
        public void ShutdownBeforeAsyncCompletionNeverEnablesSdk()
        {
            var sdk = new Sdk(); var provider = new FirebaseAnalyticsProvider(sdk);
            var router = new ProviderRouter(new FakeClock(), new AnalyticsDiagnostics());
            router.Register(provider, "profile", "prod", true);
            router.Dispose(); sdk.Completion(true);
            Assert.That(sdk.Enabled, Is.False);
            Assert.That(provider.State, Is.EqualTo(ProviderState.Closed));
        }

        [Test]
        public void WithdrawalDropsPendingAndResetsSdkWithoutSending()
        {
            var sdk = new Sdk(); var provider = new FirebaseAnalyticsProvider(sdk);
            using (var router = new ProviderRouter(new FakeClock(), new AnalyticsDiagnostics()))
            {
                router.Register(provider, "profile", "prod", true);
                sdk.Completion(true); router.Pump(budgetMilliseconds: 1000);
                router.EnqueueGroup(new[] { Event(EventSchema.All[0]) });
                router.SetEnabled("firebase", false);
                Assert.That(router.Count, Is.Zero);
                Assert.That(sdk.Enabled, Is.False);
                Assert.That(sdk.Resets, Is.EqualTo(1));
                Assert.That(sdk.Events, Is.Empty);
            }
        }

        [Test]
        public void DisableDuringInitializationDoesNotEnableLateCallback()
        {
            var sdk = new Sdk(); var provider = new FirebaseAnalyticsProvider(sdk);
            using (var router = new ProviderRouter(new FakeClock(), new AnalyticsDiagnostics()))
            {
                router.Register(provider, "profile", "prod", true);
                router.SetEnabled("firebase", false); sdk.Completion(true);
                router.Pump(budgetMilliseconds: 1000);
                Assert.That(sdk.Enabled, Is.False);
            }
        }

        [Test]
        public void FailedInitNeverSubmitsAndThrowingSdkRetriesSameEnvelope()
        {
            var sdk = new Sdk(); var provider = new FirebaseAnalyticsProvider(sdk); var clock = new FakeClock();
            using (var router = new ProviderRouter(clock, new AnalyticsDiagnostics()))
            {
                router.Register(provider, "profile", "prod", true);
                var envelope = Event(EventSchema.All[0]); router.EnqueueGroup(new[] { envelope });
                sdk.Completion(false); router.Pump(budgetMilliseconds: 1000);
                Assert.That(provider.State, Is.EqualTo(ProviderState.Unavailable)); Assert.That(sdk.Events, Is.Empty);
            }
            sdk = new Sdk { Throw = true }; provider = new FirebaseAnalyticsProvider(sdk);
            using (var router = new ProviderRouter(clock, new AnalyticsDiagnostics()))
            {
                router.Register(provider, "profile", "dev", true); sdk.Completion(true);
                var envelope = Event(EventSchema.All[0]); router.EnqueueGroup(new[] { envelope });
                router.Pump(budgetMilliseconds: 1000); Assert.That(router.Count, Is.EqualTo(1));
                sdk.Throw = false; clock.Advance(2); router.Pump(budgetMilliseconds: 1000);
                Assert.That(router.Count, Is.Zero); Assert.That(sdk.Events[0].Values, Is.SameAs(envelope.Values));
            }
        }

        [TestCase("internal")]
        [TestCase("bot")]
        public void InternalAndBotEnvironmentsCannotRegisterFirebase(string environment)
        {
            using (var router = new ProviderRouter(new FakeClock(), new AnalyticsDiagnostics()))
                Assert.Throws<ArgumentException>(() => router.Register(new FirebaseAnalyticsProvider(new Sdk()), "profile", environment, true));
        }

#if UNITY_EDITOR
        [Test]
        public void EditorInitializationNeverTouchesNativeSdk()
        {
            bool? result = null; FirebaseRuntime.Initialize(success => result = success);
            Assert.That(result, Is.False);
        }
#endif
    }
}
#endif

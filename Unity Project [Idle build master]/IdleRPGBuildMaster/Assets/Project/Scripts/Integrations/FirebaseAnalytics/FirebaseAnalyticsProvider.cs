using System;
using System.Collections.Generic;
using IBM.Analytics;

namespace IBM.Integrations.Firebase
{
    // The SDK owns network retries after LogEvent. Acceptance here is not a server acknowledgement.
    public interface IFirebaseAnalyticsSdk
    {
        void Initialize(Action<bool> completion);
        void SetCollectionEnabled(bool enabled);
        void ResetAnalyticsData();
        void LogEvent(string name, IReadOnlyDictionary<string, object> values);
    }

    public sealed class FirebaseAnalyticsProvider : IAnalyticsProvider
    {
        readonly IFirebaseAnalyticsSdk sdk;
        ProviderContext context;
        bool enabled, closed, ready, initialized;
        public string ProviderId => "firebase";
        public ProviderCapabilities Capabilities => new ProviderCapabilities(25, 100, true);
        public ProviderState State { get; private set; } = ProviderState.Initializing;

        public FirebaseAnalyticsProvider(IFirebaseAnalyticsSdk sdk)
        { this.sdk = sdk ?? throw new ArgumentNullException(nameof(sdk)); }

        public void Initialize(in ProviderContext value)
        {
            if (initialized) return;
            initialized = true;
            if (closed || (value.Environment != "prod" && value.Environment != "dev"))
            { State = ProviderState.Unavailable; return; }
            context = value;
            sdk.Initialize(success => context.TryPost(() =>
            {
                if (closed || !context.IsCurrent) return;
                ready = success;
                State = success ? ProviderState.Ready : ProviderState.Unavailable;
                if (success) sdk.SetCollectionEnabled(enabled);
            }));
        }

        public SubmitResult TrySubmit(AnalyticsEnvelope envelope)
        {
            if (closed || !enabled || !context.IsCurrent) return SubmitResult.Rejected;
            if (!ready) return SubmitResult.RetryLater;
            if (envelope == null || envelope.Values.Count > 25) return SubmitResult.Rejected;
            foreach (var field in envelope.Values)
            {
                if (field.Value is string text) { if (text.Length > 100) return SubmitResult.Rejected; }
                else if (!(field.Value is long) && !(field.Value is double)) return SubmitResult.Rejected;
            }
            sdk.LogEvent(envelope.Name, envelope.Values);
            return SubmitResult.AcceptedBySdk;
        }

        public void SetCollectionEnabled(bool value)
        {
            if (closed) return;
            bool withdrawing = enabled && !value;
            enabled = value;
            if (!ready) return;
            sdk.SetCollectionEnabled(value);
            if (withdrawing) sdk.ResetAnalyticsData();
        }

        public void Shutdown()
        {
            if (closed) return;
            closed = true; enabled = false; State = ProviderState.Closed;
            if (ready) sdk.SetCollectionEnabled(false);
        }
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using IBM.Application;
using UnityEngine;

namespace IBM.Presentation
{
    // A single Google demo ad serves the configured Android placements during closed testing.
    internal sealed class AdMobAdvertisementProvider : IPlacementAdvertisementProvider, IDisposable
    {
        const string RewardedTestUnit = "ca-app-pub-3940256099942544/5224354917";
        const double RetrySeconds = 30;
        const double AdLifetimeSeconds = 55 * 60;

        readonly SynchronizationContext unity = SynchronizationContext.Current
            ?? throw new InvalidOperationException("AdMob must be created on the Unity thread.");
        RewardedAd loaded, showing;
        TaskCompletionSource<AdvertisementOutcome> pending;
        double nextConsentAttempt, nextLoadAttempt, loadedAt;
        bool consentBusy, consentUpdated, canRequestAds, privacyOptionsRequired;
        bool initialized, initializing, loading, disposed;
        int consentGeneration;

        static double Now => Time.realtimeSinceStartupAsDouble;
        bool CanRequest => !disposed && !consentBusy && canRequestAds;
        public bool Available => CanRequest && showing == null && loaded != null &&
            Now - loadedAt < AdLifetimeSeconds;
        internal static string PublishedUnitFor(string placement) => placement switch
        {
            "daily.crystals" => "ca-app-pub-4359333827926299/1099146942",
            "combat.revive" => "ca-app-pub-4359333827926299/4945078521",
            RefundResetUpgradesCommand.AdPlacement => "ca-app-pub-4359333827926299/2985129591",
            "offline.exp" => "ca-app-pub-4359333827926299/6978159584",
            CombatBoostRules.Placement => "ca-app-pub-4359333827926299/3213194451",
            _ => null
        };

        public bool SupportsPlacement(string placement) => PublishedUnitFor(placement) != null;
        public bool PrivacyOptionsRequired => !disposed && privacyOptionsRequired;
        public bool PrivacyOptionsBusy => consentBusy || showing != null;

        public void Tick()
        {
            if (disposed || !UnityEngine.Application.isFocused) return;
            if (!consentUpdated && !consentBusy && showing == null && Now >= nextConsentAttempt)
                UpdateConsent();
            if (!CanRequest) return;
            if (!initialized)
            {
                if (!initializing)
                {
                    initializing = true;
                    MobileAds.Initialize(_ => OnUnity(() => initialized = true));
                }
                return;
            }

            if (loaded != null && Now - loadedAt >= AdLifetimeSeconds)
                ClearLoaded();
            if (!loading && loaded == null && showing == null && Now >= nextLoadAttempt)
                Load();
        }

        void UpdateConsent()
        {
            BeginConsent();
            ConsentInformation.Update(new ConsentRequestParameters(), error => OnUnity(() =>
            {
                if (error != null)
                {
                    CompleteConsent(error);
                    return;
                }
                consentUpdated = true;
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnUnity(() =>
                {
                    // A failed form can be retried once connectivity returns.
                    consentUpdated = formError == null;
                    CompleteConsent(formError);
                }));
            }));
        }

        public void ShowPrivacyOptions()
        {
            if (!PrivacyOptionsRequired || PrivacyOptionsBusy) return;
            BeginConsent();
            ConsentForm.ShowPrivacyOptionsForm(error => OnUnity(() => CompleteConsent(error)));
        }

        void BeginConsent()
        {
            consentBusy = true;
            ++consentGeneration;
            ClearLoaded();
        }

        void CompleteConsent(FormError error)
        {
            canRequestAds = ConsentInformation.CanRequestAds();
            privacyOptionsRequired = ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
            consentBusy = false;
            nextConsentAttempt = Now + RetrySeconds;
            if (error != null) Debug.LogWarning($"AdMob UMP ({error.ErrorCode}): {error.Message}");
        }

        void Load()
        {
            loading = true;
            int generation = consentGeneration;
            RewardedAd.Load(RewardedTestUnit, new AdRequest(), (ad, error) => unity.Post(_ =>
            {
                loading = false;
                if (disposed || generation != consentGeneration || !CanRequest)
                {
                    ad?.Destroy();
                    return;
                }
                if (error != null || ad == null)
                {
                    ad?.Destroy();
                    nextLoadAttempt = Now + RetrySeconds;
                    if (error != null) Debug.LogWarning($"AdMob load: {error.GetCode()} {error.GetMessage()}");
                    return;
                }
                loaded = ad;
                loadedAt = Now;
            }, null));
        }

        public Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)
        {
            if (!SupportsPlacement(attempt.Placement) || !Available)
                return Task.FromResult(AdvertisementOutcome.Failed);

            if (!loaded.CanShowAd())
            {
                ClearLoaded();
                return Task.FromResult(AdvertisementOutcome.Failed);
            }

            var ad = showing = loaded;
            loaded = null;
            var result = pending = new TaskCompletionSource<AdvertisementOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
            bool earned = false;
            ad.OnAdFullScreenContentClosed += () => OnUnity(() =>
                Finish(ad, earned ? AdvertisementOutcome.VerifiedSuccess : AdvertisementOutcome.Cancelled));
            ad.OnAdFullScreenContentFailed += _ => OnUnity(() =>
                Finish(ad, earned ? AdvertisementOutcome.VerifiedSuccess : AdvertisementOutcome.Failed));
            try
            {
                ad.Show(_ => OnUnity(() => earned = true));
            }
            catch (Exception error)
            {
                Debug.LogWarning($"AdMob show: {error.Message}");
                Finish(ad, AdvertisementOutcome.Failed);
            }
            return result.Task;
        }

        // The client SDK cannot confirm an interrupted attempt after a process restart.
        public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt) =>
            Task.FromResult(AdvertisementOutcome.Unknown);

        void Finish(RewardedAd ad, AdvertisementOutcome outcome)
        {
            if (showing != ad) return;
            showing = null;
            var result = pending;
            pending = null;
            ad.Destroy();
            result.TrySetResult(outcome);
        }

        void ClearLoaded()
        {
            loaded?.Destroy();
            loaded = null;
        }

        void OnUnity(Action action) => unity.Post(_ => { if (!disposed) action(); }, null);

        public void Dispose()
        {
            disposed = true;
            ClearLoaded();
            showing?.Destroy();
            showing = null;
            pending?.TrySetResult(AdvertisementOutcome.Unknown);
            pending = null;
        }
    }
}

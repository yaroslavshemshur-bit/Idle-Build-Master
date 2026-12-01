using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using IBM.Application;
using UnityEngine;

namespace IBM.Presentation
{
    // AdMob chooses the mediated network; every game placement caches its own rewarded ad.
    internal sealed class AdMobAdvertisementProvider : IPlacementAdvertisementAvailability, IDisposable
    {
        const double RetrySeconds = 30;
        const double AdLifetimeSeconds = 55 * 60;

        sealed class Slot
        {
            public readonly string Placement;
            public RewardedAd Loaded;
            public double LoadedAt, NextLoadAttempt;
            public bool Loading;
            public Slot(string placement) => Placement = placement;
        }

        static readonly string[] Placements =
        {
            "daily.crystals", "combat.revive", RefundResetUpgradesCommand.AdPlacement,
            "offline.exp", CombatBoostRules.Placement, "reset.carry", GameSession.PetIncubationAdPlacement
        };
        readonly SynchronizationContext unity = SynchronizationContext.Current
            ?? throw new InvalidOperationException("AdMob must be created on the Unity thread.");
        readonly Dictionary<string, Slot> slots = CreateSlots();
        RewardedAd showing;
        TaskCompletionSource<AdvertisementOutcome> pending;
        double nextConsentAttempt;
        bool consentBusy, consentUpdated, canRequestAds, privacyOptionsRequired;
        bool initialized, initializing, disposed;
        int consentGeneration;

        static Dictionary<string, Slot> CreateSlots()
        {
            var result = new Dictionary<string, Slot>(StringComparer.Ordinal);
            foreach (var placement in Placements) result.Add(placement, new Slot(placement));
            return result;
        }

        static double Now => Time.realtimeSinceStartupAsDouble;
        bool CanRequest => !disposed && !consentBusy && canRequestAds;
        bool IsReady(Slot slot) => CanRequest && showing == null && slot.Loaded != null &&
            Now - slot.LoadedAt < AdLifetimeSeconds;
        public bool Available
        {
            get
            {
                foreach (var slot in slots.Values)
                    if (IsReady(slot)) return true;
                return false;
            }
        }

        internal static string PublishedUnitFor(string placement) => placement switch
        {
            "daily.crystals" => "ca-app-pub-4359333827926299/1099146942",
            "combat.revive" => "ca-app-pub-4359333827926299/4945078521",
            RefundResetUpgradesCommand.AdPlacement => "ca-app-pub-4359333827926299/2985129591",
            // Carryover shares the offline ad unit until it gets a dedicated one.
            "offline.exp" or "reset.carry" => "ca-app-pub-4359333827926299/6978159584",
            // Replace the shared offline unit after a dedicated incubation unit is created in AdMob.
            GameSession.PetIncubationAdPlacement => "ca-app-pub-4359333827926299/6978159584",
            CombatBoostRules.Placement => "ca-app-pub-4359333827926299/3213194451",
            _ => null
        };
        public bool SupportsPlacement(string placement) => placement != null && slots.ContainsKey(placement);
        public bool AvailableFor(string placement) => placement != null &&
            slots.TryGetValue(placement, out var slot) && IsReady(slot);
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
            foreach (var slot in slots.Values)
            {
                if (slot.Loaded != null && Now - slot.LoadedAt >= AdLifetimeSeconds)
                    ClearLoaded(slot);
                if (!slot.Loading && slot.Loaded == null && showing == null && Now >= slot.NextLoadAttempt)
                    Load(slot);
            }
        }

        void UpdateConsent()
        {
            BeginConsent();
            ConsentInformation.Update(new ConsentRequestParameters(), error => OnUnity(() =>
            {
                if (error != null) { CompleteConsent(error); return; }
                consentUpdated = true;
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnUnity(() =>
                {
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
            foreach (var slot in slots.Values)
            {
                ClearLoaded(slot);
                slot.Loading = false;
            }
        }

        void CompleteConsent(FormError error)
        {
            canRequestAds = ConsentInformation.CanRequestAds();
            privacyOptionsRequired = ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
            consentBusy = false;
            nextConsentAttempt = Now + RetrySeconds;
            if (error != null) Debug.LogWarning($"AdMob UMP ({error.ErrorCode}): {error.Message}");
        }

        void Load(Slot slot)
        {
            string unit = PublishedUnitFor(slot.Placement);
            if (string.IsNullOrEmpty(unit)) return;
            slot.Loading = true;
            int generation = consentGeneration;
            RewardedAd.Load(unit, new AdRequest(), (ad, error) => unity.Post(_ =>
            {
                if (disposed || generation != consentGeneration || !CanRequest)
                {
                    ad?.Destroy();
                    return;
                }
                slot.Loading = false;
                if (error != null || ad == null)
                {
                    ad?.Destroy();
                    slot.NextLoadAttempt = Now + RetrySeconds;
                    if (error != null) Debug.LogWarning($"AdMob load ({slot.Placement}): {error.GetCode()} {error.GetMessage()}");
                    return;
                }
                slot.Loaded = ad;
                slot.LoadedAt = Now;
            }, null));
        }

        public Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)
        {
            if (attempt == null || !AvailableFor(attempt.Placement))
                return Task.FromResult(AdvertisementOutcome.Failed);
            var slot = slots[attempt.Placement];
            if (!slot.Loaded.CanShowAd())
            {
                ClearLoaded(slot);
                return Task.FromResult(AdvertisementOutcome.Failed);
            }
            var ad = showing = slot.Loaded;
            slot.Loaded = null;
            var result = pending = new TaskCompletionSource<AdvertisementOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
            bool earned = false;
            ad.OnAdFullScreenContentClosed += () => OnUnity(() =>
                Finish(ad, earned ? AdvertisementOutcome.VerifiedSuccess : AdvertisementOutcome.Cancelled));
            ad.OnAdFullScreenContentFailed += _ => OnUnity(() =>
                Finish(ad, earned ? AdvertisementOutcome.VerifiedSuccess : AdvertisementOutcome.Failed));
            try { ad.Show(_ => OnUnity(() => earned = true)); }
            catch (Exception error)
            {
                Debug.LogWarning($"AdMob show ({attempt.Placement}): {error.Message}");
                Finish(ad, AdvertisementOutcome.Failed);
            }
            return result.Task;
        }

        // An interrupted attempt cannot be confirmed after the process restarts.
        public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt) =>
            Task.FromResult(AdvertisementOutcome.Unknown);

        void Finish(RewardedAd ad, AdvertisementOutcome outcome)
        {
            if (showing != ad) return;
            showing = null;
            var result = pending;
            pending = null;
            ad.Destroy();
            result?.TrySetResult(outcome);
        }

        static void ClearLoaded(Slot slot)
        {
            slot.Loaded?.Destroy();
            slot.Loaded = null;
        }

        void OnUnity(Action action) => unity.Post(_ => { if (!disposed) action(); }, null);
        public void Dispose()
        {
            disposed = true;
            foreach (var slot in slots.Values) ClearLoaded(slot);
            showing?.Destroy();
            showing = null;
            pending?.TrySetResult(AdvertisementOutcome.Unknown);
            pending = null;
        }
    }
}

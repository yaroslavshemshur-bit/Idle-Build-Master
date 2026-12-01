using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class PetsScreenPresenter : MonoBehaviour
    {
        private GameRoot root;
        private HeroScreenPresenter hero;
        private SafeAreaRoot safeArea;
        private Button entry;
        private PetsWindow prefab, window;
        private float nextRefresh;
        private int selectedTab;
        private string openedRun;

        internal void Initialize(HeroScreenPresenter presenter, GameRoot game)
        {
            hero = presenter;
            root = game;
            var view = hero.view;
            safeArea = view.GetComponentInParent<SafeAreaRoot>() ?? view.GetComponentInChildren<SafeAreaRoot>(true);
            var layout = view.GetComponent<UnifiedCombatHeaderLayout>();
            prefab = Resources.Load<PetsWindow>("PetsUI/PetsWindow");
            if (!safeArea || !layout || !layout.pets || !prefab) return;
            entry = layout.pets.GetComponent<Button>();
            if (!entry) return;
            entry.image.raycastTarget = true;
            entry.onClick.AddListener(Open);
            foreach (var tab in view.tabs) tab.onClick.AddListener(Close);
            RefreshEntry();
        }

        private bool CanShow => root.Session?.PetContent != null && hero.SeasonEntryVisible;

        private bool HasOtherOverlay => InformationPopup.BlocksCancel || SkinWardrobeWindow.BlocksCancel ||
            SeasonEventWindow.BlocksCancel;

        private void Update()
        {
            if (!entry) return;
            if (window && window.gameObject.activeSelf)
            {
                if (!CanShow || HasOtherOverlay || selectedTab != hero.SelectedTab ||
                    openedRun != root.Session.CurrentRunId)
                    Close();
                else if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                {
                    if (!window.CloseNestDialog()) Close();
                }
                else FitWindow();
            }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .25f;
            RefreshEntry();
            if (window && window.gameObject.activeSelf) RefreshWindow();
        }

        private void RefreshEntry()
        {
            var session = root.Session;
            bool visible = CanShow && !HasOtherOverlay;
            if (entry.gameObject.activeSelf != visible) entry.gameObject.SetActive(visible);
            if (!visible) return;
            var owned = session.ReadPets();
            entry.interactable = owned.Unlocked;
            entry.image.color = owned.Unlocked ? Color.white : new Color(.67f, .67f, .67f);
            var hints = session.ReadPetNotifications();
            RewardNotification.Set(entry.transform, "Pets notification",
                owned.Unlocked && (hints.NewPet || hints.ReadyIncubation || hints.FreeNestWithEggs), 22);
        }

        private void Open()
        {
            if (!CanShow || HasOtherOverlay) return;
            var session = root.Session;
            var data = session.ReadPets();
            if (!data.Unlocked || window && window.gameObject.activeSelf) return;
            if (!window)
            {
                window = Instantiate(prefab, safeArea.transform);
                window.close.onClick.AddListener(Close);
                window.BindPopups(ExecutePopup, root.StartPetIncubationAdvertisement, ReadAdvertisement);
            }
            selectedTab = hero.SelectedTab;
            openedRun = session.CurrentRunId;
            window.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
            window.Open(session.PetContent, data, Claim);
            if (data.HasUnseenPet) Execute(PetAction.AcknowledgeCollection);
            FitWindow();
            RefreshWindow();
            RefreshEntry();
        }

        private void FitWindow()
        {
            var shell = (RectTransform)safeArea.transform;
            var nav = (RectTransform)hero.view.tabs[0].transform;
            var top = shell.InverseTransformPoint(nav.TransformPoint(new Vector2(nav.rect.center.x, nav.rect.yMax)));
            float bottom = Mathf.Clamp(Rect.PointToNormalized(shell.rect, top).y, .058f, .16f);
            float aspect = shell.rect.height / Mathf.Max(1, shell.rect.width);
            float tall = Mathf.InverseLerp(16f / 9, 2622f / 1206, aspect);
            LowerWindowLayout.Bounds(window.panel, .022f, bottom, .978f, Mathf.Lerp(.875f, .865f, tall));
            CanvasDimmer.Fit(window.inputBlocker);
            CanvasDimmer.Fit(window.shade, window.panel);
            window.Fit(aspect);
        }

        private void RefreshWindow()
        {
            if (root.Session is { } session)
                window.Refresh(session.ReadPets(), session.PetIncubationRemaining, session.ReadRewards().Balance);
        }

        private void Claim(int slot, ulong id)
        {
            var session = root.Session;
            if (session == null || session.PetIncubationRemaining(slot) > TimeSpan.Zero) return;
            var before = session.ReadPets();
            if (ExecutePopup(PetAction.Claim, slot, id, default, null).Status != CommandStatus.Applied)
            {
                hero.view.feedback.text = PetsWindow.T("Не удалось забрать питомца", "Could not claim the pet");
                return;
            }
            var after = session.ReadPets();
            if (after.LifetimeObtained <= before.LifetimeObtained) return;
            var received = after.Instances.Keys.FirstOrDefault(key => !before.Instances.ContainsKey(key));
            if (received != 0) window.Reward(received);
        }

        private CommandResult ExecutePopup(PetAction action, int slot, ulong id, PetRarity egg, IEnumerable<ulong> selected)
        {
            var result = Execute(action, slot, id, egg, selected);
            RefreshWindow();
            RefreshEntry();
            return result;
        }

        private (bool Available, bool Busy, string Error) ReadAdvertisement(ulong incubationId)
        {
            var ads = root.Advertisements;
            var state = root.Session.ReadAdvertisements();
            var attempt = state.Attempt;
            bool matching = attempt?.Placement == GameSession.PetIncubationAdPlacement &&
                attempt.TargetId == incubationId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string error = matching && (attempt.State is AdvertisementState.Failed or AdvertisementState.Cancelled or
                AdvertisementState.Abandoned) ? "AdNotConfirmed" : null;
            return (ads?.AvailableFor(GameSession.PetIncubationAdPlacement) == true,
                ads?.Busy == true || state.Pending, error);
        }

        private CommandResult Execute(PetAction action, int slot = 0, ulong id = 0, PetRarity egg = default,
            IEnumerable<ulong> selected = null) =>
            root.Execute(new PetCommand(Guid.NewGuid().ToString("N"), root.CommandRevision, action, egg: egg,
                slot: slot, targetId: id, selectedPets: selected));

        private void Close()
        {
            if (window && window.gameObject.activeSelf) window.gameObject.SetActive(false);
        }

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            if (entry) entry.onClick.RemoveListener(Open);
            if (hero && hero.view)
                foreach (var tab in hero.view.tabs) if (tab) tab.onClick.RemoveListener(Close);
            if (window) Destroy(window.gameObject);
        }
    }
}

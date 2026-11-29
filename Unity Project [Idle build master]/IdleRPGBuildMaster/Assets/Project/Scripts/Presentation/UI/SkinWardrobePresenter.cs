using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SkinWardrobePresenter : MonoBehaviour
    {
        HeroScreenPresenter hero;
        ISkinContentPort port;
        SkinWardrobePresentation presentation;
        SafeAreaRoot safeArea;
        SkinWardrobeWindow window;
        Button entry;
        GameObject badge;
        float nextRead;

        internal void Initialize(HeroScreenPresenter presenter, ISkinContentPort skinPort)
        {
            hero = presenter;
            port = skinPort;
            presentation = Resources.Load<SkinWardrobePresentation>("SkinWardrobePresentation");
            safeArea = hero.view.GetComponentInParent<SafeAreaRoot>() ?? hero.view.GetComponentInChildren<SafeAreaRoot>(true);
            if (!presentation || !safeArea) return;
            var layout = hero.view.GetComponent<UnifiedCombatHeaderLayout>();
            entry = layout && layout.wardrobe ? layout.wardrobe.GetComponent<Button>() :
                Instantiate(presentation.entry, hero.view.transform);
            badge = entry.transform.Find("New")?.gameObject;
            entry.onClick.AddListener(Open);
        }

        void Update()
        {
            if (!entry) return;
            entry.gameObject.SetActive(hero.SeasonEntryVisible && !SeasonEventWindow.BlocksCancel);
            if (Time.unscaledTime < nextRead) return;
            nextRead = Time.unscaledTime + .35f;
            RefreshBadge();
            if (window && window.isActiveAndEnabled) window.Refresh(Ordered(port.ReadWardrobe()));
        }

        void Open()
        {
            if (!hero.SeasonEntryVisible || SeasonEventWindow.BlocksCancel || InformationPopup.BlocksCancel) return;
            if (!window) window = Instantiate(presentation.window, safeArea.transform);
            if (window.isActiveAndEnabled) return;
            window.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
            window.Open(Ordered(port.ReadWardrobe()), id => Apply(() => port.MarkSkinViewed(id)),
                id => Apply(() => port.EquipSkin(id)));
        }

        void Apply(Func<CommandResult> command)
        {
            var result = command();
            window.ShowFeedback(result.Status == CommandStatus.Rejected ? result.Reason : null);
            window.Refresh(Ordered(port.ReadWardrobe()));
            RefreshBadge();
        }

        void RefreshBadge()
        {
            if (badge) badge.SetActive(port.HasUnseenSkins);
            else RewardNotification.Set(entry.transform, "NewSkinNotification", port.HasUnseenSkins, 22);
        }

        static SkinWardrobeData Ordered(SkinWardrobeData data) => new(
            data.Skins.OrderBy(s => Order(s.Id)).ThenBy(s => s.Id).ToArray(), data.Equipped, data.Totals);

        static int Order(ContentId id) => id.Value switch
        {
            null => 0,
            "skin.battle_veteran" => 1,
            "skin.snowman" => 2,
            "skin.royal_champion" => 3,
            "skin.astral_champion" => 4,
            "skin.christmas_defender" => 5,
            _ => 6
        };
    }
}

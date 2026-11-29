using System;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SkinWardrobeCard : MonoBehaviour
    {
        public Button button;
        public Image plate, selection, portrait, status, statusIcon, equippedMark, newMark;
        public TMP_Text skinName, statusLabel;
        public Sprite normalPlate, lockedPlate, ownedStatus, equippedStatus, lockedStatus, check, padlock;

        public ContentId Id { get; private set; }
        public event Action<ContentId> Clicked;

        void Awake() => button.onClick.AddListener(() => Clicked?.Invoke(Id));

        public void Bind(WardrobeSkin skin, Sprite artwork, string name, ContentId selected, ContentId equipped)
        {
            Id = skin.Id;
            bool wearing = equipped == skin.Id;
            plate.sprite = skin.Owned ? normalPlate : lockedPlate;
            selection.enabled = selected == skin.Id;
            portrait.sprite = artwork;
            portrait.color = skin.Owned ? Color.white : new Color(.86f, .81f, .79f, 1);
            equippedMark.enabled = wearing;
            newMark.enabled = skin.Owned && skin.Unseen;
            skinName.text = name;
            skinName.color = skin.Owned ? new Color(.17f, .09f, .05f) : Color.white;
            status.sprite = wearing ? equippedStatus : skin.Owned ? ownedStatus : lockedStatus;
            statusIcon.sprite = skin.Owned ? check : padlock;
            statusLabel.text = SkinWardrobeWindow.T(wearing ? "equipped" : skin.Owned ? "owned" : "locked");
            statusLabel.color = wearing || !skin.Owned ? Color.white : new Color(.045f, .26f, .10f);
        }
    }
}

using System;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using UnityEngine;

namespace IBM.Presentation
{
    // Small playable shell over the session. Layout, typography and palette come from Interface SO.
    [RequireComponent(typeof(GameRoot))]
    public sealed class GameplayHud : MonoBehaviour
    {
        private GameRoot _root;
        private GUIStyle _label;
        private GUIStyle _button;
        private Vector2 _scroll;
        private int _tab;
        private string _feedback = "";
        private float _margin, _row, _tabs, _gap, _font, _scrollbar;
        private readonly string[] _tabsText = { "Combat", "Stats", "Powers", "Gear", "World" };

        private void Start()
        {
            _root = GetComponent<GameRoot>();
            var ui = _root.Interface;
            _margin = ui.RequireMeasure("hud.margin", InterfaceMeasureKind.Pixels);
            _row = ui.RequireMeasure("hud.row_height", InterfaceMeasureKind.Pixels);
            _tabs = ui.RequireMeasure("hud.tab_height", InterfaceMeasureKind.Pixels);
            _gap = ui.RequireMeasure("hud.gap", InterfaceMeasureKind.Pixels);
            _font = ui.RequireMeasure("hud.font_size", InterfaceMeasureKind.Pixels);
            _scrollbar = ui.RequireMeasure("hud.scrollbar_width", InterfaceMeasureKind.Pixels);
        }

        private void OnGUI()
        {
            if (_root == null || _root.Session == null) return;
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(_font), wordWrap = true };
                _label.normal.textColor = _root.Interface.RequireColor("hud.text");
                _button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(_font) };
                _button.normal.textColor = _root.Interface.RequireColor("hud.button_text");
            }
            var state = _root.Session.CaptureAtSafePoint();
            float width = Screen.width - _margin * 2;
            float tabWidth = width / _tabsText.Length;
            for (int i = 0; i < _tabsText.Length; i++)
                if (GUI.Button(new Rect(_margin + i * tabWidth, _margin, tabWidth, _tabs),
                    _tabsText[i], _button)) _tab = i;
            float top = _margin + _tabs + _gap;
            float height = Screen.height - top - _margin;
            var viewport = new Rect(_margin, top, width, height);
            int rows = 3;
            switch (_tab)
            {
                case 0: rows += 4 + state.Combat.Actors.Count; break;
                case 1: rows += 6; break;
                case 2: rows += 2 + state.Run.OwnedPowers.Count + state.Run.PendingPowerOffer.Count; break;
                case 3: rows += 1 + state.Run.Inventory.Count * 2 + state.Run.EquippedItems.Count; break;
                case 4:
                    foreach (var location in _root.Content.Locations.Values) rows += location.StageIds.Count;
                    break;
            }
            var content = new Rect(0, 0, width - _scrollbar,
                Mathf.Max(height, rows * (_row + _gap)));
            _scroll = GUI.BeginScrollView(viewport, _scroll, content);
            float y = 0;
            Row(ref y, "Stage: " + state.Run.SelectedStageId + "    EXP: " + state.Run.Exp);
            if (!string.IsNullOrEmpty(_feedback)) Row(ref y, _feedback);
            switch (_tab)
            {
                case 0: Combat(state, ref y); break;
                case 1: Stats(state, ref y); break;
                case 2: Powers(state, ref y); break;
                case 3: Gear(state, ref y); break;
                case 4: World(state, ref y); break;
            }
            GUI.EndScrollView();
        }

        private void Combat(GameState state, ref float y)
        {
            var stage = _root.Content.Stages[state.Run.SelectedStageId];
            state.Run.StageRequiredClears.TryGetValue(stage.Id, out long clears);
            Row(ref y, "Progress: " + clears + " / " + stage.BaseRequiredEncounters);
            Row(ref y, state.Combat.Active ? "Battle in progress" : "Between battles");
            foreach (var actor in state.Combat.Actors)
                Row(ref y, (actor.IsHero ? "Hero" : actor.DefinitionId.Value) +
                    "  " + actor.Hp + " / " + actor.MaxHp + "  " + actor.Life);
            if (!string.IsNullOrEmpty(state.Combat.Boss.PhaseId.Value))
                Row(ref y, "Boss: " + state.Combat.Boss.PhaseId);
            Button(ref y, state.Run.AutoPush ? "Auto Push: On" : "Auto Push: Off", () =>
                Issue(new SetAutoPushCommand(Operation(), state.Revision, !state.Run.AutoPush)));
        }

        private void Stats(GameState state, ref float y)
        {
            var primary = PrimaryStatProgression.Resolve(state.Run, _root.Balance);
            Row(ref y, "STR " + primary.Strength + "    VIT " + primary.Vitality);
            Row(ref y, "AGI " + primary.Agility + "    DEX " + primary.Dexterity);
            foreach (PrimaryStatKind stat in Enum.GetValues(typeof(PrimaryStatKind)))
            {
                state.Run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(stat), out long owned);
                var cost = PrimaryStatProgression.Cost(stat, owned + 1, _root.Balance);
                Button(ref y, "Buy " + stat + "  (" + cost + " EXP)", () =>
                    Issue(new BuyStatUpgradeCommand(Operation(), state.Revision, stat)));
            }
        }

        private void Powers(GameState state, ref float y)
        {
            Row(ref y, "Owned Powers: " + state.Run.OwnedPowers.Count);
            foreach (var power in state.Run.OwnedPowers) Row(ref y, power.Value);
            if (state.Run.PendingPowerOffer.Count == 0)
            {
                if (state.Run.PendingPowerChoiceMilestones.Count != 0)
                    Row(ref y, "Power offer pending");
                return;
            }
            Row(ref y, "Choose one Power:");
            foreach (var power in state.Run.PendingPowerOffer)
            {
                var selected = power;
                Button(ref y, selected.Value, () =>
                    Issue(new ChoosePowerCommand(Operation(), state.Revision, selected)));
            }
        }

        private void Gear(GameState state, ref float y)
        {
            Row(ref y, "Inventory: " + state.Run.Inventory.Count);
            foreach (var item in state.Run.Inventory)
            {
                var entry = item;
                string slot = _root.Content.Items[item.DefinitionId].Slot;
                Row(ref y, item.DefinitionId + " / " + slot + " / Lv " + item.ItemLevel +
                    " / " + item.Rarity + " / #" + item.InstanceId);
                Button(ref y, "Equip #" + item.InstanceId, () =>
                    Issue(new EquipItemCommand(Operation(), state.Revision, entry.InstanceId)));
            }
            foreach (var pair in state.Run.EquippedItems)
            {
                string slot = pair.Key;
                Button(ref y, "Unequip " + slot, () =>
                    Issue(new UnequipItemCommand(Operation(), state.Revision, slot)));
            }
        }

        private void World(GameState state, ref float y)
        {
            foreach (var location in _root.Content.Locations.Values)
                for (int index = 0; index < location.StageIds.Count; index++)
                {
                    var stageId = location.StageIds[index];
                    var selected = stageId;
                    bool accessible = state.Account.DiscoveredStages.Contains(stageId) ||
                        stageId == state.Run.SelectedStageId || state.Run.CompletedStages.Contains(stageId) ||
                        (index > 0 && state.Run.CompletedStages.Contains(location.StageIds[index - 1]));
                    if (!accessible) continue;
                    Button(ref y, stageId.Value, () =>
                        Issue(new SelectStageCommand(Operation(), state.Revision, selected)));
                }
        }

        private void Row(ref float y, string text)
        {
            GUI.Label(new Rect(0, y, Screen.width - _margin * 2, _row), text, _label);
            y += _row + _gap;
        }

        private void Button(ref float y, string label, Action action)
        {
            if (GUI.Button(new Rect(0, y, Screen.width - _margin * 2, _row), label, _button)) action();
            y += _row + _gap;
        }

        private void Issue(GameCommand command)
        {
            var result = _root.Execute(command);
            _feedback = result.Status == CommandStatus.Applied ? "" : result.Reason;
        }

        private static string Operation() => Guid.NewGuid().ToString("N");
    }
}

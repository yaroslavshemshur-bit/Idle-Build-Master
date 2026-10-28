using System;
using System.Collections.Generic;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor
{
    // A transient fixture for rendered QA. The real GameRoot is inactive before Play,
    // so no player save is loaded, progressed or written.
    public static class LocalizationDisplayChecks
    {
        public static void Prepare()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var root = UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            if (root == null || !root.gameObject.activeSelf) throw new InvalidOperationException("Open HeroScreen with its GameRoot active.");
            root.gameObject.SetActive(false);
        }

        public static void Bind()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play after Prepare.");
            var authored = AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var operations = new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation)));
            var content = authored.Compile(operations, balance);
            var versions = new VersionStamp(GameSnapshotDto.CurrentSchemaVersion, 1, 1, Pcg32.AlgorithmVersion, authored.contentVersion);
            var state = (GameState)typeof(GameRoot).GetMethod("NewGame", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { content, versions });
            var data = new GameSession(state, content).ReadHeroScreen(balance, 1);
            var actors = new List<ActorData>();
            for (int i = 0; i < 7; i++)
            {
                var actor = new ActorState { InstanceId = (ulong)(100+i), IsHero = i==0, DefinitionId = new ContentId(i==0?"hero":new[]{"goblin","guard","archer"}[(i-1)%3]), Hp = GameNumber.FromInt64(180), MaxHp = GameNumber.FromInt64(280), Life = ActorLifeState.Alive };
                actors.Add(new ActorData(actor, i==1, .65f, new List<EffectData>()));
            }
            typeof(HeroScreenData).GetProperty("Actors").SetValue(data, actors.AsReadOnly());
            typeof(HeroScreenData).GetProperty("PowerOffer").SetValue(data, Array.Empty<string>());
            var presenter = UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
            presenter.Bind(new PreviewPort(data));
            var portrait = presenter.gameObject.AddComponent<DesktopPortraitWindow>();
            portrait.editorPreview = true;
            portrait.Initialize(presenter);
        }

        public static void RestoreRoot()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before restoring.");
            foreach (var root in Resources.FindObjectsOfTypeAll<GameRoot>())
                if (root.gameObject.scene.IsValid() && root.gameObject.scene.isLoaded) root.gameObject.SetActive(true);
        }

        private sealed class PreviewPort : IHeroScreenPort
        {
            private readonly HeroScreenData data;
            public PreviewPort(HeroScreenData value) { data=value; }
            public HeroScreenData Read(int mode) => data;
            public CommandResult Buy(PrimaryStatKind stat,long count) => throw new InvalidOperationException("Preview: gameplay commands disabled.");
            public CommandResult AutoPush(bool value) => throw new InvalidOperationException("Preview: gameplay commands disabled.");
            public CommandResult Choose(string id) => throw new InvalidOperationException("Preview: gameplay commands disabled.");
        }
    }
}

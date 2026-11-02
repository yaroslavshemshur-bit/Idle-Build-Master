using System.Linq;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class CE23AudioTests
    {
        sealed class Store : IUserSettingsStore
        {
            public string Json;
            public string Read() => Json;
            public void Write(string value) { Json = value; }
        }
        [Test] public void HighAttackSpeedDropsExcessInsteadOfQueuingIt()
        {
            var gate = new AudioCueLimiter();
            Assert.That(gate.Acquire("hit", 1, .15), Is.EqualTo(1));
            for (int i = 0; i < 10000; i++) Assert.That(gate.Acquire("hit", 1, .15), Is.EqualTo(-1));
            Assert.That(gate.Acquire("hero.hit", 1.1, .18), Is.EqualTo(-1));
            Assert.That(gate.Acquire("hero.hit", 1.13, .18), Is.EqualTo(2));
            Assert.That(gate.Acquire("hit", 1.3, .15), Is.GreaterThan(0));
        }
        [Test] public void CombatCannotConsumeTheReservedUiVoice()
        {
            var gate = new AudioCueLimiter();
            Assert.That(gate.Acquire("hit", 0, 10), Is.EqualTo(1));
            Assert.That(gate.Acquire("hit", .2, 10), Is.EqualTo(2));
            Assert.That(gate.Acquire("hit", .4, 10), Is.EqualTo(3));
            Assert.That(gate.Acquire("hit", .6, 10), Is.EqualTo(-1));
            Assert.That(gate.Acquire("ui.click", .6, .1), Is.Zero);
            Assert.That(gate.Acquire("ui.confirm", .6, .2), Is.Zero);
            Assert.That(gate.Acquire("ui.click", .7, .1), Is.EqualTo(-1));
        }
        [TestCase(null)] [TestCase("")] [TestCase("unknown")]
        public void UnknownCueDoesNotOccupyAnyVoice(string id)
        {
            var gate = new AudioCueLimiter();
            Assert.That(gate.Acquire(id, 0, 1), Is.EqualTo(-1));
            Assert.That(gate.Acquire("ui.click", 0, 1), Is.Zero);
        }
        [TestCase(double.NaN)] [TestCase(double.PositiveInfinity)] [TestCase(-1)]
        public void InvalidTimeIsRejected(double time)
        { Assert.That(new AudioCueLimiter().Acquire("hit", time, 1), Is.EqualTo(-1)); }
        [Test] public void LifecycleClearDoesNotReplayOrKeepOldCooldowns()
        {
            var gate = new AudioCueLimiter(); gate.Acquire("hit", 5, 10); gate.Clear();
            Assert.That(gate.Acquire("hit", 5, .1), Is.EqualTo(1));
        }
        [Test] public void RebindKeepsPoolBoundedAndReleasesOldSettings()
        {
            var root = new GameObject("AudioTest");
            var catalog = ScriptableObject.CreateInstance<SettingsScreenCatalog>();
            try
            {
                var audio = root.AddComponent<GameAudioManager>();
                var old = new UserSettingsService(new Store(), new UserSettings());
                var store = new Store(); var current = new UserSettingsService(store, new UserSettings());
                audio.Bind(catalog, old);
                for (int i = 0; i < 10; i++) audio.Bind(catalog, current);
                Assert.That(root.GetComponents<AudioSource>().Length, Is.EqualTo(5));
                current.Update(s => s.sound = .23f);
                old.Update(s => s.sound = .9f);
                Assert.That(audio.soundSource.volume, Is.EqualTo(.23f));
                Assert.That(new UserSettingsService(store, new UserSettings()).Current.sound, Is.EqualTo(.23f));
                current.Update(s => s.sound = 0);
                Assert.That(root.GetComponents<AudioSource>().Where(s => s != audio.musicSource).All(s => s.volume == 0), Is.True);
                Assert.That(new UserSettingsService(store, new UserSettings()).Current.sound, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(catalog); }
        }
        [TestCase(false)] [TestCase(true)]
        public void LifecycleTeardownDestroysOnlyItsOwnedSources(bool authoredSources)
        {
            var root = new GameObject("AudioTest");
            var catalog = ScriptableObject.CreateInstance<SettingsScreenCatalog>();
            try
            {
                var audio = root.AddComponent<GameAudioManager>();
                if (authoredSources) { audio.musicSource = root.AddComponent<AudioSource>(); audio.soundSource = root.AddComponent<AudioSource>(); }
                audio.Bind(catalog, new UserSettingsService(new Store(), new UserSettings()));
                Assert.That(root.GetComponents<AudioSource>().Length, Is.EqualTo(5));
                // Emulate runtime provisioning without opening Play Mode.
                typeof(GameAudioManager).GetField("ownedListener", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(audio, root.AddComponent<AudioListener>());
                // EditMode does not Awake ordinary behaviours, so dispatch the lifecycle explicitly.
                typeof(GameAudioManager).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(audio, null);
                Object.DestroyImmediate(audio);
                Assert.That(root.GetComponents<AudioSource>().Length, Is.EqualTo(authoredSources ? 2 : 0));
                Assert.That(root.GetComponents<AudioListener>().Length, Is.Zero);
                Assert.That(root.GetComponents<UiAudioBindings>().Length, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(catalog); }
        }
        [Test] public void ReusedAndNewButtonsHaveExactlyOneBinding()
        {
            var root = new GameObject("AudioTest"); var child = new GameObject("Button", typeof(RectTransform), typeof(Button));
            child.transform.SetParent(root.transform);
            try
            {
                var audio = root.AddComponent<GameAudioManager>();
                var bindings = root.AddComponent<UiAudioBindings>();
                for (int i = 0; i < 5; i++) bindings.Bind(audio);
                Assert.That(child.GetComponents<UiAudioClick>().Length, Is.EqualTo(1));
                var late = new GameObject("Late", typeof(RectTransform), typeof(Button)); late.transform.SetParent(root.transform);
                bindings.Refresh(); Assert.That(late.GetComponent<UiAudioClick>(), Is.Not.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void DisabledSelectableDoesNotRespondEvenWhenInteractableIsTrue()
        {
            var root=new GameObject("DisabledAudioControl",typeof(RectTransform),typeof(Button));
            try
            {
                var audio=root.AddComponent<GameAudioManager>();var button=root.GetComponent<Button>();var cue=root.AddComponent<UiAudioClick>();cue.Bind(button,audio);
                Assert.That(cue.CanRespond,Is.True);button.enabled=false;
                Assert.That(button.interactable,Is.True);Assert.That(cue.CanRespond,Is.False);
                button.enabled=true;button.interactable=false;Assert.That(cue.CanRespond,Is.False);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test] public void ProductionCatalogHasAllFiveShortMonoCues()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SettingsScreenCatalog>("Assets/Project/Content/Authoring/Presentation/SettingsScreenCatalog.asset");
            foreach (var id in new[] { "ui.click", "hit", "hero.hit", "ui.confirm", "ui.reject" })
            {
                var clip = catalog.Sound(id); Assert.That(clip, Is.Not.Null, id);
                Assert.That(clip.channels, Is.EqualTo(1)); Assert.That(clip.length, Is.InRange(.05f, .3f));
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            }
        }
    }
}

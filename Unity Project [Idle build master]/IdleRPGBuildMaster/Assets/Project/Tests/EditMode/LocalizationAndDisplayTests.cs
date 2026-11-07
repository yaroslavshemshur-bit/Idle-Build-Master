using System.Linq;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class LocalizationAndDisplayTests
    {
        [Test]
        public void TablesCoverEverySupportedLanguageAndEveryAuthoredScreenLabel()
        {
            var ru = GameLocalization.ReadTable("ru");
            var en = GameLocalization.ReadTable("en");
            CollectionAssert.AreEquivalent(ru.Keys, en.Keys);
            foreach (var code in GameLocalization.SupportedLanguages)
            {
                var table = GameLocalization.ReadTable(code);
                CollectionAssert.AreEquivalent(en.Keys, table.Keys, code);
                Assert.That(table["procedural-weapon"], Is.Not.Empty, code);
                if (code != "en") Assert.That(table["C025.rule"], Is.Not.EqualTo(en["C025.rule"]), code);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            Assert.That(prefab, Is.Not.Null);
            foreach (var label in prefab.GetComponentsInChildren<UiCatalogLabel>(true))
                Assert.That(ru.ContainsKey(label.key), Is.True, "Untranslated UI label: " + label.key);
            var catalog = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            foreach (var entry in catalog.entries.Where(e => e.id.StartsWith("location-") || e.id.StartsWith("P00") || e.id.StartsWith("P010")))
                Assert.That(ru.ContainsKey(entry.id), Is.True, "Untranslated content: " + entry.id);
        }

        [TestCase("ru", "Умения")][TestCase("en", "Skills")][TestCase("de", "Fähigkeiten")]
        [TestCase("es", "Habilidades")][TestCase("fr", "Compétences")][TestCase("pt-BR", "Habilidades")]
        [TestCase("zh-Hans", "技能")][TestCase("ja", "スキル")][TestCase("ko", "스킬")]
        public void SkillLabelsAreDistinctFromStrengthAndOrdinaryGearUsesSlotNames(string language,string label)
        {
            var table=GameLocalization.ReadTable(language);
            Assert.That(table["tab.2"],Is.EqualTo(label));
            Assert.That(table["powers.browser.title"],Is.EqualTo(label));
            Assert.That(table["r03.source.power"],Is.Not.EqualTo(table["r03.primary.0"]));
            foreach(var slot in new[]{"Weapon","Head","Chest","Gloves","Boots","Accessory"})
                Assert.That(table["procedural-"+slot.ToLowerInvariant()],Is.EqualTo(table["equipment.item."+slot]));
        }

        [Test]
        public void RequestedLocalesHaveDistinctTerminologyAndLocaleNumbers()
        {
            foreach (var code in GameLocalization.SupportedLanguages.Skip(2))
            {
                var table = GameLocalization.ReadTable(code);
                Assert.That(table["participant.accuracy"], Is.Not.EqualTo("Accuracy"), code);
                Assert.That(table["r03.field.AttackSpeedRating"], Is.Not.EqualTo("Attacks per second"), code);
                Assert.That(table["participant.speed"], Is.Not.EqualTo(table["r03.field.AttackSpeedRating"]), code);
                Assert.That(UiNumber.Culture(code).Name, Is.Not.EqualTo("en-US"), code);
            }
        }

        [Test]
        public void LanguageChangePersistsNotifiesAndFallsBackWithoutChangingContentIds()
        {
            bool hadPreference = PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            string preference = PlayerPrefs.GetString(GameLocalization.PreferenceKey);
            string previous = GameLocalization.Language;
            int changes = 0;
            System.Action changed = () => changes++;
            try
            {
                GameLocalization.SetLanguage("ru");
                GameLocalization.Changed += changed;
                Assert.That(GameLocalization.Text("hero"), Is.EqualTo("Герой"));
                GameLocalization.SetLanguage("en");
                Assert.That(GameLocalization.Text("hero"), Is.EqualTo("Hero"));
                Assert.That(PlayerPrefs.GetString(GameLocalization.PreferenceKey), Is.EqualTo("en"));
                Assert.That(changes, Is.EqualTo(1));
                Assert.That(GameLocalization.Text("future.id", "Authored name"), Is.EqualTo("Authored name"));
                Assert.That(GameLocalization.Text("future.id"), Is.EqualTo("future.id"));
                Assert.That(GameLocalization.Normalize("unknown"), Is.EqualTo("en"));
            }
            finally
            {
                GameLocalization.Changed -= changed;
                GameLocalization.SetLanguage(previous);
                if (hadPreference) PlayerPrefs.SetString(GameLocalization.PreferenceKey, preference);
                else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
                PlayerPrefs.Save();
            }
        }

        [TestCase(1366, 768)]
        [TestCase(800, 600)]
        [TestCase(1920, 1080)]
        [TestCase(3840, 2160)]
        public void StartupWindowFitsSmallAndLargeWorkAreas(int width, int height)
        {
            var size = DesktopPortraitWindow.FitWindow(width - 48, height - 96);
            Assert.That(size.x, Is.LessThanOrEqualTo(width - 48));
            Assert.That(size.y, Is.LessThanOrEqualTo(height - 96));
            Assert.That((float)size.x / size.y, Is.EqualTo(DesktopPortraitWindow.Aspect).Within(.002f));
        }

        [TestCase(1600, 900)]
        [TestCase(400, 1000)]
        [TestCase(450, 975)]
        [TestCase(800, 600)]
        public void ResizingKeepsCenteredPortraitAreaInsideWindow(int width, int height)
        {
            var viewport = DesktopPortraitWindow.FitViewport(width, height);
            Assert.That(viewport.width * width / (viewport.height * height), Is.EqualTo(DesktopPortraitWindow.Aspect).Within(.0001f));
            Assert.That(viewport.center.x, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(viewport.center.y, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(viewport.xMin >= 0 && viewport.yMin >= 0 && viewport.xMax <= 1 && viewport.yMax <= 1, Is.True);
        }
    }
}

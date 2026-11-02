using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE14UnlockHintTests
    {
        [TestCase("ru")][TestCase("en")]
        public void EveryShippedPowerHasAnExplicitLocalizedUnlockCondition(string language)
        {
            var table=GameLocalization.ReadTable(language);
            for(int i=1;i<=100;i++)Assert.That(table["P"+i.ToString("000")+".unlock"],Is.Not.Empty);
            StringAssert.Contains(language=="ru"?"сброс":"reset",table["P004.unlock"]);
            StringAssert.Contains("1000",table["P014.unlock"]);
            StringAssert.Contains("10000",table["P025.unlock"]);
        }
        [TestCase("ru")][TestCase("en")]
        public void OnlyLockedCardsExplainTheUnlockWithoutChangingOfferData(string language)
        {
            bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);string saved=PlayerPrefs.GetString(GameLocalization.PreferenceKey);string previous=GameLocalization.Language;
            try
            {
                GameLocalization.SetLanguage(language);
                var locked=new PowerChoiceCardData("P014","P014","P014.description","P014",1,1,statusKey:"powers.browser.locked");
                var available=new PowerChoiceCardData("P014","P014","P014.description","P014",1,1,statusKey:"powers.browser.unlocked");
                var choice=new PowerChoiceCardData("P014","P014","P014.description","P014",1,1);
                string hint=GameLocalization.Text("P014.unlock");
                StringAssert.Contains(hint,locked.Description);
                StringAssert.DoesNotContain(hint,available.Description);StringAssert.DoesNotContain(hint,choice.Description);
                StringAssert.DoesNotContain(".unlock",locked.Description);
                Assert.That(locked.Id,Is.EqualTo("P014"));Assert.That(locked.Level,Is.EqualTo(1));
            }
            finally
            {
                GameLocalization.SetLanguage(previous);
                if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,saved);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
                PlayerPrefs.Save();
            }
        }
    }
}

using System.Collections.Generic;
using System.Globalization;
using IBM.Application;
using IBM.Domain;

namespace IBM.Presentation.UI
{
    public static class PowerDescriptionText
    {
        // Sentences describe real effect operations; every numeric token comes from content.
        public static string Format(PowerDescriptionData power)
        {
            string authored = GameLocalization.Text(power.Id + ".detail", "");
            if (authored.Length != 0) return authored;
            var lines=new List<string>();
            foreach(var effect in power.Effects)
            {
                string text=GameLocalization.Text(effect.Id+".format")
                    .Replace("×{magnitude}",UiNumber.Multiplier(effect.Magnitude,GameLocalization.Language))
                    .Replace("{magnitude}",UiNumber.Format(effect.Magnitude))
                    .Replace("{percent}",UiNumber.Format(effect.Magnitude.Multiply(GameNumber.FromInt64(100))))
                    .Replace("{chance}",(effect.Probability*100).ToString("0.#",UiNumber.Culture(GameLocalization.Language)))
                    .Replace("{duration}",(effect.Duration.Microseconds/1000000d).ToString("0.#",UiNumber.Culture(GameLocalization.Language)))
                    .Replace("{cooldown}",(effect.Cooldown.Microseconds/1000000d).ToString("0.#",UiNumber.Culture(GameLocalization.Language)));
                lines.Add(text);
            }
            if(power.ExpMultiplier!=GameNumber.One)lines.Add(GameLocalization.Text("power.effect.exp")
                .Replace("×{multiplier}",UiNumber.Multiplier(power.ExpMultiplier,GameLocalization.Language))
                .Replace("{multiplier}",UiNumber.Format(power.ExpMultiplier)));
            return string.Join(" ",lines);
        }
    }
}

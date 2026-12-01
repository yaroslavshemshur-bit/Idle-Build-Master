using System;
using IBM.Domain;
using UnityEngine;

namespace IBM.Presentation.UI
{
    internal static class PetSpeciesArt
    {
        public static (Sprite Portrait, Sprite World) Load(ContentId species)
        {
            string id = species.Value;
            string folder = id.StartsWith("pet_", StringComparison.Ordinal) ? id.Substring(4) : id;
            Sprite portrait = null, world = null;
            foreach (var sprite in Resources.LoadAll<Sprite>("PetsUI/Species/" + folder))
            {
                if (sprite.name.EndsWith("_Portrait", StringComparison.Ordinal)) portrait = sprite;
                else if (sprite.name.EndsWith("_Sprite", StringComparison.Ordinal)) world = sprite;
            }
            return (portrait, world);
        }
    }
}

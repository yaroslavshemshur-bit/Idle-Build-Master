using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class EquipmentIconIntegrationTests
    {
        const string Content="Assets/Project/Content/Authoring/Presentation/";
        const string Art="Assets/Project/Art/UI/EquipmentIcons/";
        EquipmentScreenCatalog Gear=>AssetDatabase.LoadAssetAtPath<EquipmentScreenCatalog>(Content+"EquipmentScreenCatalog.asset");

        [TestCase("procedural-weapon","Weapon","item_procedural_weapon")]
        [TestCase("procedural-head","Head","item_procedural_head")]
        [TestCase("procedural-chest","Chest","item_procedural_chest")]
        [TestCase("procedural-gloves","Gloves","item_procedural_gloves")]
        [TestCase("procedural-boots","Boots","item_procedural_boots")]
        [TestCase("procedural-accessory","Accessory","item_procedural_accessory")]
        [TestCase("hobgoblin-bulwark","Accessory","item_hobgoblin_bulwark")]
        [TestCase("goblin-warhorn","Head","item_goblin-warhorn")]
        [TestCase("quarry-mail","Chest","item_quarry-mail")]
        [TestCase("raider-blade","Weapon","item_raider-blade")]
        [TestCase("citadel-greaves","Boots","item_citadel-greaves")]
        [TestCase("amber-bough","Weapon","item_amber-bough")]
        [TestCase("grove-crown","Head","item_grove-crown")]
        [TestCase("frostguard","Chest","item_frostguard")]
        [TestCase("winterstep","Boots","item_winterstep")]
        [TestCase("sunstone-edge","Weapon","item_sunstone-edge")]
        [TestCase("solar-focus","Accessory","item_solar-focus")]
        [TestCase("elder-root","Gloves","item_elder-root")]
        [TestCase("ruin-helm","Head","item_ruin-helm")]
        public void RealCardUsesDedicatedImportedItemArt(string id,string slotId,string file)
        {
            var path=Art+file+".png";var expected=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.That(expected,Is.Not.Null);
            var source=File.ReadAllBytes(path);
            int width=source[16]<<24|source[17]<<16|source[18]<<8|source[19];
            int height=source[20]<<24|source[21]<<16|source[22]<<8|source[23];
            Assert.That(expected.rect.size,Is.EqualTo(new Vector2(width,height)));
            Assert.That(expected.texture.width,Is.EqualTo(width));Assert.That(expected.texture.height,Is.EqualTo(height));
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.spriteImportMode,Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.alphaIsTransparency,Is.True);Assert.That(importer.mipmapEnabled,Is.False);
            Assert.That(importer.textureCompression,Is.EqualTo(TextureImporterCompression.Uncompressed));
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            Assert.That(settings.spriteMeshType,Is.EqualTo(SpriteMeshType.FullRect));
            var gear=Gear;var slot=gear.slots.Single(x=>x.id==slotId);
            Assert.That(gear.ItemSprite(id),Is.SameAs(expected));
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/EquipmentScreen/EquipmentCard.prefab");
            try
            {
                var card=root.GetComponent<EquipmentCardView>();
                card.Bind(gear,slot,new EquippedItemData(slotId,id,7,70,ItemRarity.Common,id!="hobgoblin-bulwark",
                    Array.Empty<EquipmentStatData>(),Array.Empty<string>()));
                Assert.That(card.itemIcon.sprite,Is.SameAs(expected));Assert.That(card.itemIcon.color,Is.EqualTo(Color.white));
                Assert.That(card.slotIcon.sprite,Is.SameAs(gear.ItemSprite("procedural-"+slotId.ToLowerInvariant())));
                Assert.That(card.empty.gameObject.activeSelf,Is.False);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        [Test] public void UnknownAndEmptyItemsKeepTheCorrectSlotFallback()
        {
            var gear=Gear;var slot=gear.slots.Single(x=>x.id=="Accessory");
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/EquipmentScreen/EquipmentCard.prefab");
            try
            {
                var card=root.GetComponent<EquipmentCardView>();
                card.Bind(gear,slot,null);
                Assert.That(card.itemIcon.sprite,Is.SameAs(gear.ItemSprite("procedural-accessory")));
                Assert.That(card.itemIcon.color.a,Is.EqualTo(.24f));Assert.That(card.empty.gameObject.activeSelf,Is.True);
                card.Bind(gear,slot,new EquippedItemData("Accessory","unknown-future-item",9,1,ItemRarity.Common,true,
                    Array.Empty<EquipmentStatData>(),Array.Empty<string>()));
                Assert.That(card.itemIcon.sprite,Is.SameAs(slot.placeholder));Assert.That(card.itemIcon.color.a,Is.EqualTo(1));
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        [Test] public void NamedAccessorySharesArtAcrossEquipmentQueueWorldAndCollection()
        {
            var gear=Gear;
            var named=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"item_hobgoblin_bulwark.png");
            Assert.That(named,Is.Not.Null);Assert.That(named,Is.Not.SameAs(gear.ItemSprite("procedural-accessory")));
            Assert.That(gear.slots.Select(x=>x.id),Is.EquivalentTo(new[]{"Weapon","Head","Chest","Gloves","Boots","Accessory"}));
            var swap=AssetDatabase.LoadAssetAtPath<EquipmentSwapCatalog>(Content+"EquipmentSwapCatalog.asset");
            Assert.That(swap.equipment,Is.SameAs(gear));Assert.That(swap.equipment.ItemSprite("hobgoblin-bulwark"),Is.SameAs(named));
            var world=AssetDatabase.LoadAssetAtPath<WorldScreenCatalog>(Content+"WorldScreenCatalog.asset");
            var collections=AssetDatabase.LoadAssetAtPath<CollectionsCatalog>(Content+"CollectionsCatalog.asset");
            Assert.That(world.Sprite("hobgoblin-bulwark"),Is.SameAs(named));Assert.That(collections.Icon("C005"),Is.SameAs(named));
            Assert.That(world.art.Count(x=>x.id=="hobgoblin-bulwark"),Is.EqualTo(1));
            Assert.That(gear.itemIcons.Select(x=>x.id).Distinct().Count(),Is.EqualTo(gear.itemIcons.Length));
        }
    }
}

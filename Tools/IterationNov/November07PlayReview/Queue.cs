var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var state=root.Session.CaptureAtSafePoint();state.Run.PendingEquipment.Clear();state.Run.Inventory.Clear();state.Run.EquippedItems.Clear();
void Item(int level){var item=new IBM.Application.ItemInstanceState{InstanceId=state.Run.NextItemSequence++,DefinitionId=new IBM.Domain.ContentId("procedural-weapon"),ItemLevel=level,Procedural=true,Rarity=IBM.Application.ItemRarity.Common,AffixIds=new[]{new IBM.Domain.ContentId("affix.strength")},SourceLocationId=new IBM.Domain.ContentId("location-01"),SaleExp=IBM.Domain.GameNumber.FromInt64(level)};state.Run.Inventory.Add(item);state.Run.PendingEquipment.Add(item.InstanceId);}
Item(12);Item(5);
typeof(IBM.Presentation.GameRoot).GetProperty("Session").SetValue(root,new IBM.Application.GameSession(state,root.Content));
hero.GetType().GetMethod("Refresh",flags).Invoke(hero,null);hero.SelectTab(1);
if(!hero.view.equipmentSwap.gameObject.activeInHierarchy||hero.view.equipmentSwap.Data.Candidate.Level!=12)throw new System.Exception("Candidate not displayed");
return new{candidate=hero.view.equipmentSwap.Data.Candidate.InstanceId,level=hero.view.equipmentSwap.Data.Candidate.Level,count=hero.PendingEquipmentCount,binding=hero.view.equipmentSwap.BindingVersion};

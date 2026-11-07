var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var swap=hero.view.equipmentSwap;var shown=swap.Data.Candidate.InstanceId;int binding=swap.BindingVersion;swap.scroll.verticalNormalizedPosition=.4f;float position=swap.scroll.verticalNormalizedPosition;
var live=(IBM.Application.GameState)typeof(IBM.Application.GameSession).GetField("_state",flags).GetValue(root.Session);
var receive=typeof(IBM.Application.GameSession).GetMethod("ReceiveEquipment",flags);
foreach(int level in new[]{100,110}){
var item=new IBM.Application.ItemInstanceState{InstanceId=live.Run.NextItemSequence++,DefinitionId=new IBM.Domain.ContentId("procedural-weapon"),ItemLevel=level,Procedural=true,Rarity=IBM.Application.ItemRarity.Common,AffixIds=new[]{new IBM.Domain.ContentId("affix.strength")},SourceLocationId=new IBM.Domain.ContentId("location-01"),SaleExp=IBM.Domain.GameNumber.FromInt64(level)};receive.Invoke(root.Session,new object[]{live,item});}
hero.GetType().GetMethod("Refresh",flags).Invoke(hero,null);
var state=root.Session.CaptureAtSafePoint();var levels=state.Run.PendingEquipment.Select(id=>state.Run.Inventory.Single(i=>i.InstanceId==id).ItemLevel).ToArray();
if(shown!=swap.Data.Candidate.InstanceId||binding!=swap.BindingVersion||!levels.SequenceEqual(new[]{12,110,100,5})||System.Math.Abs(swap.scroll.verticalNormalizedPosition-position)>.001)throw new System.Exception("Displayed card or scroll changed while receiving higher drops");
return new{candidate=shown,levels=levels,binding=binding,scroll=swap.scroll.verticalNormalizedPosition};

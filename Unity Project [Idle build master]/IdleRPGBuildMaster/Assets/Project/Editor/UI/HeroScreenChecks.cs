using System;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI {
public static class HeroScreenChecks {
 sealed class Port:IHeroScreenPort {
 public GameSession session;public BalanceCatalog balance;public CommandResult last;public IPrimaryStatTransitionPolicy transition;
 public HeroScreenData Read(int mode)=>session.ReadHeroScreen(balance,mode);
 public CommandResult Buy(PrimaryStatKind stat,long count)=>last=session.Execute(new BuyStatUpgradeCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,stat,count),purchaseBalance:balance,primaryStatTransition:transition);
 public CommandResult AutoPush(bool value)=>session.Execute(new SetAutoPushCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,value));
 public CommandResult Choose(string id)=>throw new InvalidOperationException("Not a power-choice test");
 }
 public static string Purchases(){
 var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();root.enabled=false;var baseline=root.Session.CaptureAtSafePoint();var presenter=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();string report="";
 for(int i=0;i<3;i++){
 var copy=root.Session.CaptureAtSafePoint();copy.Run.PendingPowerOffer.Clear();
 var clocks=(ICombatClockAdjustment)typeof(GameRoot).GetField("_clockAdjustment",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(root);
 var port=new Port{session=new GameSession(copy,root.Content),balance=root.Balance,transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(root.Content,root.Balance),clocks)};presenter.view.dialog.SetActive(false);presenter.Bind(port);presenter.view.modes[i].onClick.Invoke();var quote=port.Read(new[]{1,10,0}[i]).Purchases[1];var before=port.Read(1).Exp;
 if(!quote.Affordable)throw new InvalidOperationException("Test snapshot lacks EXP for mode "+i);
 presenter.view.purchases[1].GetComponent<Button>().onClick.Invoke();var after=port.Read(1).Exp;
 if(port.last.Status!=CommandStatus.Applied||after!=before.Subtract(quote.Cost))throw new InvalidOperationException("Purchase mismatch mode "+i);
 report+="mode="+new[]{1,10,0}[i]+" count="+quote.Count+" debit="+quote.Cost+"; ";
 }
 if(root.Session.CaptureAtSafePoint().Run.Exp!=baseline.Run.Exp)throw new InvalidOperationException("Live state changed");
 HeroScreenPreview.SixEnemies();return report+"live EXP unchanged";
 }
}}

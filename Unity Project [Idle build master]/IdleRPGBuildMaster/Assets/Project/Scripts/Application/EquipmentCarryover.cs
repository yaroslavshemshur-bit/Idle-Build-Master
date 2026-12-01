using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Domain;
namespace IBM.Application
{
    public sealed class CarrySelectionCommand:GameCommand
    {
        public string RunId {get;}public ulong ItemId {get;}public bool Selected {get;}
        public CarrySelectionCommand(string op,long revision,string run,ulong item,bool selected):base(op,revision){RunId=run;ItemId=item;Selected=selected;}
    }
    public static class CarryoverRules
    {
        internal static int PermanentCapacity(AccountState account)=>account.Shop.Carry+(CollectionRules.EarnedCarrySlot(account)?1:0);
        public static int Capacity(GameState s)=>PermanentCapacity(s.Account)+(s.Run.TemporaryCarry?1:0);
        public static void Validate(GameState s)
        {
            if(s.Run.CarrySelection.Count>Capacity(s)||s.Run.CarrySelection.Any(id=>id==0||!s.Run.EquippedItems.ContainsValue(id)||!s.Run.Inventory.Any(i=>i.InstanceId==id)))throw new InvalidOperationException("Invalid carry selection.");
        }
    }
    public sealed partial class GameSession
    {
        string SelectCarry(GameState draft,CarrySelectionCommand c)
        {
            if(c.RunId!=draft.Run.RunId)return "StaleRun";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(!draft.Account.ResetUnlocked)return "ResetLocked";
            if(!draft.Run.EquippedItems.ContainsValue(c.ItemId)||!draft.Run.Inventory.Any(i=>i.InstanceId==c.ItemId))return "CarryItemNotEquipped";
            if(!c.Selected){draft.Run.CarrySelection.Remove(c.ItemId);return null;}
            if(draft.Run.CarrySelection.Contains(c.ItemId))return null;
            if(draft.Run.CarrySelection.Count>=CarryoverRules.Capacity(draft))return "CarryCapacityFull";
            draft.Run.CarrySelection.Add(c.ItemId);return null;
        }
    }
    [Serializable]public sealed class CarrySaveDto
    {
        public bool temporary;public string[] selected;
        public static CarrySaveDto From(GameState s)=>new CarrySaveDto{temporary=s.Run.TemporaryCarry,selected=s.Run.CarrySelection.OrderBy(i=>i).Select(i=>i.ToString(CultureInfo.InvariantCulture)).ToArray()};
        public void Apply(GameState s)
        {s.Run.TemporaryCarry=temporary;if(selected==null)throw new InvalidOperationException("Missing carry selection.");foreach(var id in selected)if(!s.Run.CarrySelection.Add(ulong.Parse(id,NumberStyles.None,CultureInfo.InvariantCulture)))throw new InvalidOperationException("Duplicate carry item.");CarryoverRules.Validate(s);}
    }
    public sealed class CarrySaveCompatibility:ISaveCompatibilityHandler
    {
        readonly ContentCatalog catalog;
        public CarrySaveCompatibility(ContentCatalog catalog)=>this.catalog=catalog;
        public bool CanTransform(GameSnapshotDto s,VersionStamp target,string hash)=>s.schemaVersion>=3&&s.schemaVersion<=5&&s.rulesVersion==2&&target.Schema==6&&target.Rules==3&&s.numericVersion==2&&target.Numeric==2&&s.rngVersion==1&&target.Rng==1&&s.contentVersion==target.Content&&s.mechanicalHash==hash;
        public GameSnapshotDto Transform(GameSnapshotDto s,VersionStamp target,string hash)
        {
            if(!CanTransform(s,target,hash))throw new IncompatibleSaveException("Unsupported carryover migration.");
            if(s.resetUpgrades!=null)foreach(var level in s.resetUpgrades)if(level.id=="equipment"&&level.value!="0")throw new IncompatibleSaveException("Legacy equipment purchases are incompatible with R14. Original profile preserved.");
            if(!string.IsNullOrEmpty(s.resetTuningHash)&&s.resetTuningHash!=ResetTuning.LegacyHash)throw new IncompatibleSaveException("Unknown legacy reset tuning.");
            var r13=new VersionStamp(5,2,2,1,target.Content);
            if(s.schemaVersion<5)s=new ShopSaveCompatibility(catalog).Transform(s,r13,hash);
            s.ToState(catalog,r13); // Validate original rewards, items and ad receipts before activation.
            s.schemaVersion=6;s.rulesVersion=3;s.resetTuningHash=ResetTuning.Baseline.Hash;s.carry=new CarrySaveDto{selected=Array.Empty<string>()};return s;
        }
    }
}

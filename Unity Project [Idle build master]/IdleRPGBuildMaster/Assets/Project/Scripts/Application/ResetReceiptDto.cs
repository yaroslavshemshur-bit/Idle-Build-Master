using System;
using System.Collections.Generic;
using IBM.Domain;
namespace IBM.Application
{
    [Serializable] public sealed class ResetReceiptDto
    {
        public string operationId,previousRunId,newRunId;
        public NumberDto reward,balanceAfter;
        public double retention;
        public string[] powers,slots;
        public ItemDto[] equipment;
        public bool[] kept;
        public int pendingDiscarded;
        public bool unlockedIronConstitution,acknowledged;
    }
    public sealed partial class GameSnapshotDto
    {
        static ResetReceiptDto ReceiptDto(ResetReceipt receipt)
        {
            if(receipt==null)return null;
            var dto=new ResetReceiptDto{operationId=receipt.OperationId,previousRunId=receipt.PreviousRunId,newRunId=receipt.NewRunId,
                reward=N(receipt.Reward),balanceAfter=N(receipt.BalanceAfter),retention=receipt.Retention,powers=OrderedIds(receipt.Powers),
                slots=new string[receipt.Equipment.Count],equipment=new ItemDto[receipt.Equipment.Count],kept=new bool[receipt.Equipment.Count],
                pendingDiscarded=receipt.PendingDiscarded,unlockedIronConstitution=receipt.IronConstitutionUnlocked,acknowledged=receipt.Acknowledged};
            for(int i=0;i<receipt.Equipment.Count;i++)
            {
                var outcome=receipt.Equipment[i];var item=outcome.CopyItem();dto.slots[i]=outcome.Slot;dto.kept[i]=outcome.Kept;
                dto.equipment[i]=new ItemDto{instanceId=S(item.InstanceId),definitionId=item.DefinitionId.Value,itemLevel=item.ItemLevel,saleExp=ItemDto.Sale(item.SaleExp),
                    affixIds=OrderedIds(item.AffixIds),procedural=item.Procedural,rarity=(int)item.Rarity,locked=item.Locked,sourceLocationId=item.SourceLocationId.Value};
            }
            return dto;
        }
        static ResetReceipt ReceiptState(ResetReceiptDto dto,ContentCatalog catalog)
        {
            if(dto==null)return null;
            if(string.IsNullOrWhiteSpace(dto.operationId)||string.IsNullOrWhiteSpace(dto.previousRunId)||string.IsNullOrWhiteSpace(dto.newRunId)||dto.previousRunId==dto.newRunId||
                double.IsNaN(dto.retention)||double.IsInfinity(dto.retention)||dto.retention<0||dto.retention>1||dto.pendingDiscarded<0||
                dto.powers==null||dto.equipment==null||dto.slots==null||dto.kept==null||dto.equipment.Length>6||dto.equipment.Length!=dto.slots.Length||dto.equipment.Length!=dto.kept.Length)
                throw new InvalidOperationException("Invalid durable reset receipt.");
            var reward=V(dto.reward);var balance=V(dto.balanceAfter);
            if(reward.Coefficient.Sign<0||balance.CompareTo(reward)<0)throw new InvalidOperationException("Invalid reset receipt currency.");
            var powers=new List<ContentId>();var powerIds=new HashSet<ContentId>();
            foreach(string id in dto.powers){var power=new ContentId(id);if(!catalog.Powers.ContainsKey(power)||!powerIds.Add(power))throw new InvalidOperationException("Invalid reset receipt Power.");powers.Add(power);}
            var equipment=new List<ResetEquipmentOutcome>();var ids=new HashSet<ulong>();var slots=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<dto.equipment.Length;i++)
            {
                var value=dto.equipment[i];
                if(value==null||value.affixIds==null)throw new InvalidOperationException("Missing reset receipt item.");
                var item=new ItemInstanceState{InstanceId=U(value.instanceId),DefinitionId=new ContentId(value.definitionId),ItemLevel=value.itemLevel,SaleExp=value.RestoreSale(),
                    Procedural=value.procedural,Rarity=(ItemRarity)value.rarity,SourceLocationId=Optional(value.sourceLocationId),Locked=value.locked};
                var affixes=new List<ContentId>();foreach(string id in value.affixIds)affixes.Add(new ContentId(id));item.AffixIds=affixes.ToArray();
                if(item.InstanceId==0||item.ItemLevel<1||!ids.Add(item.InstanceId)||!slots.Add(dto.slots[i])||
                    !catalog.Items.TryGetValue(item.DefinitionId,out var definition)||definition.Slot!=dto.slots[i])throw new InvalidOperationException("Invalid reset receipt item.");
                GameSession.ValidateItemAffixes(item,catalog);equipment.Add(new ResetEquipmentOutcome(dto.slots[i],item,dto.kept[i]));
            }
            return new ResetReceipt(dto.operationId,dto.previousRunId,dto.newRunId,reward,balance,dto.retention,powers,equipment,dto.pendingDiscarded,dto.unlockedIronConstitution,dto.acknowledged);
        }
    }
}

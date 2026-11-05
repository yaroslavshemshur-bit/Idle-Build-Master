using IBM.Application;

namespace Bots;

// Isolated, opt-in lab ports. No network, SDK, player save, or direct reward writes.
internal sealed class LabServices(GameSession session, Engine engine, Config config,
    Func<GameCommand, CommandResult> execute)
{
    readonly RewardTime clock = new();
    long sequence, startUtc, lastNow = -1, lastSync = -1;
    bool lastActive;
    public int TimeCommands { get; private set; }
    public int DailyClaims { get; private set; }
    public int AdGrants { get; private set; }
    public int OfflineSettlements { get; private set; }
    public long OfflineClears { get; private set; }
    string Op(long now, string kind) => $"lab-{kind}-{now}-{sequence++}";
    public static DateTime Utc(long microseconds) => Engine.Epoch.AddTicks(checked(microseconds * 10));
    bool Sync(long now)
    {
        if (config.TimeService != "verified_stub") return false;
        var r = session.ReadRewards(); long mono = checked(now * 10), utc = Utc(now).Ticks;
        string request = clock.Begin(mono);
        bool accepted=clock.Accept(request, utc, mono, r.LastHttpsTicks, r.Period);
        if(accepted)lastSync=now;return accepted;
    }
    public bool Tick(long now, bool active)
    {
        if(now==lastNow&&active==lastActive)return clock.Trusted;
        if (!clock.Trusted && !Sync(now)) return false;
        bool refreshed=now-lastSync>=30L*60*1_000_000;
        if(refreshed&&!Sync(now))return false;
        long mono = checked(now * 10);
        if (!clock.TryUtc(mono, out long utc)) return false;
        bool newAnchor=startUtc==0;
        if (newAnchor) startUtc = utc; // No retrospective active time before the first proof.
        var interval = new RewardTimeCommand(Op(now, "time"), session.ReadView().Revision,
            startUtc, utc, newAnchor?active:lastActive, refreshed||session.ReadRewards().LastHttpsTicks == 0 ? utc : 0);
        var applied = execute(interval);
        if (applied.Status != CommandStatus.Applied && applied.Status != CommandStatus.AlreadyApplied) return false;
        TimeCommands++; startUtc = utc;lastNow=now;lastActive=active;
        if (!active || !config.DailyClaims) return true;
        foreach (int kind in new[] { 1, 2 })
        {
            var r = session.ReadRewards();
            bool eligible = kind == 1 ? r.LoginEligible && !r.LoginClaimed : r.ActiveCompleted && !r.ActiveClaimed;
            if (!eligible || !Sync(now) || !clock.CanClaimDay(utc, mono)) continue;
            var claim = new RewardTimeCommand(Op(now, "daily"), session.ReadView().Revision, utc, utc, true, utc, kind);
            if (execute(claim).Status == CommandStatus.Applied) DailyClaims++;
        }
        return true;
    }
    public void Depart(long now)
    {
        session.MarkOfflineDeparture(Utc(now));
        clock.Invalidate("LabOffline"); startUtc = 0;lastNow=-1;
    }
    public OfflineSettlementResult Return(long now)
    {
        var result = session.SettleOfflineReturn(Utc(now), engine.Balance, engine.Rewards);
        if (result.Applied) { OfflineSettlements++; OfflineClears += result.VirtualClears; }
        // The absence is never an active interval; the next proof anchors at return.
        clock.Invalidate("LabReturnRequiresProof"); startUtc = 0;lastNow=-1;
        return result;
    }
    public void ClaimPendingOffline(long now)
    {
        var offer = session.CaptureAtSafePoint().Account.Advertisements.Offer;
        if (offer != null && execute(new ClaimOfflineRewardCommand(Op(now, "offline-claim"), session.ReadView().Revision, offer.Sequence)).Status != CommandStatus.Applied)
            throw new InvalidOperationException("Offline reward claim failed");
    }
    public bool CarryAd(long now)
        => VerifiedAd(now,"reset.carry");
    public bool VerifiedAd(long now,string placement)
    {
        if (config.AdService != "verified_stub") return false;
        var state = session.CaptureAtSafePoint(); var ads = state.Account.Advertisements;
        var start = new StartAdvertisementCommand(Op(now, "ad-start"), state.Revision,
            state.Account.ProfileId, state.Run.RunId, placement=="reset.carry"?state.Run.RunId:ads.Offer?.SettlementId, ads.AttemptSequence, placement);
        if (execute(start).Status != CommandStatus.Applied) return false;
        var attempt = session.CaptureAtSafePoint().Account.Advertisements.Attempt;
        var grant = new AdvertisementCommand(Op(now, "ad-verified"), session.ReadView().Revision,
            attempt.Id, AdvertisementAction.Resolve, AdvertisementOutcome.VerifiedSuccess);
        bool success = execute(grant).Status == CommandStatus.Applied;
        if (success) AdGrants++;
        return success;
    }
}

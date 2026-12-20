using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Native.Trade;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Persistence;

public sealed partial class MySqlTradeStore
{
    public async Task<string[]> PendingAsync(long now, CancellationToken token)
    {
        await using var db = Context();
        return await db.TradeOperations.AsNoTracking().Where(x => (x.Status == "ready" || x.Status == "dispatching" || x.Status == "unknown") && x.LeaseUntilTicks <= now)
            .OrderBy(x => x.UpdatedTicks).ThenBy(x => x.Id).Take(5).Select(x => x.Id).ToArrayAsync(token);
    }
    public async Task<(TradeExecution Execution, string Lease, bool Dispatch)?> ClaimAsync(string id, long now, CancellationToken token)
    {
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token); var root = await Root(db, token);
        var op = await db.TradeOperations.SingleOrDefaultAsync(x => x.Id == id, token);
        if (op is null || op.Status is "completed" or "rejected" || op.LeaseUntilTicks > now) return null;
        var row = await db.TradeListings.AsNoTracking().SingleAsync(x => x.Id == op.ListingId, token); var escrow = await db.TradeEscrows.AsNoTracking().SingleAsync(x => x.Id == row.Id, token);
        var dispatch = op.Status == "ready"; op.Status = "dispatching"; op.Lease = Guid.NewGuid().ToString("N"); op.LeaseUntilTicks = now + TimeSpan.FromMinutes(2).Ticks; op.UpdatedTicks = now;
        root.Version++; await db.SaveChangesAsync(token); await tx.CommitAsync(token);
        return (new(op.Id, row.Id, op.Action, row.RealmId, row.SellerId, row.BuyerId, row.SourceCharacter, row.ReceiverCharacter, Candidate(escrow)), op.Lease, dispatch);
    }
    public async Task ApplyAsync(string id, string lease, TradeOutcome outcome, long now, CancellationToken token)
    {
        if (outcome.Status is not ("completed" or "rejected" or "unknown") || outcome.Message.Length > 1000 || outcome.Status == "completed" && (string.IsNullOrWhiteSpace(outcome.Proof) || outcome.Proof.Length > 255))
            throw new InvalidDataException("Invalid Trade executor proof.");
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token); var root = await Root(db, token);
        var op = await db.TradeOperations.SingleAsync(x => x.Id == id, token);
        if (op.Status is "completed" or "rejected" || op.Lease != lease) return;
        var row = await db.TradeListings.SingleAsync(x => x.Id == op.ListingId, token); var escrow = await db.TradeEscrows.SingleAsync(x => x.Id == row.Id, token);
        var changed=outcome.Status!="unknown"||row.Message!=outcome.Message||op.Proof!=outcome.Proof;
        // A rejected return does not release custody. A subsequent inspection must resolve it.
        op.Status = op.Action == "return" && outcome.Status == "rejected" ? "unknown" : outcome.Status;
        op.Proof = outcome.Proof; op.Lease = null; op.LeaseUntilTicks = now + TimeSpan.FromSeconds(30).Ticks; op.UpdatedTicks = now;
        row.Message = outcome.Message; if(changed)row.Revision++;
        if (op.Action == "reserve")
        {
            if (outcome.Status == "completed") { row.Status = "active"; escrow.CustodyProof = outcome.Proof; }
            else if (outcome.Status == "rejected") { row.Status = "rejected"; row.ActiveAssetKey = null; }
        }
        else if (op.Action == "return" && outcome.Status == "completed") { row.Status = "returned"; row.ActiveAssetKey = null; escrow.DispositionProof = outcome.Proof; }
        else if (op.Action == "deliver")
        {
            var order = await db.ServiceOrders.SingleAsync(x => x.Id == row.OrderId, token); order.Status = outcome.Status == "completed" ? "completed" : outcome.Status == "rejected" ? "failed" : "unknown";
            order.Message = outcome.Message; order.UpdatedTicks = now;
            if (outcome.Status == "completed")
            {
                // The root lock matches the existing service hold/reserve lock order.
                var buyer = await Wallet(db, row.BuyerKey!, token); var seller = await Wallet(db, row.SellerKey, token);
                var total = TradeRules.Amount(order.Price); var balance = System.Numerics.BigInteger.Parse(ServicePricing.Amount(buyer.Total),CultureInfo.InvariantCulture);
                if (balance < total) throw new InvalidDataException("Trade hold exceeds wallet balance.");
                buyer.Total = (balance - total).ToString(CultureInfo.InvariantCulture);
                seller.Total = (System.Numerics.BigInteger.Parse(ServicePricing.Amount(seller.Total),CultureInfo.InvariantCulture)+TradeRules.Amount(row.Price)).ToString(CultureInfo.InvariantCulture); ServicePricing.Amount(seller.Total);
                db.Ledger.Add(new() { Id = id + ":debit", PaymentId = "b" + id[1..], ActorKey = row.BuyerKey!, Label = "Trade · " + row.Name, Amount = (-total).ToString(CultureInfo.InvariantCulture), AtTicks = now });
                db.Ledger.Add(new() { Id = id + ":credit", PaymentId = "s" + id[1..], ActorKey = row.SellerKey, Label = "Trade · " + row.Name, Amount = row.Price, AtTicks = now });
                row.Status = "sold"; row.ActiveAssetKey = null; escrow.DispositionProof = outcome.Proof; order.ActiveTargetKey = null;
            }
            else if (outcome.Status == "rejected") { order.ActiveTargetKey = null; row.Status = "active"; row.BuyerKey = null; row.BuyerId = null; row.ReceiverCharacter = null; row.OrderId = null; }
        }
        if(changed)await Audit(db, row, op, now, token); root.Version++; await db.SaveChangesAsync(token); await tx.CommitAsync(token);
    }
    public async Task<Contracts.ReturnTradeRequest[]> ExpiredAsync(long now, CancellationToken token)
    {
        await using var db = Context(); return await db.TradeListings.AsNoTracking().Where(x => x.Status == "active" && x.ExpiresTicks <= now).OrderBy(x => x.ExpiresTicks).Take(5)
            .Select(x => new Contracts.ReturnTradeRequest("expiry-" + x.Id, x.Id, x.Revision)).ToArrayAsync(token);
    }
    public async Task<(Contracts.PortalActor Actor, string Realm)> SellerAsync(string listing, string domain, CancellationToken token)
    {
        await using var db = Context(); var row = await db.TradeListings.AsNoTracking().SingleAsync(x => x.Id == listing, token);
        return (new(domain, row.SellerId, row.SellerName, false), row.RealmId);
    }
}

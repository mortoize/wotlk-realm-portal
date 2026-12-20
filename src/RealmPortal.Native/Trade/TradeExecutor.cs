using RealmPortal.Contracts;
namespace RealmPortal.Native.Trade;

public sealed record TradeCandidate(TradeAsset Asset, string NativePayload);
public sealed record TradeExecution(string OperationId, string ListingId, string Action, string Realm, string SellerId, string? BuyerId, string SourceCharacter, string? ReceiverCharacter, TradeCandidate Candidate);
public sealed record TradeOutcome(string Status, string Message, string? Proof = null);
public interface ITradeAssetExecutor
{
    TradeAvailability Availability { get; }
    Task<TradeCandidate[]> PreviewAsync(PortalActor actor, string realm, string character, CancellationToken token);
    Task ValidateReceiverAsync(PortalActor actor, string realm, string kind, string? character, CancellationToken token);
    Task<TradeOutcome> ExecuteAsync(TradeExecution execution, CancellationToken token);
    Task<TradeOutcome> InspectAsync(TradeExecution execution, CancellationToken token);
}

/// <summary>Fails closed until the existing native session/save/cache boundary is proven.</summary>
public sealed class UnavailableTradeExecutor : ITradeAssetExecutor
{
    public TradeAvailability Availability => TradeRules.NativeUnavailable;
    public Task<TradeCandidate[]> PreviewAsync(PortalActor actor, string realm, string character, CancellationToken token) => Task.FromResult(Array.Empty<TradeCandidate>());
    public Task ValidateReceiverAsync(PortalActor actor, string realm, string kind, string? character, CancellationToken token) => throw new DemoException(Availability.Message, 409);
    public Task<TradeOutcome> ExecuteAsync(TradeExecution execution, CancellationToken token) => throw new DemoException(Availability.Message, 409);
    public Task<TradeOutcome> InspectAsync(TradeExecution execution, CancellationToken token) => Task.FromResult(new TradeOutcome("unknown", Availability.Message));
}

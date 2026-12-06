using System.Text.Json;
using Google.Protobuf;
using Griffin.Common.Networking;
using Griffin.Common.Proto;
using Griffin.Common.Table;
using Griffin.GameServer.Handlers;
using Griffin.GameServer.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Griffin.Admin;

public static class SimulatedPayExtensions
{
    private const string PurchasesKey = "store.purchases";

    public static WebApplication MapSimulatedPay(this WebApplication app)
    {
        app.MapPost("/weixin/create_order_qr", HandleCreateOrder);
        app.MapPost("/alipay/create_order_qr", HandleCreateOrder);
        return app;
    }

    private static async Task<IResult> HandleCreateOrder(
        HttpRequest request,
        ConnectionManager connections,
        ITableService tables,
        IRewardService rewards,
        IAccountStateService accountState,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("SimulatedPay");

        string body;
        using (var reader = new StreamReader(request.Body))
            body = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(body))
            return Results.Empty;

        string? productId = null;
        string? subject = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("product_id", out JsonElement pidEl))
                productId = pidEl.GetString();
            if (doc.RootElement.TryGetProperty("subject", out JsonElement subEl))
                subject = subEl.GetString();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SimulatedPay: invalid JSON body.");
            return Results.Empty;
        }

        if (string.IsNullOrWhiteSpace(productId))
            return Results.Empty;

        Connection[] active = connections.Connections.Where(c => c.Account is not null).ToArray();
        if (active.Length == 0)
        {
            logger.LogWarning("SimulatedPay: no active game connection for product {ProductId}.", productId);
            return Results.Empty;
        }

        uint uid = active[0].Account!.Uid;
        StorePayData? payRow = tables.GetTable<StorePayData>().FirstOrDefault(p => p.NDBHJAMGEDF == productId);
        if (payRow is null)
        {
            logger.LogWarning("SimulatedPay: product_id {ProductId} not found in StorePayData.", productId);
            return Results.Empty;
        }

        uint goodId = payRow.MNAIKLPNEIN;
        StoreGoodData? good = tables.GetTable<StoreGoodData>().FirstOrDefault(g => g.Id == goodId);
        if (good is null)
        {
            logger.LogWarning("SimulatedPay: StoreGood {GoodId} (for {ProductId}) not found in StoreGoodData.", goodId, productId);
            return Results.Empty;
        }

        IReadOnlyList<(uint ItemId, int Count)> parsedRewards = rewards.ParseRewards(good.Reward);
        if (parsedRewards.Count == 0)
        {
            logger.LogWarning("SimulatedPay: StoreGood {GoodId} has empty Reward '{Reward}'.", goodId, good.Reward);
            return Results.Empty;
        }

        List<IMessage> push = [];
        List<(uint ItemId, int Count)> granted = [];

        lock (AccountLock.For(uid))
        {
            Dictionary<uint, uint> purchases = accountState.Get<Dictionary<uint, uint>>(uid, PurchasesKey) ?? [];
            uint limit = TableFields.U(good, 16);
            uint bought = purchases.GetValueOrDefault(good.Id, 0u);
            if (limit > 0 && bought >= limit)
            {
                logger.LogInformation("SimulatedPay: uid={Uid} reached limit ({Bought}/{Limit}) for good={GoodId} ({ProductId}).",
                    uid, bought, limit, good.Id, productId);
                return Results.Empty;
            }

            foreach ((uint itemId, int count) in parsedRewards)
            {
                if (itemId == 0 || count <= 0)
                    continue;

                if (rewards.Grant(uid, itemId, count, push).Granted)
                    granted.Add((itemId, count));
            }

            if (granted.Count > 0)
            {
                uint nextBought = bought + 1;
                purchases[good.Id] = nextBought;
                accountState.Set(uid, PurchasesKey, purchases);
                push.Add(new SC_StoreHistoryUp
                {
                    Id = good.Id,
                    History = new StoreHistory { Count = nextBought, Total = limit }
                });
                PurchaseFeedback.Add(push, granted);
                push.Add(new SC_StoreBuy
                {
                    Code = MANKAOBLPBJ.Types.Code.Normal,
                    GoodsId = good.Id,
                    PriceType = 0,
                });
            }
        }

        if (push.Count > 0)
        {
            foreach (Connection conn in connections.Connections.Where(c => c.Account?.Uid == uid))
            {
                try
                {
                    conn.SendAutoEncrypted(push.ToArray());
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "SimulatedPay: failed pushing rewards to uid={Uid}.", uid);
                }
            }
        }

        logger.LogInformation(
            "SimulatedPay: uid={Uid} product={ProductId} ({Subject}) good={GoodId} granted=[{Granted}]",
            uid, productId, subject ?? payRow.Name, good.Id,
            string.Join(", ", granted.Select(g => $"{g.ItemId}x{g.Count}")));

        return Results.Empty;
    }
}

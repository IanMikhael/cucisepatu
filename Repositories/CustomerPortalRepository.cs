using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Tracking;
using MyKicksBuddy.Services;

namespace MyKicksBuddy.Repositories;

public sealed class CustomerPortalRepository
{
    private readonly IDbConnectionFactory _db;
    public CustomerPortalRepository(IDbConnectionFactory db) => _db = db;

    // Every query binds the customer and the original verified order from the signed ticket.
    private const string Scope = @"
        u.id = @CustomerId AND u.role = 'customer' AND u.is_active = 1
        AND EXISTS (SELECT 1 FROM orders anchor_order
            WHERE anchor_order.id = @GrantOrderId AND anchor_order.customer_id = u.id)";

    public async Task<bool> HasValidGrantAsync(ulong customerId, ulong grantOrderId,
        CancellationToken cancellationToken)
    {
        if (customerId == 0 || grantOrderId == 0) return false;
        using var conn = _db.CreateConnection();
        return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM users u WHERE " + Scope,
            new { CustomerId = customerId, GrantOrderId = grantOrderId },
            cancellationToken: cancellationToken)) == 1;
    }

    public async Task<CustomerHomeViewModel?> GetHomeAsync(ulong customerId, ulong grantOrderId,
        CancellationToken cancellationToken)
    {
        if (customerId == 0 || grantOrderId == 0) return null;
        var args = new { CustomerId = customerId, GrantOrderId = grantOrderId };
        const string orderProjection = @"
            SELECT o.id AS OrderId, o.order_code AS OrderCode, o.status AS Status,
                o.payment_status AS PaymentStatus, o.total AS Total, o.created_at AS CreatedAt,
                CASE WHEN o.payment_status = 'belum_bayar' AND o.payment_expires_at IS NOT NULL
                    AND o.payment_expires_at <= NOW() THEN 1 ELSE 0 END AS PaymentDeadlinePassed,
                (SELECT p.method FROM payments p WHERE p.order_id = o.id
                    ORDER BY (p.status = 'lunas') DESC, p.id DESC LIMIT 1) AS PaymentMethod
            FROM orders o INNER JOIN users u ON u.id = o.customer_id
            WHERE ";
        const string sql = "SELECT u.full_name AS FullName, u.phone AS Phone FROM users u WHERE "
            + Scope + ";"
            + orderProjection + Scope + @" AND o.status IN ('diterima','dicuci','siap_diambil')
                ORDER BY o.created_at DESC, o.id DESC LIMIT 30;"
            + orderProjection + Scope + @" AND o.status = 'selesai'
                ORDER BY o.created_at DESC, o.id DESC LIMIT 3;";
        using var conn = _db.CreateConnection();
        CustomerHomeViewModel? home;
        using (var result = await conn.QueryMultipleAsync(new CommandDefinition(sql, args,
                   cancellationToken: cancellationToken)))
        {
            home = await result.ReadSingleOrDefaultAsync<CustomerHomeViewModel>();
            if (home is null) return null;
            home.ActiveOrders = (await result.ReadAsync<CustomerHomeOrder>()).ToList();
            home.RecentOrders = (await result.ReadAsync<CustomerHomeOrder>()).ToList();
        }
        var cards = home.ActiveOrders.Concat(home.RecentOrders).ToDictionary(o => o.OrderId);
        if (cards.Count == 0) return home;
        const string detailSql = @"
            SELECT o.id AS OrderId, s.name AS ServiceName, oi.shoe_description AS ShoeDescription,
                oi.qty AS Qty, s.estimated_hours AS EstimatedHours,
                s.estimated_duration_days AS EstimatedDurationDays
            FROM order_items oi INNER JOIN orders o ON o.id = oi.order_id
            INNER JOIN users u ON u.id = o.customer_id
            INNER JOIN services s ON s.id = oi.service_id
            WHERE " + Scope + @" AND o.id IN @OrderIds ORDER BY oi.id;
            SELECT o.id AS OrderId, l.status AS Status, l.created_at AS CreatedAt
            FROM order_status_log l INNER JOIN orders o ON o.id = l.order_id
            INNER JOIN users u ON u.id = o.customer_id
            WHERE " + Scope + @" AND o.id IN @OrderIds ORDER BY l.created_at, l.id;";
        using (var result = await conn.QueryMultipleAsync(new CommandDefinition(detailSql,
                   new { args.CustomerId, args.GrantOrderId, OrderIds = cards.Keys.ToArray() },
                   cancellationToken: cancellationToken)))
        {
            foreach (var row in await result.ReadAsync<CustomerHomeItem>())
                if (cards.TryGetValue(row.OrderId, out var card)) card.Items.Add(row);
            foreach (var row in await result.ReadAsync<CustomerHomeLog>())
                if (cards.TryGetValue(row.OrderId, out var card)) card.Logs.Add(row);
        }
        return home;
    }

    // A full, paginated history. Only the verified customer and original grant
    // can authorize these reads; filter and pagination never select a customer.
    public async Task<CustomerHistoryViewModel?> GetHistoryAsync(
        ulong customerId, ulong grantOrderId, CustomerHistoryFilter filter, int requestedPage,
        CancellationToken cancellationToken)
    {
        if (customerId == 0 || grantOrderId == 0) return null;

        const string filterScope = @"
            AND (
                @Filter = 'semua'
                OR (@Filter = 'berjalan' AND o.status IN ('diterima','dicuci','siap_diambil'))
                OR (@Filter = 'selesai' AND o.status = 'selesai')
            )";
        var filterKey = CustomerHistoryPresentation.FilterKey(filter);
        const string countSql = "SELECT u.full_name AS FullName FROM users u WHERE " + Scope + ";"
            + @"SELECT COUNT(*) FROM orders o INNER JOIN users u ON u.id = o.customer_id WHERE "
            + Scope + filterScope + ";";

        using var conn = _db.CreateConnection();
        CustomerHistoryViewModel? history;
        using (var result = await conn.QueryMultipleAsync(new CommandDefinition(countSql,
                   new { CustomerId = customerId, GrantOrderId = grantOrderId, Filter = filterKey },
                   cancellationToken: cancellationToken)))
        {
            history = await result.ReadSingleOrDefaultAsync<CustomerHistoryViewModel>();
            if (history is null) return null;
            history.TotalCount = await result.ReadSingleAsync<long>();
        }
        history.Filter = filter;
        history.TotalPages = CustomerHistoryPresentation.PageCount(history.TotalCount);
        history.Page = CustomerHistoryPresentation.NormalizePage(requestedPage, history.TotalCount);
        if (history.TotalCount == 0) return history;

        const string pageSql = @"
            SELECT o.id AS OrderId, o.order_code AS OrderCode, o.status AS Status,
                o.payment_status AS PaymentStatus, o.total AS Total, o.created_at AS CreatedAt,
                CASE WHEN o.payment_status = 'belum_bayar' AND o.payment_expires_at IS NOT NULL
                    AND o.payment_expires_at <= NOW() THEN 1 ELSE 0 END AS PaymentDeadlinePassed
            FROM orders o INNER JOIN users u ON u.id = o.customer_id
            WHERE " + Scope + filterScope + @"
            ORDER BY o.created_at DESC, o.id DESC LIMIT @PageSize OFFSET @Offset;";
        var rows = await conn.QueryAsync<CustomerHomeOrder>(new CommandDefinition(pageSql,
            new {
                CustomerId = customerId, GrantOrderId = grantOrderId, Filter = filterKey,
                PageSize = CustomerHistoryPresentation.PageSize,
                Offset = CustomerHistoryPresentation.Offset(history.Page)
            }, cancellationToken: cancellationToken));
        history.Orders = rows.ToList();
        if (history.Orders.Count == 0) return history;

        var cards = history.Orders.ToDictionary(o => o.OrderId);
        const string itemSql = @"
            SELECT o.id AS OrderId, s.name AS ServiceName, oi.qty AS Qty
            FROM order_items oi INNER JOIN orders o ON o.id = oi.order_id
            INNER JOIN users u ON u.id = o.customer_id
            INNER JOIN services s ON s.id = oi.service_id
            WHERE " + Scope + filterScope + @" AND o.id IN @OrderIds
            ORDER BY oi.id;";
        var items = await conn.QueryAsync<CustomerHomeItem>(new CommandDefinition(itemSql,
            new { CustomerId = customerId, GrantOrderId = grantOrderId, Filter = filterKey,
                OrderIds = cards.Keys.ToArray() },
            cancellationToken: cancellationToken));
        foreach (var row in items)
            if (cards.TryGetValue(row.OrderId, out var card)) card.Items.Add(row);

        return history;
    }
}

using Dapper;
using MyKicksBuddy.Data;
using MyKicksBuddy.Models.Tracking;

namespace MyKicksBuddy.Repositories;

public class TrackingRepository
{
    private readonly IDbConnectionFactory _db;

    public TrackingRepository(IDbConnectionFactory db)
    {
        _db = db;
    }

    // Match a receipt and phone on the same order and an active customer.
    public async Task<TrackingLookupGrant?> FindLookupGrantAsync(
        string orderCode,
        string phone,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderCode) ||
            string.IsNullOrWhiteSpace(phone))
            return null;

        orderCode = orderCode.Trim();
        phone = phone.Trim();
        if (orderCode.Length > 30 || phone.Length > 20)
            return null;

        const string sql = @"
            SELECT o.id AS OrderId, o.customer_id AS CustomerId
            FROM orders o
            INNER JOIN users u ON u.id = o.customer_id
            WHERE o.order_code = @OrderCode
              AND u.phone = @Phone
              AND u.role = 'customer'
              AND u.is_active = 1;";

        using var conn = _db.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<TrackingLookupGrant>(
            new CommandDefinition(sql, new { OrderCode = orderCode, Phone = phone },
                cancellationToken: cancellationToken));
    }

    // Keep the original entry point for existing callers.
    public async Task<TrackingOrderViewModel?> FindOrderAsync(
        string orderCode,
        string phone,
        CancellationToken cancellationToken = default)
    {
        var grant = await FindLookupGrantAsync(orderCode, phone, cancellationToken);
        return grant is null
            ? null
            : await FindOwnedOrderAsync(grant.CustomerId, grant.OrderId, cancellationToken);
    }

    // Each result set is scoped to BOTH server-verified IDs, including
    // the currently active customer. No client-provided ID or phone lookup.
    public async Task<TrackingOrderViewModel?> FindOwnedOrderAsync(
        ulong customerId,
        ulong orderId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == 0 || orderId == 0)
            return null;

        const string sql = @"
            SELECT
                o.id AS OrderId,
                o.order_code AS OrderCode,
                o.status AS Status,
                o.payment_status AS PaymentStatus,
                o.total AS Total,
                u.full_name AS CustomerName,
                u.phone AS CustomerPhone,
                cashier.full_name AS CashierName,
                (SELECT p.method FROM payments p
                    WHERE p.order_id = o.id
                    ORDER BY (p.status = 'lunas') DESC, p.id DESC LIMIT 1) AS PaymentMethod,
                o.created_at AS CreatedAt,
                o.payment_expires_at AS PaymentExpiresAt,
                CASE
                    WHEN o.payment_status = 'belum_bayar'
                     AND o.payment_expires_at IS NOT NULL
                     AND o.payment_expires_at <= NOW()
                    THEN 1
                    ELSE 0
                END AS PaymentDeadlinePassed
            FROM orders o
            INNER JOIN users u ON u.id = o.customer_id
            LEFT JOIN users cashier ON cashier.id = o.handled_by
                AND cashier.role IN ('admin', 'kasir')
            WHERE o.id = @OrderId
              AND o.customer_id = @CustomerId
              AND u.role = 'customer'
              AND u.is_active = 1;

            SELECT
                s.name AS ServiceName,
                oi.shoe_description AS ShoeDescription,
                oi.qty AS Qty,
                oi.price AS Price,
                oi.subtotal AS Subtotal,
                s.estimated_hours AS EstimatedHours,
                s.estimated_duration_days AS EstimatedDurationDays
            FROM order_items oi
            INNER JOIN orders o ON o.id = oi.order_id
            INNER JOIN users u ON u.id = o.customer_id
            INNER JOIN services s ON s.id = oi.service_id
            WHERE o.id = @OrderId
              AND o.customer_id = @CustomerId
              AND u.role = 'customer'
              AND u.is_active = 1
            ORDER BY oi.id ASC;

            SELECT
                osl.status AS Status,
                osl.created_at AS CreatedAt
            FROM order_status_log osl
            INNER JOIN orders o ON o.id = osl.order_id
            INNER JOIN users u ON u.id = o.customer_id
            WHERE o.id = @OrderId
              AND o.customer_id = @CustomerId
              AND u.role = 'customer'
              AND u.is_active = 1
            ORDER BY osl.created_at ASC, osl.id ASC;
        ";

        using var conn = _db.CreateConnection();
        using var result = await conn.QueryMultipleAsync(
            new CommandDefinition(sql, new { OrderId = orderId, CustomerId = customerId },
                cancellationToken: cancellationToken));
        var order = await result.ReadSingleOrDefaultAsync<TrackingOrderViewModel>();
        if (order is null)
            return null;

        order.Items = (await result.ReadAsync<TrackingItemModel>()).ToList();
        order.StatusHistory = (await result.ReadAsync<TrackingStatusModel>()).ToList();
        return order;
    }
}

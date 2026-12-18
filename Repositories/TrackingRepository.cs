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

    public async Task<TrackingOrderViewModel?> FindOrderAsync(
        string orderCode,
        string phone,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderCode) ||
            string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        orderCode = orderCode.Trim();
        phone = phone.Trim();

        if (orderCode.Length > 30 || phone.Length > 20)
        {
            return null;
        }

        const string sql = @"
            SELECT
                o.order_code AS OrderCode,
                o.status AS Status,
                o.payment_status AS PaymentStatus,
                o.total AS Total,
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
            WHERE o.order_code = @OrderCode
              AND u.phone = @Phone
              AND u.role = 'customer';

            SELECT
                s.name AS ServiceName,
                oi.shoe_description AS ShoeDescription,
                oi.qty AS Qty,
                oi.price AS Price,
                oi.subtotal AS Subtotal
            FROM order_items oi
            INNER JOIN orders o ON o.id = oi.order_id
            INNER JOIN users u ON u.id = o.customer_id
            INNER JOIN services s ON s.id = oi.service_id
            WHERE o.order_code = @OrderCode
              AND u.phone = @Phone
              AND u.role = 'customer'
            ORDER BY oi.id ASC;

            SELECT
                osl.status AS Status,
                osl.created_at AS CreatedAt
            FROM order_status_log osl
            INNER JOIN orders o ON o.id = osl.order_id
            INNER JOIN users u ON u.id = o.customer_id
            WHERE o.order_code = @OrderCode
              AND u.phone = @Phone
              AND u.role = 'customer'
            ORDER BY osl.created_at ASC, osl.id ASC;
        ";

        using var conn = _db.CreateConnection();

        using var result = await conn.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    OrderCode = orderCode,
                    Phone = phone
                },
                cancellationToken: cancellationToken
            )
        );

        var order = await result
            .ReadSingleOrDefaultAsync<TrackingOrderViewModel>();

        if (order == null)
        {
            return null;
        }

        order.Items = (await result
            .ReadAsync<TrackingItemModel>()).ToList();

        order.StatusHistory = (await result
            .ReadAsync<TrackingStatusModel>()).ToList();

        return order;
    }
}

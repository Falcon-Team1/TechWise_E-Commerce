namespace TechWise.Domain.Entities;

public class Cart
{
    public Guid CartId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string StatusCode { get; set; } = "Active";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User? User { get; set; }
    public ICollection<CartItem> Items { get; set; } = [];
}

public class CartItem
{
    public Guid CartItemId { get; set; } = Guid.CreateVersion7();
    public Guid CartId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string CurrencyCode { get; set; } = "EGP";

    public Cart? Cart { get; set; }
    public Product? Product { get; set; }
}

public class Order
{
    public Guid OrderId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string StatusCode { get; set; } = OrderStatusCodes.PendingPayment;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string PaymentMethodCode { get; set; } = PaymentMethodCodes.Online;
    public string? DeliveryAddress { get; set; }
    public Guid? ResaleListingId { get; set; }
    public decimal TotalAmount { get; set; }
    public string CurrencyCode { get; set; } = "EGP";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public User? User { get; set; }
    public ICollection<OrderItem> Items { get; set; } = [];
    public ICollection<PaymentAttempt> PaymentAttempts { get; set; } = [];
}

public class OrderItem
{
    public Guid OrderItemId { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    public Order? Order { get; set; }
    public Product? Product { get; set; }
}

public class PaymentAttempt
{
    public Guid PaymentAttemptId { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public string ProviderCode { get; set; } = "Mock";
    public string StatusCode { get; set; } = "Pending";
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "EGP";
    public string? ProviderReference { get; set; }
    public string? FailureReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public Order? Order { get; set; }
}

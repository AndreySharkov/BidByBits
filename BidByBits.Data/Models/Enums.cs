namespace BidByBits.Data.Models;

public enum ItemCondition { Other, New, Used, Refurbished }
public enum ShippingType { Free, FlatRate, Calculated, Pickup }
public enum ReturnPolicyType { NoReturns, MoneyBack, Replacement, SellerDiscretion }
public enum CostResponsible { Buyer, Seller }
// NOTE: OrderStatus values are PINNED — the enum is stored as int in
// SQLite, so reordering or removing members would silently corrupt
// existing rows. Completed was historically unreachable; the buyer
// confirm-receipt flow (OrderService.ConfirmReceiptAsync) now sets it.
public enum OrderStatus { Pending = 0, Completed = 1, Shipped = 2, Delivered = 3, Cancelled = 4, Refunded = 5 }
public enum CourierPreference { Econt, Speedy, Pickup }
public enum PaymentMethod { Prepaid, CashOnDelivery }

namespace BidByBits.Data.Models;

public enum ItemCondition { Other, New, Used, Refurbished }
public enum ShippingType { Free, FlatRate, Calculated, Pickup }
public enum ReturnPolicyType { NoReturns, MoneyBack, Replacement, SellerDiscretion }
public enum CostResponsible { Buyer, Seller }
public enum OrderStatus { Pending, Completed, Shipped, Delivered, Cancelled, Refunded }
public enum CourierPreference { Econt, Speedy, Pickup }
public enum PaymentMethod { Prepaid, CashOnDelivery }

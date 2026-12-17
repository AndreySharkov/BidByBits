using BidByBits.Data.Models;
using ShippingTypeEnum = BidByBits.Data.Models.ShippingType;
using ItemStatusEnum = BidByBits.Data.Models.ItemStatus;
using CostResponsibleEnum = BidByBits.Data.Models.CostResponsible;

namespace BidByBits.Models;

/// <summary>
/// Maps enums to SharedResource keys so views can render localized labels
/// instead of raw enum names (e.g. "Used" → "Употребяван").
/// </summary>
public static class EnumResourceKeys
{
    public static string Condition(ItemCondition condition) => condition switch
    {
        ItemCondition.New => "Create_ConditionNew",
        ItemCondition.Used => "Create_ConditionUsed",
        ItemCondition.Refurbished => "Create_ConditionRefurbished",
        _ => "Create_ConditionOther",
    };

    public static string ShippingType(ShippingType shippingType) => shippingType switch
    {
        ShippingTypeEnum.Free => "Create_ShippingFree",
        ShippingTypeEnum.FlatRate => "Create_ShippingFlatRate",
        ShippingTypeEnum.Calculated => "Create_ShippingCalculated",
        ShippingTypeEnum.Pickup => "Create_ShippingSelfPickup",
        _ => "Create_ShippingFree",
    };

    public static string ReturnPolicy(ReturnPolicyType returnPolicy) => returnPolicy switch
    {
        ReturnPolicyType.NoReturns => "Create_ReturnNoReturns",
        ReturnPolicyType.MoneyBack => "Create_ReturnMoneyBack",
        ReturnPolicyType.Replacement => "Create_ReturnReplacement",
        ReturnPolicyType.SellerDiscretion => "Create_ReturnSellerDiscretion",
        _ => "Create_ReturnNoReturns",
    };

    public static string CostResponsible(CostResponsible costResponsible) => costResponsible switch
    {
        CostResponsibleEnum.Buyer => "Create_BuyerPays",
        CostResponsibleEnum.Seller => "Create_SellerPays",
        _ => "Create_BuyerPays",
    };

    public static string ItemStatus(ItemStatus status) => status switch
    {
        ItemStatusEnum.Active => "ItemStatus_Active",
        ItemStatusEnum.Sold => "ItemStatus_Sold",
        ItemStatusEnum.Expired => "ItemStatus_Expired",
        ItemStatusEnum.Cancelled => "ItemStatus_Cancelled",
        _ => "ItemStatus_Active",
    };
}
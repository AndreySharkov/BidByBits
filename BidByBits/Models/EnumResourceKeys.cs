using BidByBits.Data.Models;
using ShippingTypeEnum = BidByBits.Data.Models.ShippingType;
using ItemStatusEnum = BidByBits.Data.Models.ItemStatus;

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

    public static string ItemStatus(ItemStatus status) => status switch
    {
        ItemStatusEnum.Active => "ItemStatus_Active",
        ItemStatusEnum.Sold => "ItemStatus_Sold",
        ItemStatusEnum.Expired => "ItemStatus_Expired",
        ItemStatusEnum.Cancelled => "ItemStatus_Cancelled",
        _ => "ItemStatus_Active",
    };
}
namespace Kiswa.Services;

/// <summary>
/// The Material Symbols icons the pages show. Browsers download only these, about 11 KB instead of 465 KB,
/// so an icon missing from this list shows as its name in plain text: add each new icon here, in alphabetical order.
/// The smoke test checks that every icon on the pages it visits is listed.
/// </summary>
public static class IconFont
{
    public const string Names = "add,add_business,add_circle,apparel,arrow_back,arrow_forward,badge,bedtime,bookmark_added,call,chat,check,check_circle,checkroom,child_care,dashboard,download,event,fact_check,favorite,height,help,home,home_work,inventory,inventory_2,key,local_mall,local_shipping,location_on,lock,lock_person,login,logout,monitor_weight,notifications,payments,pending_actions,person_add,print,public,receipt_long,report,schedule,school,search,shield_person,shopping_bag,space_dashboard,steps,sticky_note_2,storefront,translate,verified,verified_user,volunteer_activism";

    public const string Href = "https://fonts.googleapis.com/css2?family=Material+Symbols+Outlined:wght,FILL@400,0..1&icon_names=" + Names + "&display=block";
}

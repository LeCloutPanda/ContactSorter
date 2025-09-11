using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.NET.Common;
using BepInExResoniteShim;
using BepisLocaleLoader;
using FrooxEngine;
using FrooxEngine.UIX;
using HarmonyLib;
using SkyFrost.Base;

namespace ContactSorter;

[ResonitePlugin(PluginMetadata.GUID, PluginMetadata.NAME, PluginMetadata.VERSION, PluginMetadata.AUTHORS, PluginMetadata.REPOSITORY_URL)]
[BepInDependency(BepInExResoniteShim.PluginMetadata.GUID, BepInDependency.DependencyFlags.HardDependency)]
public class Plugin : BasePlugin
{
    internal static new ManualLogSource? Log;

    private static ConfigEntry<bool> ENABLED;
    private static ConfigEntry<bool> PRIORITIZE_RESONITE_ACCOUNT;
    private static ConfigEntry<bool> PRIORITIZE_LOCAL_ACCOUNT;
    private static ConfigEntry<bool> ALPHABETICAL_SORT;
    private static ConfigEntry<bool> FILTER_CONTACT_REQUESTS_SEPERATELY;
    private static ConfigEntry<bool> SHOW_OFFLINE_CONTACTS;

    public override void Load()
    {
        Log = base.Log;

        HarmonyInstance.PatchAll();

        ENABLED = Config.Bind("Contact Sorter", "Setting.ContactSorter.Enabled.Key", false, "Setting.ContactSorter.Enabled.Description");
        PRIORITIZE_RESONITE_ACCOUNT = Config.Bind("Contact Sorter", "Setting.ContactSorter.PrioritizeResoniteAccount.Key", false, "Setting.ContactSorter.PrioritizeResoniteAccount.Description");
        PRIORITIZE_LOCAL_ACCOUNT = Config.Bind("Contact Sorter", "Setting.ContactSorter.PrioritizeLocalAccount.Key", false, "Setting.ContactSorter.PrioritizeLocalAccount.Description");
        ALPHABETICAL_SORT = Config.Bind("Contact Sorter", "Setting.ContactSorter.AlphabeticalSort.Key", false, "Setting.ContactSorter.AlphabeticalSort.Description");
        FILTER_CONTACT_REQUESTS_SEPERATELY = Config.Bind("Contact Sorter", "Setting.ContactSorter.FilterContactRequestsSeperately.Key", false, "Setting.ContactSorter.FilterContactRequestsSeperately.Description");
        SHOW_OFFLINE_CONTACTS = Config.Bind("Contact Sorter", "Setting.ContactSorter.ShowOfflineContacts.Key", false, "Setting.ContactSorter.ShowOfflineContacts.Description");
    }

    [HarmonyPatch(typeof(ContactsDialog), "OnCommonUpdate")]
    private static class ContactsDialogPatches
    {
        [HarmonyPrefix]
        private static void Prefix(ContactsDialog __instance, SyncRef<TextField> ____searchBar, ref bool ___sortList, out bool __state)
        {
            __state = ___sortList;
            if (ENABLED.Value && ____searchBar.Target.TargetString.IsNullOrWhiteSpace()) ___sortList = false;
        }

        [HarmonyPostfix]
        private static void Postfix(ContactsDialog __instance, SyncRef<Slot> ____listRoot, SyncRef<TextField> ____searchBar, bool __state)
        {
            if (!ENABLED.Value) return;
            if (!__state) return;
            if (!__instance.World.IsUserspace()) return;
            if (!____searchBar.Target.TargetString.IsNullOrWhiteSpace()) return;

            List<ContactItem> contactItems = SortContacts(____listRoot.Slot.GetComponentsInChildren<ContactItem>());
            for (int i = 0; i < contactItems.Count; i++)
            {
                var item = contactItems[i];
                item.Slot.OrderOffset = (long)i * 100;
                if (item.Data.CurrentStatus.OnlineStatus == OnlineStatus.Offline)
                {
                    item.Slot[0].ActiveSelf = SHOW_OFFLINE_CONTACTS.Value;
                    item.Slot.GetComponent<LayoutElement>().Enabled = SHOW_OFFLINE_CONTACTS.Value;
                }
            }
        }
    }

    public static List<ContactItem> SortContacts(List<ContactItem> contacts)
    {
        if (ALPHABETICAL_SORT.Value) return contacts.OrderByDescending(c => GetPriority(c)).ThenBy(c => c.Username).ToList();
        else return contacts.OrderByDescending(c => GetPriority(c)).ToList();
    }

    private static int GetPriority(ContactItem c)
    {
        var status = c.Data.CurrentStatus.OnlineStatus;
        var sessionType = c.Data.CurrentStatus.SessionType;

        // Prioritize Resonite account
        if (PRIORITIZE_RESONITE_ACCOUNT.Value) if (c.Data.Contact.ContactUserId == "U-Resonite") return 420;
        // Prioritize Local account
        if (PRIORITIZE_LOCAL_ACCOUNT.Value) if (c.Data.Contact.IsSelfContact) return 69;
        // Place contact requests above Sociable Players
        if (FILTER_CONTACT_REQUESTS_SEPERATELY.Value) if (c.Data.Contact.IsContactRequest) return 50;

        // Place headless accounts above offline/invisible players
        if (sessionType == UserSessionType.Headless) return 2;

        // Basic sorting
        return status switch
        {
            OnlineStatus.Sociable => 6,
            OnlineStatus.Online => 5,
            OnlineStatus.Busy => 4,
            OnlineStatus.Away => 3,
            OnlineStatus.Invisible => 1,
            OnlineStatus.Offline => 0,
            _ => 0
        };
    }
}

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.NET.Common;
using BepInExResoniteShim;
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
    private static ConfigEntry<bool> ALPHABETICAL_SORT;
    private static ConfigEntry<bool> SHOW_OFFLINE_CONTACTS;
    //private static ConfigEntry<bool> ADD_PIN_BUTTON;

    private static ConfigEntry<int> MESSAGED_PRIORITY;
    private static ConfigEntry<int> PINNED_PRIORITY;
    private static ConfigEntry<int> RESONITE_PRIORITY;
    private static ConfigEntry<int> SELF_PRIORITY;
    private static ConfigEntry<int> SOCIABLE_PRIORITY;
    private static ConfigEntry<int> ONLINE_PRIORITY;
    private static ConfigEntry<int> BUSY_PRIORITY;
    private static ConfigEntry<int> AWAY_PRIORITY;
    private static ConfigEntry<int> OFFLINE_PRIORITY;
    private static ConfigEntry<int> HEADLESS_PRIORITY;
    private static ConfigEntry<int> CONTACT_REQUEST_ORDER;

    // Contact pinning
    private static ConfigEntry<string> PINNED_CONTACTS;

    public override void Load()
    {
        Log = base.Log;

        HarmonyInstance.PatchAll();

        ENABLED = Config.Bind("Toggles", "Enabled", true, "Enable the mod.");
        ALPHABETICAL_SORT = Config.Bind("Toggles", "Alphabetical Sort", true, "Alphabetically sort users between groupings.");
        SHOW_OFFLINE_CONTACTS = Config.Bind("Toggles", "Show offline users", true, "Show offline contancts in list.");
        //ADD_PIN_BUTTON = Config.Bind("Toggles", "ADD_PIN_BUTTON", true, "THIS IS A TEMP CONFIG");

        MESSAGED_PRIORITY = Config.Bind("Orders", "MESSAGED_PRIORITY", 1337, "Contact with a message priority(Default is 1337)");
        PINNED_PRIORITY = Config.Bind("Orders", "PINNED_PRIORITY", 720, "Pinned contact priority(Default is 720)\nDisabled at -1");
        RESONITE_PRIORITY = Config.Bind("Orders", "RESONITE_PRIORITY", 420, "Resonite Account priority(Default is 420)\nDisabled at -1");
        SELF_PRIORITY = Config.Bind("Orders", "SELF_PRIORITY", 69, "Self priority(Default is 69)\nDisabled at -1");
        SOCIABLE_PRIORITY = Config.Bind("Orders", "SOCIABLE_PRIORITY", 60, "Socaible priority(Default is 10)");
        ONLINE_PRIORITY = Config.Bind("Orders", "ONLINE_PRIORITY", 50, "Online priority(Default is 50)");
        BUSY_PRIORITY = Config.Bind("Orders", "BUSY_PRIORITY", 40, "Busy priority(Default is 40)");
        AWAY_PRIORITY = Config.Bind("Orders", "AWAY_PRIORITY", 30, "Away priority(Default is 30)");
        HEADLESS_PRIORITY = Config.Bind("Orders", "HEADLESS_PRIORITY", 20, "Headless priority(Default is 20)");
        CONTACT_REQUEST_ORDER = Config.Bind("Orders", "CONTACT_REQUEST_ORDER", 10, "Contact request priority(Default is 10)\nDisabled at -1");
        OFFLINE_PRIORITY = Config.Bind("Orders", "OFFLINE_PRIORITY", 0, "Offline priority(Default is 0)");

        PINNED_CONTACTS = Config.Bind("Misc", "Pinned Contacts", "", "',' seperated list of U-UserIds or Usernames that you want pinned based on PINNED_PRIORITY.");
    }

    [HarmonyPatch(typeof(ContactsDialog))]
    private static class ContactsDialogPatches
    {
        [HarmonyPatch("OnCommonUpdate")]
        [HarmonyPrefix]
        private static void Prefix(ContactsDialog __instance, SyncRef<TextField> ____searchBar, ref bool ___sortList, out bool __state)
        {
            __state = ___sortList;
            if (ENABLED.Value && ____searchBar.Target.TargetString.IsNullOrWhiteSpace()) ___sortList = false;
        }

        [HarmonyPatch("OnCommonUpdate")]
        [HarmonyPostfix]
        private static void Postfix(ContactsDialog __instance, SyncRef<Slot> ____listRoot, SyncRef<TextField> ____searchBar, ref bool ___sortList, bool __state)
        {
            if (!ENABLED.Value) return;
            if (!__state) return;
            if (!__instance.World.IsUserspace()) return;
            if (!____searchBar.Target.TargetString.IsNullOrWhiteSpace()) return;

            try
            {
                __instance.Slot.RunInUpdates(3, () =>
                {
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
                });
            } catch {
                ___sortList = true;
            }
        }

        /*
        [HarmonyPatch("UpdateSelectedContactUI")]
        [HarmonyPostfix]
        private static void PinUserAdder(ContactsDialog __instance, SyncRef<Slot> ____userActionsRoot, SyncRef<Button> ____inviteButton)
        {
            if (!ADD_PIN_BUTTON.Value) return;
            if (!__instance.World.IsUserspace()) return;

            if (__instance.SelectedContact.IsValid)
            {
                string query = "Pin Button - ContactSorter";
                Slot pinContactButton = ____userActionsRoot.Target.FindChild(query);
                try
                {
                    if (pinContactButton == null)
                    {
                        __instance.Slot.RunInUpdates(1, () =>
                        {
                            bool isPinned = PINNED_CONTACTS.Value.Contains(__instance.SelectedContact.ContactUserId) || PINNED_CONTACTS.Value.Contains(__instance.SelectedContact.ContactUsername);

                            pinContactButton = ____inviteButton.Target.Slot.Duplicate();
                            pinContactButton.Name = query;
                            pinContactButton.RunInUpdates(1, () =>
                            {
                                Button buttonComp = pinContactButton.GetComponent<Button>();
                                buttonComp.Pressed.Clear();
                                Text text = pinContactButton.GetComponentInChildren<Text>();
                                buttonComp.LocalPressed += (_, _) =>
                                {
                                    text.Content.Value = isPinned ? "CONTACTSORTER.UNPIN_CONTACT".T().content : "CONTACTSORTER.PIN_CONTACT".T().content;
                                };

                            });
                        });
                    }
                }
                catch (Exception ex)
                {
                    Log.LogError("Failed to mess with button for reason: " + ex);
                    pinContactButton.Destroy();
                }
            }
        }*/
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
        // Place users who messaged towards the top giving them insane priority
        if (c.HasMessages) return MESSAGED_PRIORITY.Value;
        // Place pinned U-UserIds/Usernames at top below has messages
        if (PINNED_PRIORITY.Value != -1 && (PINNED_CONTACTS.Value.Contains(c.Data.UserId) || PINNED_CONTACTS.Value.Contains(c.Username))) return PINNED_PRIORITY.Value;
        // Place headless accounts above offline/invisible players
        if (sessionType == UserSessionType.Headless) return HEADLESS_PRIORITY.Value;
        // Prioritize Resonite account
        if (RESONITE_PRIORITY.Value != -1) if (c.Data.Contact.ContactUserId == "U-Resonite") return RESONITE_PRIORITY.Value;
        // Prioritize Local account
        if (SELF_PRIORITY.Value != -1) if (c.Data.Contact.IsSelfContact) return SELF_PRIORITY.Value;
        // Place contact requests above Sociable Players
        if (CONTACT_REQUEST_ORDER.Value != -1) if (c.Data.Contact.IsContactRequest) return CONTACT_REQUEST_ORDER.Value;

        // Basic sorting
        return status switch
        {
            OnlineStatus.Sociable => SOCIABLE_PRIORITY.Value,
            OnlineStatus.Online => ONLINE_PRIORITY.Value,
            OnlineStatus.Busy => BUSY_PRIORITY.Value,
            OnlineStatus.Away => AWAY_PRIORITY.Value,
            OnlineStatus.Invisible => OFFLINE_PRIORITY.Value,
            OnlineStatus.Offline => OFFLINE_PRIORITY.Value,
            _ => 0
        };
    }
}

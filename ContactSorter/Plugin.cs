using System.Reflection.Emit;
using System.Runtime.CompilerServices;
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
    public enum JoinableGrouping
    {
        Off,            
        WithinStatus,  
        SeparateGroup
    }

    private enum JoinState 
    { 
        None, 
        AskToJoin, 
        Join 
    }

    internal static new ManualLogSource? Log;

    private static ConfigEntry<bool> ENABLED;
    private static ConfigEntry<bool> ALPHABETICAL_SORT;
    private static ConfigEntry<bool> SHOW_OFFLINE_CONTACTS;
    private static ConfigEntry<bool> ADD_PIN_BUTTON;
    private static ConfigEntry<JoinableGrouping> JOINABLE_GROUPING;
    private static ConfigEntry<bool> CREATE_CONTACT_ITEMS_IN_BATCHES;

    private static ConfigEntry<int> BATCH_COUNT;
    private static ConfigEntry<int> UPDATE_DELAY;
    private static ConfigEntry<int> MESSAGED_PRIORITY;
    private static ConfigEntry<int> PINNED_PRIORITY;
    private static ConfigEntry<int> RESONITE_PRIORITY;
    private static ConfigEntry<int> SELF_PRIORITY;
    private static ConfigEntry<int> JOINABLE_PRIORITY;
    private static ConfigEntry<int> SOCIABLE_PRIORITY;
    private static ConfigEntry<int> ONLINE_PRIORITY;
    private static ConfigEntry<int> BUSY_PRIORITY;
    private static ConfigEntry<int> AWAY_PRIORITY;
    private static ConfigEntry<int> OFFLINE_PRIORITY;
    private static ConfigEntry<int> HEADLESS_PRIORITY;
    private static ConfigEntry<int> CONTACT_REQUEST_ORDER;

    // Contact pinning
    private static ConfigEntry<StringList> PINNED_CONTACTS;

    public override void Load()
    {
        Log = base.Log;

        TomlTypeConverter.AddConverter(typeof(StringList), new TypeConverter
        {
            ConvertToObject = (str, _) => StringList.Parse(str),
            ConvertToString = (obj, _) => ((StringList)obj).ToString()
        });

        ENABLED = Config.Bind("Toggles", "Enabled", true, new ConfigDescription("Enable the mod.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Toggles.Enabled", "Settings.dev.lecloutpanda.contactsorter.Toggles.Enabled.Description")));
        ALPHABETICAL_SORT = Config.Bind("Toggles", "Alphabetical Sort", true, new ConfigDescription("Alphabetically sort users between groupings.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Toggles.AlphabeticalSort", "Settings.dev.lecloutpanda.contactsorter.Toggles.AlphabeticalSort.Description")));
        SHOW_OFFLINE_CONTACTS = Config.Bind("Toggles", "Show offline users", true, new ConfigDescription("Show offline contacts in list.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Toggles.ShowOfflineContacts", "Settings.dev.lecloutpanda.contactsorter.Toggles.ShowOfflineContacts.Description")));
        ADD_PIN_BUTTON = Config.Bind("Toggles", "Add Pin Button", true, new ConfigDescription("Adds a pin button to the contact.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Toggles.AddPinButton", "Settings.dev.lecloutpanda.contactsorter.Toggles.AddPinButton.Description")));
        JOINABLE_GROUPING = Config.Bind("Toggles", "Joinable Grouping", JoinableGrouping.Off, new ConfigDescription("How Joinable contacts are grouped.\nOff: no special handling.\nWithinStatus: Joinable contacts are listed first inside their own status group.\nSeparateGroup: Joinable contacts are pulled into their own group (see JOINABLE_PRIORITY), sorted alphabetically if Alphabetical Sort is on, otherwise by online status.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Toggles.JoinableGrouping", "Settings.dev.lecloutpanda.contactsorter.Toggles.JoinableGrouping.Description")));
        CREATE_CONTACT_ITEMS_IN_BATCHES = Config.Bind("Toggles", "Create Contacts in Batches", true, new ConfigDescription("Batch out the creation of Contact items into groups with adjustable update delay between batches.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Toggles.CreateContactsInBatches.Enabled", "Settings.dev.lecloutpanda.contactsorter.Toggles.CreateContactsInBatches.Description")));
        
        MESSAGED_PRIORITY = Config.Bind("Orders", "MESSAGED_PRIORITY", 1337, new ConfigDescription("Contact with a message priority (Default is 1337).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.MessagedPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.MessagedPriority.Description")));
        PINNED_PRIORITY = Config.Bind("Orders", "PINNED_PRIORITY", 720, new ConfigDescription("Pinned contact priority (Default is 720)\nDisabled at -1.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.PinnedPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.PinnedPriority.Description")));
        RESONITE_PRIORITY = Config.Bind("Orders", "RESONITE_PRIORITY", 420, new ConfigDescription("Resonite Account priority (Default is 420)\nDisabled at -1.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.ResonitePriority", "Settings.dev.lecloutpanda.contactsorter.Orders.ResonitePriority.Description")));
        SELF_PRIORITY = Config.Bind("Orders", "SELF_PRIORITY", 69, new ConfigDescription("Self priority (Default is 69)\nDisabled at -1.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.SelfPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.SelfPriority.Description")));
        JOINABLE_PRIORITY = Config.Bind("Orders", "JOINABLE_PRIORITY", 65, new ConfigDescription("Joinable priority (Default is 65).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.JoinablePriority", "Settings.dev.lecloutpanda.contactsorter.Orders.JoinablePriority.Description")));
        SOCIABLE_PRIORITY = Config.Bind("Orders", "SOCIABLE_PRIORITY", 60, new ConfigDescription("Sociable priority (Default is 10).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.SociablePriority", "Settings.dev.lecloutpanda.contactsorter.Orders.SociablePriority.Description")));
        ONLINE_PRIORITY = Config.Bind("Orders", "ONLINE_PRIORITY", 50, new ConfigDescription("Online priority (Default is 50).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.OnlinePriority", "Settings.dev.lecloutpanda.contactsorter.Orders.OnlinePriority.Description")));
        BUSY_PRIORITY = Config.Bind("Orders", "BUSY_PRIORITY", 40, new ConfigDescription("Busy priority (Default is 40).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.BusyPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.BusyPriority.Description")));
        AWAY_PRIORITY = Config.Bind("Orders", "AWAY_PRIORITY", 30, new ConfigDescription("Away priority (Default is 30).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.AwayPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.AwayPriority.Description")));
        HEADLESS_PRIORITY = Config.Bind("Orders", "HEADLESS_PRIORITY", 20, new ConfigDescription("Headless priority (Default is 20).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.HeadlessPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.HeadlessPriority.Description")));
        CONTACT_REQUEST_ORDER = Config.Bind("Orders", "CONTACT_REQUEST_ORDER", 10, new ConfigDescription("Contact request priority (Default is 10)\nDisabled at -1.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.ContactRequestPriority", "Settings.dev.lecloutpanda.contactsorter.Orders.ContactRequestPriority.Description")));
        OFFLINE_PRIORITY = Config.Bind("Orders", "OFFLINE_PRIORITY", 0, new ConfigDescription("Offline priority (Default is 0).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Orders.OfflinePriority", "Settings.dev.lecloutpanda.contactsorter.Orders.OfflinePriority.Description")));

        PINNED_CONTACTS = Config.Bind("Misc", "Pinned Contacts", new StringList(), new ConfigDescription("',' separated list of U-UserIds or Usernames that you want pinned based on PINNED_PRIORITY.", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Misc.PinnedContacts", "Settings.dev.lecloutpanda.contactsorter.Misc.PinnedContacts.Description")));
    
        BATCH_COUNT = Config.Bind("Misc", "Creation Batch Count", 5, new ConfigDescription("", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Misc.BatchCount", "Settings.dev.lecloutpanda.contactsorter.Misc.BatchCount.Description")));
        UPDATE_DELAY = Config.Bind("Misc", "Creation Update Delay", 1, new ConfigDescription("How many Updates till the next batch is processed (Default/Min is 1).", null, new ConfigLocale("Settings.dev.lecloutpanda.contactsorter.Misc.UpdateDelay", "Settings.dev.lecloutpanda.contactsorter.Misc.UpdateDelay.Description")));
    
        HarmonyInstance.PatchAll();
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

            try { __instance.Slot.RunInUpdates(3, () => { TriggerSort(__instance, ____listRoot.Slot); }); }
            catch { ___sortList = true; }
        }

        static void TriggerSort(ContactsDialog instance, Slot listRoot)
        {
            List<ContactItem> contactItems = SortContacts(listRoot.GetComponentsInChildren<ContactItem>());
            for (int i = 0; i < contactItems.Count; i++)
            {
                var item = contactItems[i];
                item.Slot.OrderOffset = (long)i * 100;
                item.Slot.ActiveSelf = SHOW_OFFLINE_CONTACTS.Value || !IsHiddenOffline(item);
            }
        }

        [HarmonyPatch("UpdateSelectedContactUI")]
        [HarmonyPostfix]
        private static void PinUserAdder(ContactsDialog __instance, UIBuilder ___actionsUi)
        {
            if (!ADD_PIN_BUTTON.Value) return;
            if (!__instance.World.IsUserspace()) return;
            if (__instance.SelectedContact == null || __instance.SelectedContactId == __instance.Cloud.Platform.AppUserId || __instance.SelectedContact.IsSelfContact || !__instance.SelectedContact.IsValid)
                return;

            Button pinButton = ___actionsUi.Button(IsPinned(__instance.SelectedContact) ? "Settings.dev.lecloudpands.contactsorter.Unpin".T() : "Settings.dev.lecloudpands.contactsorter.Pin".T());
            pinButton.LocalPressed += (btn, _) =>
            {
                StringList pinnedContacts = PINNED_CONTACTS.Value;

                bool isPinned = IsPinned(__instance.SelectedContact);
                if (!isPinned)
                {
                    pinnedContacts.Add(__instance.SelectedContactId);
                }
                else
                {
                    pinnedContacts.Remove(__instance.SelectedContactId);
                }

                btn.LabelTextField.SetLocalized(!isPinned ? "Settings.dev.lecloudpands.contactsorter.Unpin" : "Settings.dev.lecloudpands.contactsorter.Pin");

                PINNED_CONTACTS.Value = pinnedContacts;
            };
        }

        [HarmonyPatch("OnAttach")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var enumerate = AccessTools.Method(typeof(ContactManager), nameof(ContactManager.ForeachContactData));
            var code = instructions.ToList();
            var call = code.Single(op => op.Calls(enumerate));
            call.opcode = OpCodes.Call;
            call.operand = new Action<ContactManager, Action<ContactData>>(Start).Method;
            return code;
        }

        private static void Start(ContactManager manager, Action<ContactData> update)
        {
            if (update.Target is not ContactsDialog dialog) { manager.ForeachContactData(update); return; }

            var contacts = new List<ContactData>();
            manager.ForeachContactData(contacts.Add);
            int next = 0;

            void Step()
            {
                if (dialog.IsRemoved) return;
                
                if (!dialog.Slot.IsActive) 
                { 
                    dialog.RunInUpdates(1, Step); 
                    return; 
                }   
                
                for (int n = 0; n < Math.Max(1, BATCH_COUNT.Value) && next < contacts.Count; n++, next++)
                {
                    var data = contacts[next];
                    if (ReferenceEquals(manager.GetContact(data.UserId), data.Contact)) 
                    
                    for (int i = 0; i < 5; i++)
                    {
                        update(data);
                    } 
                }
                if (next < contacts.Count) dialog.RunInUpdates(Math.Max(1, UPDATE_DELAY.Value), Step);
            }
            Step();
        }

        private static readonly ConditionalWeakTable<ContactsDialog, StrongBox<int>> SearchPasses = new();

        [HarmonyPatch("SearchTextChanged", typeof(TextEditor))]
        [HarmonyPrefix]
        private static void SearchPrefix(ref Dictionary<string, ContactItem> ____contactItems, out Dictionary<string, ContactItem> __state)
        {
            __state = ____contactItems;
            ____contactItems = []; 
        }

        [HarmonyPatch("SearchTextChanged", typeof(TextEditor))]
        [HarmonyFinalizer]
        private static Exception SearchFinalizer(ContactsDialog __instance, TextEditor editor,
            ref Dictionary<string, ContactItem> ____contactItems, Dictionary<string, ContactItem> __state, Exception __exception)
        {
            ____contactItems = __state;
            if (__exception != null) return __exception;

            string term = editor.TargetString?.Trim().ToLower();
            var pass = SearchPasses.GetValue(__instance, _ => new StrongBox<int>());
            pass.Value = pass.Value + 1;
            int id = pass.Value;                                    
            var items = new List<ContactItem>(____contactItems.Values);
            int next = 0;

            void Step()
            {
                if (__instance.IsRemoved || pass.Value != id) return;
                for (int n = 0; n < Math.Max(1, BATCH_COUNT.Value) && next < items.Count; n++, next++)
                {
                    var item = items[next];
                    if (item.IsRemoved) continue;
                    item.Slot.ActiveSelf = string.IsNullOrWhiteSpace(term)
                        || item.Username.StartsWith(term, StringComparison.InvariantCultureIgnoreCase)
                        || item.AlternateNames.Any(name => name.StartsWith(term, StringComparison.InvariantCulture));
                }
                if (next < items.Count) __instance.RunInUpdates(Math.Max(1, UPDATE_DELAY.Value), Step);
            }
            Step();  
            return null;
        }
    }

    private static bool IsPinned(Contact contact) => PINNED_CONTACTS.Value.Contains(contact.ContactUserId) || PINNED_CONTACTS.Value.Contains(contact.ContactUsername);

    private static bool IsHiddenOffline(ContactItem c)
    {
        try
        {
            if (c.HasMessages) return false;
            if (PINNED_PRIORITY.Value != -1 && (PINNED_CONTACTS.Value.Contains(c.Data.UserId) || PINNED_CONTACTS.Value.Contains(c.Username))) return false;
            if (RESONITE_PRIORITY.Value != -1 && c.Data.Contact.ContactUserId == "U-Resonite") return false;
            if (SELF_PRIORITY.Value != -1 && c.Data.Contact.IsSelfContact) return false;
            if (CONTACT_REQUEST_ORDER.Value != -1 && c.Data.Contact.IsContactRequest) return false;

            var sessionType = c.Data.CurrentStatus?.SessionType ?? UserSessionType.Unknown;
            if (sessionType == UserSessionType.Headless) return false;

            var status = c.Data.CurrentStatus?.OnlineStatus ?? OnlineStatus.Offline;
            return status == OnlineStatus.Offline || status == OnlineStatus.Invisible;
        }
        catch
        {
            return false;
        }
    }

    public static List<ContactItem> SortContacts(List<ContactItem> contacts)
    {
        var mode = JOINABLE_GROUPING.Value;

        var keyed = contacts.Select(c =>
        {
            var priority = GetPriority(c, out var join);
            var joinable = join == JoinState.Join;
            var inGroup = mode == JoinableGrouping.SeparateGroup && joinable;
            var groupPriority = inGroup ? JOINABLE_PRIORITY.Value : priority;
            return (contact: c, priority, groupPriority, joinable, inGroup);
        });

        var ordered = keyed
            .OrderByDescending(x => x.groupPriority)
            .ThenByDescending(x => x.inGroup);

        switch (mode)
        {
            case JoinableGrouping.SeparateGroup:
                if (!ALPHABETICAL_SORT.Value)
                    ordered = ordered.ThenByDescending(x => x.inGroup ? x.priority : 0);
                break;

            case JoinableGrouping.WithinStatus:
                ordered = ordered.ThenByDescending(x => x.joinable);
                break;
        }

        if (ALPHABETICAL_SORT.Value)
            ordered = ordered.ThenBy(x => x.contact.Username);

        return ordered.Select(x => x.contact).ToList();
    }

    private static int GetPriority(ContactItem c, out JoinState join)
    {
        join = JoinState.None;
        try
        {
            var status = c.Data.CurrentStatus?.OnlineStatus ?? OnlineStatus.Offline;
            var sessionType = c.Data.CurrentStatus?.SessionType ?? UserSessionType.Unknown;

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

            var session = c.Data.CurrentSessionInfo;
            if (session != null)
            {
                // Same as the game's Join button: a session exists, it's compatible, and it isn't our own.
                if (session.IsCompatible() && session.HostUserSessionId != c.Cloud.Status.UserSessionId)
                    join = JoinState.Join;
            }
            else if (status != OnlineStatus.Offline)
            {
                // Same as the game's Ask to Join button: no session, but the contact is online.
                join = JoinState.AskToJoin;
            }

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
        catch
        {
            join = JoinState.None;
            return 0;
        }
    }

    public class StringList : List<string>
    {
        public StringList() { }

        public StringList(IEnumerable<string> items) : base(items) { }

        public override string ToString() => string.Join(", ", this.Select(s => s.Trim()));

        public static StringList Parse(string str) => new StringList(str.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
    }
}
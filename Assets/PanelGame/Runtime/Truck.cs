// Your service van, backed up to the open garage door, and its screen (T, or click the van):
//  - On the truck: what's on its shelves. Standing at the van, put this job's breaker, cable and connectors on the table
//    in the garage, or send things back.
//  - Supply house: Bus Bar Electric Supply (a made-up name). Add boxes, coils and breakers to an order; it's paid in cash
//    first and the rest goes on your account, paid out of your next payday. A run in the middle of a job costs time and
//    energy; restocking from the payday screen is free.
//  - Van upgrades: shelving, stacking bins and a high roof for more room; a ladder rack, conduit tube and reel rack.
//  - Tool tree: the same tree as the career screen.
// Also builds the yard you see out the garage door: driveway, lawn, fences, a hedge and a tree, siding and shingle roofs.
// The van is a plain white cargo van with no badges or brand.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace PanelGame
{
    public sealed partial class GameController
    {
        enum TruckTab { Stock, Supply, Upgrades, Tools }

        static readonly Color SkyColor = new Color(0.58f, 0.74f, 0.92f);

        bool truckOpen;
        string truckError;   // the last exception a van tab threw, shown in the window
        TruckTab truckTab;
        Vector2 truckScroll, cartScroll;
        readonly List<OrderLine> cart = new List<OrderLine>();
        bool restockFree;                     // opened from the payday screen: you stop at the counter on the way home
        readonly HashSet<string> openGroups = new HashSet<string> { "Romex (NM-B)", "Breakers" };
        System.Action truckAction;            // button actions run after the window is drawn, so its layout never changes mid-event
        Transform vanRoot, yard;

        // the van, backed up to the garage door with its rear doors open (the back faces +x)
        const float VanRear = -4.3f, VanFront = -9.9f, VanZ0 = -2.6f, VanZ1 = -0.6f;
        const float VanCargoFront = -7.6f;          // the bulkhead behind the seats
        const float VanFloorY = FloorY + 0.55f;     // the cargo floor
        static readonly Rect VanRect = Rect.MinMaxRect(VanFront - 0.05f, VanZ0 - 0.1f, VanRear + 0.1f, VanZ1 + 0.1f);
        static readonly Vector3 VanStand = new Vector3(-3.6f, 0f, -1.6f);   // just out the garage door, at the van's back doors

        bool SupplyRunFree => restockFree || lastPayout != null;

        /// <summary>Standing outside, close enough to the van to reach its shelves.</summary>
        bool NearVan
        {
            get
            {
                if (!walkMode || level != Level.Main || player == null) return false;
                var p = player.position;
                if (p.x > -2.4f || p.z < -4f) return false;   // in the driveway, or in the open garage door
                float dx = Mathf.Max(Mathf.Max(VanRect.xMin - p.x, 0f), p.x - VanRect.xMax);
                float dz = Mathf.Max(Mathf.Max(VanRect.yMin - p.z, 0f), p.z - VanRect.yMax);
                return dx * dx + dz * dz < 2.4f * 2.4f;   // about arm's reach plus a step, like clicking it
            }
        }

        void OpenTruck(TruckTab tab)
        {
            truckOpen = true;
            truckTab = tab;
            careerOpen = false;
            truckScroll = Vector2.zero;
        }

        /// <summary>Walks you out to the back of the van.</summary>
        void ViewVan()
        {
            if (!walkMode) ToggleWalk();
            if (!walkMode) return;
            GoTo(Level.Main, VanStand, -90f, "You're at the back of your van. Click it (or press T) to see what's on the truck and carry this job's materials in.");
            FacePoint(new Vector3(VanRear - 1.4f, VanFloorY + 0.5f, (VanZ0 + VanZ1) / 2f));
        }

        void Later(System.Action a) => truckAction += a;

        // ================= the truck window =================

        void DrawTruckWindow(float vw)
        {
            var t = profile.Truck;
            var rect = new Rect(vw / 2 - 420, 40, 840, 810);
            GUI.Box(rect, "");
            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Your service van</b>", title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (T)", GUILayout.Width(90))) Later(() => truckOpen = false);
            GUILayout.EndHorizontal();
            GUILayout.Label($"Cash ${profile.Money}     {SupplyHouse.Name} account: ${profile.Account} owed, ${profile.CreditLeft} credit left     " +
                            $"Shelf room: {t.Used:0.#} of {t.Capacity} units used", small);
            int tab = GUILayout.Toolbar((int)truckTab, new[] { "On the truck", "Supply house", "Van upgrades", "Tool tree" });
            if (tab != (int)truckTab) Later(() => { truckTab = (TruckTab)tab; truckScroll = Vector2.zero; });
            GUILayout.Space(6);
            // if a tab ever breaks, say so in the window instead of leaving it blank (and log it for the Console)
            if (truckError != null) GUILayout.Label($"This tab hit a bug: {truckError}. Copy this line (or the red error in Unity's Console) to Claude.", danger);
            truckScroll = GUILayout.BeginScrollView(truckScroll, GUILayout.Height(truckTab == TruckTab.Supply ? 430 : 690));
            try
            {
                switch (truckTab)
                {
                    case TruckTab.Stock: StockTab(); break;
                    case TruckTab.Supply: SupplyTab(); break;
                    case TruckTab.Upgrades: UpgradesTab(); break;
                    default:
                        GUILayout.Label("Your tools ride in the van; the ones you use go on your tool belt.", small);
                        ToolsTab();
                        break;
                }
                if (Event.current.type == EventType.Repaint) truckError = null;
            }
            catch (System.Exception e) when (!(e is ExitGUIException))
            {
                if (truckError == null) Debug.LogException(e);
                truckError = e.GetType().Name + ": " + e.Message;
            }
            GUILayout.EndScrollView();
            if (truckTab == TruckTab.Supply) DrawCart();
            GUILayout.EndArea();

            var act = truckAction;
            truckAction = null;
            act?.Invoke();
        }

        // ---------- on the truck ----------

        void StockTab()
        {
            var t = profile.Truck;
            if (job.IsRepair) GUILayout.Label("Service call: you troubleshoot with what's on your belt. The truck's stock is here for your next install.", small);
            else if (lastPayout != null) GUILayout.Label("This job is done. Restock at the supply house, and load the table at your next work order.", small);
            else if (NearVan) GUILayout.Label(job.IsRoughJob ? "You're at the van. Carry in what the rough-in needs: it goes on the bonus room floor, just inside the new doorway."
                                            : job.IsDeviceJob ? "You're at the van. Put what this job needs in your bucket (it goes by the box), then head back inside."
                                                            : "You're at the van. Put what this job needs on the table, then head back inside.", good);
            else GUILayout.Label(walkMode
                ? "To carry things in, walk out the open garage door on the left to your van in the driveway (or use Look at: Van). You can send things back to the truck from anywhere."
                : "Press V to walk, then go out to your van in the driveway (Look at: Van takes you there) to carry things in.", warn);

            // what's on the table (or in your bucket by the box) now
            GUILayout.Space(4);
            if (job.IsRoughJob)
            {
                var s = job.Rough;
                GUILayout.Label($"<b>In the bonus room</b>     {tableCables.Count} coil(s), {tableBoxes.Count} stack(s) of boxes, {tableBags.Count} carton(s). Carry in as many as the job needs (each trip is one more 250 ft coil, stack of 10 boxes, or carton), and send any of it back to the truck whenever you like.", wrap);
                if (tableCables.Count + tableBoxes.Count + tableBags.Count > 0 && GUILayout.Button("Send it all back to the truck", GUILayout.Width(260)))
                    Later(() => { tableCables.Clear(); tableBoxes.Clear(); tableBags.Clear(); pullFrom = null; pullVia.Clear(); BuildTableItems(); RebuildRough(); Say("Everything in the bonus room went back on the truck. What's already in the walls stays there."); });
                if (tableCables.Count + tableBoxes.Count + tableBags.Count == 0) GUILayout.Label("Nothing yet.", small);
                foreach (var id in tableCables.ToList())
                {
                    string cid = id;
                    var def = Catalog.Cable(id);
                    TableRow($"{def.Name}  ({CoilLeft(def)} ft left in the room, {Units(id)} coil(s))", null, () => ReturnToTruck(tableCables, cid, def.Short));
                }
                foreach (var id in tableBoxes.ToList())
                {
                    string bid = id;
                    var def = RoughBoxes.Get(id);
                    TableRow($"Stack of {def.Name}  ({BoxesLeft(def)} left in the room, {Units(id)} stack(s))", null, () => ReturnToTruck(tableBoxes, bid, def.Short));
                }
                foreach (var id in tableBags.ToList())
                {
                    string gid = id;
                    TableRow(BagName(id), null, () => ReturnToTruck(tableBags, gid, BagName(gid)));
                }
            }
            else if (job.IsDeviceJob)
            {
                GUILayout.Label($"<b>In your bucket</b> by the box     {tableDevices.Count}/{TableDeviceRoom} devices and plates, {tableBags.Count}/{TableBagRoom} boxes of connectors", wrap);
                if (tableDevices.Count + tableBags.Count == 0) GUILayout.Label("Nothing yet.", small);
                var b = job.Box;
                bool devShown = false, plateShown = false, braceShown = false;
                foreach (var id in tableDevices.ToList())
                {
                    string did = id;
                    string name = SupplyHouse.Get(id)?.Name ?? id;
                    bool onWall = id == b.New?.Def.Id && !devShown || id == "fanbrace" && b.BraceUsed && !braceShown;
                    if (onWall && id == "fanbrace") braceShown = true; else if (onWall) devShown = true;
                    bool plateOn = !onWall && id == b.NewPlateId && b.PlateOn && !plateShown;
                    if (plateOn) plateShown = true;
                    TableRow(name, onWall ? (b.Place == BoxPlace.Disconnect ? "On the wall" : "In the box") : plateOn ? "On the box" : null,
                        () => ReturnToTruck(tableDevices, did, name));
                }
            }
            else
            {
                GUILayout.Label($"<b>On the table</b>     {tableBreakers.Count}/{TableBreakerRoom} breakers, {tableCables.Count}/{TableCableRoom} coils, {tableBags.Count}/{TableBagRoom} bags", wrap);
                if (tableBreakers.Count + tableCables.Count + tableBags.Count == 0) GUILayout.Label("Nothing yet.", small);
            }
            string installed = job.NewBreakerSlot?.Breaker.Id;
            bool shownInstalled = false;
            if (!job.IsRoughJob)
            {
            var inSub = SubJob && job.Box.New != null ? job.Box.New.Brk.Where(x => x != null && x != "=").ToList() : new List<string>();
            foreach (var id in tableBreakers.ToList())
            {
                bool inPanel = SubJob ? inSub.Remove(id) : id == installed && !shownInstalled;
                if (inPanel && !SubJob) shownInstalled = true;
                string bid = id;
                TableRow(Catalog.Breaker(id).Name, inPanel ? "In the panel" : null, () => ReturnToTruck(tableBreakers, bid, Catalog.Breaker(bid).Name));
            }
            foreach (var id in tableCables.ToList())
            {
                bool pulled = job.CableRun && job.Cable.Def.Id == id;
                string cid = id;
                TableRow($"{Catalog.Cable(id).Name}  ({t.Count(id)} ft on the truck)", pulled ? "Pulled into the panel" : null, () => ReturnToTruck(tableCables, cid, Catalog.Cable(cid).Short));
            }
            foreach (var id in tableBags.ToList())
            {
                string gid = id;
                string name = SupplyHouse.Get(id)?.Name ?? id;
                TableRow(id == "wirenut" ? "Box of wire nuts" : id == "lever" ? "Box of lever connectors" : $"Bag of {name}s", null, () => ReturnToTruck(tableBags, gid, name));
            }
            }

            // what's on the shelves
            GUILayout.Space(10);
            GUILayout.Label("<b>On the truck</b>", wrap);
            var stocked = SupplyHouse.Items.Where(d => t.Count(d.Id) > 0).ToList();
            if (stocked.Count == 0) GUILayout.Label("The shelves are bare. Order from the supply house.", warn);
            string group = null;
            foreach (var d in stocked)
            {
                if (d.Group != group) { group = d.Group; GUILayout.Label(group, small); }
                int n = t.Count(d.Id);
                int onTable = d.Kind == StockKind.Breaker ? tableBreakers.Count(x => x == d.Id)
                    : d.Kind == StockKind.Device || d.Kind == StockKind.Plate || d.Kind == StockKind.Fuse ? tableDevices.Count(x => x == d.Id)
                    : job.IsRoughJob ? Units(d.Id) : 0;
                GUILayout.BeginHorizontal(GUI.skin.box);
                string extra = onTable > 0 ? (job.IsRoughJob ? $"  ({Carried(d.Id)} of {n} carried in)" : job.IsDeviceJob ? $"  ({onTable} in your bucket)" : $"  ({onTable} on the table)") : "";
                if (d.IsCable && !job.IsRepair && !job.IsDeviceJob && !job.IsRoughJob && lastPayout == null && n < job.CableFeet) extra += $"  Short: this run takes {job.CableFeet} ft";
                GUILayout.Label($"<b>{d.Name}</b>   {d.Amount(n)}{extra}", small, GUILayout.Width(470));
                GUILayout.FlexibleSpace();
                if (t.Has("bins") && t.Low(d.Id)) GUILayout.Label("Running low", warn, GUILayout.Width(95));
                string why = WhyCantTable(d);
                if (why != null) GUILayout.Label(why, small, GUILayout.Width(170));
                else
                {
                    var def = d;
                    if (GUILayout.Button(job.IsRoughJob ? "Carry it in" : job.IsDeviceJob ? "Put in bucket" : "Put on table", GUILayout.Width(170))) Later(() => PutOnTable(def));
                }
                GUILayout.EndHorizontal();
            }
        }

        void TableRow(string name, string blocked, System.Action back)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, small, GUILayout.Width(560));
            GUILayout.FlexibleSpace();
            if (blocked != null) GUILayout.Label(blocked, good, GUILayout.Width(170));
            else if (GUILayout.Button("Back to truck", GUILayout.Width(170))) Later(back);
            GUILayout.EndHorizontal();
        }

        /// <summary>Why this item can't go on the table right now, or null if it can.</summary>
        string WhyCantTable(StockDef d)
        {
            if (job.IsRepair) return "Not for a service call";
            if (lastPayout != null) return "This job's done";
            var t = profile.Truck;
            bool boxJob = job.IsDeviceJob;   // the materials go in a bucket by the box, not on the garage table
            bool rough = job.IsRoughJob;     // they go on the bonus room floor
            string here = rough ? "In the bonus room" : boxJob ? "In your bucket" : "On the table";
            switch (d.Kind)
            {
                case StockKind.Breaker when SubJob:
                    if (t.Count(d.Id) - tableBreakers.Count(x => x == d.Id) <= 0) return "All in your bucket";
                    if (tableBreakers.Count >= 10) return "Your bucket is full";
                    break;
                case StockKind.Feeder:
                    if (!SubJob) return "For panel jobs";
                    if (tableBags.Contains(d.Id)) return "By your bucket";
                    if (tableBags.Count >= TableBagRoom) return "Your bucket is full";
                    break;
                case StockKind.Breaker:
                    if (boxJob || rough) return "Not for this job";
                    if (t.Count(d.Id) - tableBreakers.Count(x => x == d.Id) <= 0) return "All on the table";
                    if (tableBreakers.Count >= TableBreakerRoom) return "No room for more breakers";
                    break;
                case StockKind.Cable:
                    if (boxJob) return "Not for this job";
                    if (job.Cable != null && job.Cable.Def.Leads) return "The protector has its own leads";
                    if (rough && Catalog.Cable(d.Id)?.Kind != CableKind.NM) return "Rough-in is NM";
                    if (rough)
                    {
                        if (Carried(d.Id) >= t.Count(d.Id)) return "All of it's in the room";
                        break;
                    }
                    if (tableCables.Contains(d.Id)) return here;
                    if (tableCables.Count >= TableCableRoom) return "No room for another coil";
                    break;
                case StockKind.Coming:
                    return "Not stocked yet";
                case StockKind.Device:
                case StockKind.Plate:
                case StockKind.Fuse:
                    if (!boxJob) return "For device work";
                    if (t.Count(d.Id) - tableDevices.Count(x => x == d.Id) <= 0) return "All in your bucket";
                    if (tableDevices.Count >= TableDeviceRoom) return "Your bucket is full";
                    break;
                case StockKind.Box:
                    if (!rough) return "For rough-in work";
                    if (Carried(d.Id) >= t.Count(d.Id)) return "All of them are in the room";
                    break;
                case StockKind.Staples:
                case StockKind.NailPlate:
                    if (!rough) return "For rough-in work";
                    if (Carried(d.Id) >= t.Count(d.Id)) return "All of them are in the room";
                    break;
                case StockKind.Connector:
                    if (boxJob || rough) return "Not for this job";
                    if (tableBags.Contains(d.Id)) return "On the table";
                    if (tableBags.Count >= TableBagRoom) return "No room for another bag";
                    break;
                case StockKind.Tap:
                    if (job.Box?.Place != BoxPlace.Service) return "Stays on the truck: for service work";
                    if (tableBags.Contains(d.Id)) return "In your bucket";
                    if (tableBags.Count >= TableBagRoom) return "Your bucket is full";
                    break;
                case StockKind.Lever:
                    if (!boxJob) return "For device work";
                    if (tableBags.Contains(d.Id)) return "In your bucket";
                    if (tableBags.Count >= TableBagRoom) return "Your bucket is full";
                    break;
                default:
                    if (rough)
                    {
                        if (Carried(d.Id) >= t.Count(d.Id)) return "All of them are in the room";
                        break;
                    }
                    if (tableBags.Contains(d.Id)) return here;
                    if (tableBags.Count >= TableBagRoom) return boxJob ? "Your bucket is full" : "No room for another bag";
                    break;
            }
            if (!NearVan) return "Walk out to the van";
            return null;
        }

        void PutOnTable(StockDef d)
        {
            if (WhyCantTable(d) != null) return;
            if (d.Kind == StockKind.Breaker) tableBreakers.Add(d.Id);
            else if (d.Kind == StockKind.Cable) tableCables.Add(d.Id);
            else if (d.Kind == StockKind.Device || d.Kind == StockKind.Plate || d.Kind == StockKind.Fuse) tableDevices.Add(d.Id);
            else if (d.Kind == StockKind.Box) tableBoxes.Add(d.Id);
            else tableBags.Add(d.Id);
            profile.Fatigue.Minutes += 1;   // a trip in and out
            BuildTableItems();
            RebuildRough();
            Say(job.IsRoughJob ? $"You carried the {d.Name} into the bonus room and set it on the floor inside the doorway."
                : d.Kind == StockKind.Cable
                ? $"You carried the {d.Name} in and set it on the table: {profile.Truck.Count(d.Id)} ft on the coil."
                : job.IsDeviceJob ? $"You put the {d.Name} in your bucket. It's by the box {BoxWhere(job.Box)}."
                : $"You carried the {d.Name} in and set it on the table.");
        }

        void ReturnToTruck(List<string> list, string id, string name)
        {
            if (!list.Remove(id)) return;
            if (job.IsRoughJob && list == tableCables) { pullFrom = null; pullVia.Clear(); }
            BuildTableItems();
            RebuildRough();
            Say($"The {name} went back on the truck.");
        }

        // ---------- the supply house counter ----------

        void SupplyTab()
        {
            var t = profile.Truck;
            GUILayout.Label($"<b>{SupplyHouse.Name}</b>. List prices" + (profile.CounterDiscount > 0
                ? $", less your {profile.CounterDiscount * 100:0}% contractor discount (Estimating)."
                : ". Estimating skill gets you a contractor discount at the counter."), small);
            GUILayout.Label(SupplyRunFree
                ? "You stop by on the way home: no time comes off a job."
                : $"A supply run in the middle of a job takes {t.SupplyRunMinutes} minutes and {Truck.SupplyRunEnergy} energy" + (t.Has("bins") ? " (your bins save you 10 minutes of hunting)." : "."),
                SupplyRunFree ? good : warn);
            foreach (var grp in SupplyHouse.Items.Select(i => i.Group).Distinct().ToList())
            {
                bool open = openGroups.Contains(grp);
                string g = grp;
                if (GUILayout.Button((open ? "[-]  " : "[+]  ") + grp, GUILayout.Height(26)))
                    Later(() => { if (!openGroups.Remove(g)) openGroups.Add(g); });
                if (!open) continue;
                foreach (var d in SupplyHouse.Items.Where(i => i.Group == grp))
                {
                    var def = d;
                    GUILayout.BeginHorizontal(GUI.skin.box);
                    GUILayout.BeginVertical(GUILayout.Width(500));
                    GUILayout.Label($"<b>{d.Name}</b>" + (t.Count(d.Id) > 0 ? $"     {d.Amount(t.Count(d.Id))} on the truck" : ""), small);
                    GUILayout.Label(d.UsedFor, small);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();
                    if (d.Coming != null) GUILayout.Label($"Coming in {d.Coming}", warn, GUILayout.Width(120));
                    else
                    {
                        if (d.SmallQty > 0 && GUILayout.Button($"+ {d.SmallQty} ft coil\n${UnitPrice(d, true)}", GUILayout.Width(115), GUILayout.Height(40))) Later(() => AddToCart(def, true));
                        string pack = d.PackQty > 1 ? $"+ {d.PackName}" : "+ 1";
                        if (GUILayout.Button($"{pack}\n${UnitPrice(d, false)}", GUILayout.Width(115), GUILayout.Height(40))) Later(() => AddToCart(def, false));
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        int UnitPrice(StockDef d, bool small) => profile.PriceOf(new OrderLine { Def = d, Small = small });

        void AddToCart(StockDef d, bool small)
        {
            var l = cart.FirstOrDefault(x => x.Def == d && x.Small == small);
            if (l != null) l.Count++;
            else cart.Add(new OrderLine { Def = d, Small = small });
        }

        void DrawCart()
        {
            var t = profile.Truck;
            GUILayout.Space(4);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Your order</b>", wrap);
            GUILayout.FlexibleSpace();
            if (cart.Count > 0 && GUILayout.Button("Clear", GUILayout.Width(70))) Later(() => cart.Clear());
            GUILayout.EndHorizontal();
            if (cart.Count == 0) GUILayout.Label("Empty. Open a section above and add boxes, coils or breakers.", small);
            else
            {
                cartScroll = GUILayout.BeginScrollView(cartScroll, GUILayout.Height(Mathf.Min(cart.Count, 4) * 26 + 8));
                foreach (var l in cart)
                {
                    var line = l;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(l.What, small, GUILayout.Width(560));
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"${profile.PriceOf(l)}", small, GUILayout.Width(60));
                    if (GUILayout.Button("-", GUILayout.Width(28))) Later(() => { line.Count--; if (line.Count <= 0) cart.Remove(line); });
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
                double need = cart.Sum(l => l.Def.Bulk(l.Units));
                GUILayout.Label($"<b>Total ${profile.PriceOf(cart)}</b>" + (profile.CounterDiscount > 0 ? $" after your {profile.CounterDiscount * 100:0}% discount" : "") +
                                $"     Shelf room: needs {need:0.#}, {t.Capacity - t.Used:0.#} free", wrap);
                string why = profile.WhyCantOrder(cart);
                if (why != null) GUILayout.Label(why, warn);
                GUI.enabled = why == null;
                string label = SupplyRunFree ? "Buy it and load the van" : $"Drive over and buy it ({t.SupplyRunMinutes} min, {Truck.SupplyRunEnergy} energy)";
                if (GUILayout.Button(label, GUILayout.Height(32))) Later(PlaceOrder);
                GUI.enabled = true;
            }
            GUILayout.EndVertical();
        }

        void PlaceOrder()
        {
            string why = profile.WhyCantOrder(cart);
            if (why != null) { Say(why); return; }
            int cost = profile.PriceOf(cart), cashBefore = profile.Money;
            profile.Order(cart);
            int onAccount = cost - (cashBefore - profile.Money);
            string run = "";
            if (!SupplyRunFree)
            {
                var f = profile.Fatigue;
                f.Minutes += profile.Truck.SupplyRunMinutes;
                f.Energy = System.Math.Max(0, f.Energy - Truck.SupplyRunEnergy);
                run = $" The run took {profile.Truck.SupplyRunMinutes} minutes.";
            }
            Say($"Bought ${cost} of stock at {SupplyHouse.Name}" + (onAccount > 0 ? $" (${onAccount} of it on your account, paid out of your next payday)" : "") +
                ". It's on the truck." + run);
            cart.Clear();
            SaveProfile();
            RebuildVan();
            BuildTableItems();   // the coils on the table show the new footage
        }

        // ---------- van upgrades ----------

        void UpgradesTab()
        {
            var t = profile.Truck;
            GUILayout.Label($"Shelf room: {t.Used:0.#} of {t.Capacity} units used. A 250 ft box of 14/2 or 12/2 takes 6 units, a breaker half a unit, " +
                            "a bag of connectors or a box of wire nuts 1. Upgrades are paid in cash.", small);
            foreach (var branch in SupplyHouse.Upgrades.Select(u => u.Branch).Distinct().ToList())
            {
                GUILayout.Space(6);
                GUILayout.Label($"<b>{branch}</b>", wrap);
                GUILayout.BeginHorizontal();
                foreach (var u in SupplyHouse.Upgrades.Where(x => x.Branch == branch).OrderBy(x => x.Tier))
                {
                    var up = u;
                    GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(240), GUILayout.MinHeight(170));
                    GUILayout.Label($"<b>Tier {u.Tier}</b>  {u.Name}  (+{u.Capacity} units)", small);
                    GUILayout.Label(u.Effect, small);
                    if (u.Later != null) GUILayout.Label(u.Later, small);
                    GUILayout.FlexibleSpace();
                    string why = profile.WhyCantUpgrade(u);
                    if (why == "Owned") GUILayout.Label("Owned", good);
                    else if (why != null) GUILayout.Label(why, warn);
                    else if (GUILayout.Button($"Buy ${u.Price}"))
                        Later(() =>
                        {
                            if (!profile.BuyUpgrade(up)) return;
                            SaveProfile();
                            RebuildVan();
                            Say($"The van has a new {up.Name.ToLowerInvariant()}: {profile.Truck.Capacity} units of room now." + (up.Later != null ? " " + up.Later : ""));
                        });
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
        }

        // ================= the van =================

        GameObject Vb(string name, Vector3 pos, Vector3 size, Material mat, float round = -1f)
        {
            var go = Box(name, pos, size, mat, vanRoot);
            NoCollider(go);
            Rounded.Soften(go, round);   // v1.5: soft edges
            return go;
        }

        GameObject VCyl(string name, Vector3 pos, float dia, float h, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(vanRoot, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = new Vector3(dia, h / 2f, dia);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            NoCollider(go);
            return go;
        }

        /// <summary>The van's own materials. They live as long as the game: the house's materials are destroyed whenever
        /// a new customer's house is built, and a renderer left holding a destroyed material draws bright purple.</summary>
        readonly Dictionary<string, Material> vanMats = new Dictionary<string, Material>();

        Material VanMat(string key, Color c, float metallic = 0f, float smoothness = 0.3f, Texture2D tex = null, float tiling = 1f)
        {
            if (vanMats.TryGetValue(key, out var m) && m != null) return m;
            m = PanelArt.Mat(c, metallic, smoothness);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (tiling > 0f) m.mainTextureScale = new Vector2(tiling, tiling);
            }
            vanMats[key] = m;
            return m;
        }

        /// <summary>Builds the van from scratch: called at the start, and after you buy stock or an upgrade.</summary>
        void RebuildVan()
        {
            if (profile == null) return;
            if (vanRoot != null) Destroy(vanRoot.gameObject);
            vanRoot = new GameObject("Service van").transform;
            var t = profile.Truck;
            bool high = t.Has("highroof"), shelving = t.Has("shelving"), bins = t.Has("bins"), reels = t.Has("reelrack");

            var paint = VanMat("van paint", new Color(0.93f, 0.93f, 0.92f), 0.3f, 0.7f);
            var black = VanMat("van black", new Color(0.07f, 0.07f, 0.08f), 0f, 0.35f);
            var glass = VanMat("van glass", new Color(0.05f, 0.06f, 0.07f), 0.3f, 0.92f);
            var lining = VanMat("van lining", new Color(0.6f, 0.61f, 0.62f), 0.3f, 0.35f);
            var mat = VanMat("van floor", new Color(0.18f, 0.18f, 0.18f), 0f, 0.3f, PanelArt.Noise, 4f);
            var tire = VanMat("tire", new Color(0.05f, 0.05f, 0.05f), 0f, 0.25f);
            var hub = VanMat("hub", new Color(0.55f, 0.56f, 0.58f), 0.8f, 0.5f);
            var tail = VanMat("tail light", new Color(0.6f, 0.05f, 0.04f), 0f, 0.8f);
            var head = VanMat("head light", new Color(0.9f, 0.9f, 0.85f), 0.2f, 0.9f);
            var steel = VanMat("shelf steel", new Color(0.32f, 0.33f, 0.35f), 0.6f, 0.4f);

            float zc = (VanZ0 + VanZ1) / 2f, wid = VanZ1 - VanZ0;
            float bodyY0 = FloorY + 0.42f;                  // bottom of the body panels
            float roofY = FloorY + (high ? 2.7f : 2.2f);   // top of the cargo roof
            float cabTop = FloorY + 2.05f, beltY = FloorY + 1.22f;
            float hoodX = VanFront + 0.75f;                 // the hood runs from the bumper to the windshield
            float cargoLen = VanRear - VanCargoFront, cargoMid = (VanRear + VanCargoFront) / 2f;

            // ---- cargo box: floor, sides, roof, bulkhead; the back is open ----
            Vb("Cargo floor", new Vector3(cargoMid, VanFloorY - 0.06f, zc), new Vector3(cargoLen, 0.12f, wid), paint);
            Vb("Floor mat", new Vector3(cargoMid - 0.02f, VanFloorY + 0.003f, zc), new Vector3(cargoLen - 0.08f, 0.006f, wid - 0.1f), mat);
            Vb("Roof", new Vector3(cargoMid, roofY - 0.02f, zc), new Vector3(cargoLen, 0.04f, wid), paint);
            Vb("Bulkhead", new Vector3(VanCargoFront + 0.02f, (VanFloorY + roofY) / 2f, zc), new Vector3(0.04f, roofY - VanFloorY, wid - 0.04f), lining);
            Vb("Rear header", new Vector3(VanRear - 0.04f, roofY - 0.06f, zc), new Vector3(0.08f, 0.12f, wid), paint);
            Vb("Rear bumper", new Vector3(VanRear + 0.05f, FloorY + 0.42f, zc), new Vector3(0.12f, 0.14f, wid + 0.04f), black, 0.04f);
            Vb("Rear step", new Vector3(VanRear + 0.15f, FloorY + 0.36f, zc), new Vector3(0.12f, 0.03f, 0.7f), black);
            if (high) Vb("High roof front", new Vector3(VanCargoFront - 0.12f, (cabTop + roofY) / 2f, zc), new Vector3(0.24f, roofY - cabTop, wid - 0.04f), paint);
            foreach (float s in new[] { -1f, 1f })
            {
                float wz = zc + s * (wid / 2f - 0.02f);
                Vb("Side", new Vector3(cargoMid, (bodyY0 + roofY) / 2f, wz), new Vector3(cargoLen, roofY - bodyY0, 0.04f), paint);
                Vb("Side lining", new Vector3(cargoMid, (VanFloorY + roofY) / 2f, wz - s * 0.025f), new Vector3(cargoLen - 0.04f, roofY - VanFloorY - 0.05f, 0.01f), lining);
                // your shop's lettering on both sides of the cargo box, ahead of the swung-open back doors
                var sign = new GameObject("Van lettering").transform;
                sign.SetParent(vanRoot, false);
                sign.position = new Vector3(VanCargoFront + 1.0f, FloorY + 1.45f, zc + s * (wid / 2f + 0.003f));
                sign.rotation = s > 0 ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity;
                Print(sign, "MICHAEL'S", new Vector3(0, 0.2f, 0), 0.2f, new Color(0.08f, 0.2f, 0.5f), TextAnchor.MiddleCenter, 1.5f, FontStyle.BoldAndItalic, null, 0.6f);
                Print(sign, "ELECTRICAL", new Vector3(0, 0.0f, 0), 0.17f, new Color(0.9f, 0.55f, 0.05f), TextAnchor.MiddleCenter, 1.5f, FontStyle.Bold, null, 0.6f);
                Print(sign, "Service  \u2022  Panels  \u2022  Generators  \u2022  EV Chargers", new Vector3(0, -0.16f, 0), 0.06f, new Color(0.15f, 0.15f, 0.18f), TextAnchor.MiddleCenter, 1.6f, FontStyle.Normal, null, 0.6f);
                Print(sign, "(555) 010-2026   Licensed & Insured", new Vector3(0, -0.26f, 0), 0.065f, new Color(0.08f, 0.2f, 0.5f), TextAnchor.MiddleCenter, 1.6f, FontStyle.Bold, null, 0.6f);
                Vb("Rear post", new Vector3(VanRear - 0.04f, (bodyY0 + roofY) / 2f, zc + s * (wid / 2f - 0.05f)), new Vector3(0.08f, roofY - bodyY0, 0.1f), paint);
                Vb("Tail light", new Vector3(VanRear + 0.002f, FloorY + 1.05f, zc + s * (wid / 2f - 0.05f)), new Vector3(0.01f, 0.4f, 0.08f), tail);
                // the back doors are swung all the way around, flat against the sides
                float doorL = wid / 2f - 0.05f, doorY0 = VanFloorY + 0.08f, doorH = roofY - doorY0 - 0.08f;
                float dz = zc + s * (wid / 2f + 0.025f);
                Vb("Rear door", new Vector3(VanRear - doorL / 2f, doorY0 + doorH / 2f, dz), new Vector3(doorL, doorH, 0.04f), paint);
                Vb("Rear door glass", new Vector3(VanRear - doorL / 2f, doorY0 + doorH * 0.75f, dz + s * 0.021f), new Vector3(doorL * 0.7f, doorH * 0.25f, 0.004f), glass);
                foreach (float wx in new[] { VanRear - 1.3f, VanFront + 0.72f })
                {
                    VCyl("Tire", new Vector3(wx, FloorY + 0.36f, zc + s * (wid / 2f - 0.1f)), 0.72f, 0.26f, tire, new Vector3(90, 0, 0));
                    VCyl("Hub", new Vector3(wx, FloorY + 0.36f, zc + s * (wid / 2f + 0.035f)), 0.4f, 0.02f, hub, new Vector3(90, 0, 0));
                }
                // the cab: lower body, the upper part behind the windshield, side windows and mirrors
                Vb("Side window", new Vector3(VanCargoFront - 0.62f, (beltY + cabTop) / 2f + 0.03f, zc + s * (wid / 2f + 0.002f)), new Vector3(0.85f, cabTop - beltY - 0.15f, 0.01f), glass);
                Vb("Mirror", new Vector3(hoodX + 0.42f, beltY + 0.25f, zc + s * (wid / 2f + 0.13f)), new Vector3(0.05f, 0.22f, 0.14f), black);
                Vb("Mirror arm", new Vector3(hoodX + 0.44f, beltY + 0.2f, zc + s * (wid / 2f + 0.05f)), new Vector3(0.03f, 0.03f, 0.12f), black);
                Vb("Headlight", new Vector3(VanFront - 0.004f, FloorY + 1.0f, zc + s * 0.72f), new Vector3(0.02f, 0.12f, 0.32f), head);
            }
            Vb("Cab", new Vector3((hoodX + VanCargoFront) / 2f, (bodyY0 + beltY) / 2f, zc), new Vector3(VanCargoFront - hoodX, beltY - bodyY0, wid), paint, 0.09f);
            Vb("Cab top", new Vector3((hoodX + 0.45f + VanCargoFront) / 2f, (beltY + cabTop) / 2f, zc), new Vector3(VanCargoFront - hoodX - 0.45f, cabTop - beltY, wid - 0.06f), paint, 0.1f);
            var ws = Vb("Windshield", new Vector3(hoodX + 0.225f, (beltY + cabTop) / 2f, zc), new Vector3(0.03f, Mathf.Sqrt(0.45f * 0.45f + (cabTop - beltY) * (cabTop - beltY)), wid - 0.12f), glass);
            ws.transform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(0.45f, cabTop - beltY) * Mathf.Rad2Deg);
            foreach (float s in new[] { -1f, 1f })   // the side glass under the slope of the windshield
            {
                float z = zc + s * (wid / 2f - 0.03f);
                Tri("Side glass", new Vector3(hoodX + 0.01f, beltY, z), new Vector3(hoodX + 0.45f, beltY, z), new Vector3(hoodX + 0.45f, cabTop, z), glass, vanRoot);
            }
            Vb("Hood", new Vector3((VanFront + hoodX) / 2f, (bodyY0 + beltY - 0.04f) / 2f, zc), new Vector3(hoodX - VanFront, beltY - 0.04f - bodyY0, wid - 0.06f), paint, 0.07f);
            Vb("Grille", new Vector3(VanFront - 0.006f, FloorY + 0.82f, zc), new Vector3(0.02f, 0.28f, 1.0f), black);
            Vb("Front bumper", new Vector3(VanFront - 0.03f, FloorY + 0.5f, zc), new Vector3(0.1f, 0.18f, wid + 0.04f), black, 0.05f);
            // sliding side door seams on the passenger side (+z)
            foreach (float x in new[] { VanCargoFront + 0.05f, VanCargoFront + 1.25f })
                Vb("Door seam", new Vector3(x, (bodyY0 + roofY) / 2f - 0.05f, VanZ1 + 0.001f), new Vector3(0.006f, roofY - bodyY0 - 0.25f, 0.004f), black);
            Vb("Door handle", new Vector3(VanCargoFront + 0.2f, beltY - 0.15f, VanZ1 + 0.006f), new Vector3(0.14f, 0.03f, 0.01f), black);

            // ---- the dome light, so you can see the shelves ----
            var lens = VanMat("dome lens", new Color(1f, 0.97f, 0.9f), 0f, 0.8f);
            PanelArt.SetEmission(lens, new Color(1f, 0.95f, 0.85f) * 1.2f);
            Vb("Dome light", new Vector3(cargoMid, roofY - 0.045f, zc), new Vector3(0.3f, 0.01f, 0.1f), lens);
            var dome = new GameObject("Dome light").AddComponent<Light>();
            dome.transform.SetParent(vanRoot, false);
            dome.transform.localPosition = new Vector3(cargoMid + 0.4f, roofY - 0.15f, zc);
            dome.type = LightType.Point;
            dome.range = 3.2f;
            dome.intensity = 1.1f;
            dome.color = new Color(1f, 0.95f, 0.86f);
            dome.shadows = LightShadows.None;
            dome.cullingMask = ~(HouseLayers | AdditionMask);

            // ---- inside: shelving, bins, the reel rack, and the stock ----
            var slots = new List<(Vector3 at, float room)>();
            float shelfD = 0.36f;
            float[] levels = shelving ? new[] { 0.04f, 0.44f, 0.84f, 1.24f } : new[] { 0f };
            foreach (float s in new[] { -1f, 1f })
            {
                float z = zc + s * (wid / 2f - 0.05f - shelfD / 2f);
                float x0 = VanRear - 0.12f - (s > 0 && reels ? 0.75f : 0f);
                float x1 = VanCargoFront + 0.06f + (s > 0 && bins ? 0.7f : 0f);
                if (shelving)
                {
                    foreach (float lv in levels)
                        Vb("Shelf", new Vector3((x0 + x1) / 2f, VanFloorY + lv, z), new Vector3(x0 - x1, 0.02f, shelfD), steel);
                    foreach (float x in new[] { x0, (x0 + x1) / 2f, x1 })
                    foreach (float dzz in new[] { -shelfD / 2f, shelfD / 2f })
                        Vb("Upright", new Vector3(x, VanFloorY + 0.65f, z + dzz), new Vector3(0.03f, 1.3f, 0.03f), steel);
                }
                for (int li = 0; li < levels.Length; li++)
                for (float x = x0 - 0.2f; x > x1 + 0.15f; x -= 0.34f)
                    slots.Add((new Vector3(x, VanFloorY + levels[li] + (shelving ? 0.01f : 0f), z), shelving ? 0.38f : 0.5f));
            }
            // fill from the back doors forward, where you can see it
            slots = slots.OrderByDescending(sl => Mathf.Round(sl.at.x * 10f)).ThenBy(sl => sl.at.y).ToList();
            int next = 0;
            foreach (var d in SupplyHouse.Items)
            {
                int n = t.Count(d.Id);
                if (n <= 0 || next >= slots.Count) continue;
                var (at, room) = slots[next++];
                BuildStockItem(d, n, at, room);
            }

            if (bins)
            {
                // a stack of modular bins on a dolly at the front of the passenger side: charcoal with olive latches
                var binMat = VanMat("bin charcoal", new Color(0.17f, 0.18f, 0.19f), 0f, 0.45f);
                var latch = VanMat("bin olive", new Color(0.42f, 0.46f, 0.26f), 0f, 0.5f);
                float bx = VanCargoFront + 0.4f, bz = zc + (wid / 2f - 0.27f), y = VanFloorY;
                Vb("Bin dolly", new Vector3(bx, y + 0.06f, bz), new Vector3(0.58f, 0.12f, 0.4f), binMat);
                y += 0.12f;
                foreach (float h in new[] { 0.3f, 0.2f, 0.12f, 0.12f })
                {
                    Vb("Stacking bin", new Vector3(bx, y + h / 2f, bz), new Vector3(0.56f, h - 0.01f, 0.38f), binMat);
                    foreach (float dx in new[] { -0.2f, 0.2f })
                        Vb("Bin latch", new Vector3(bx + dx, y + h - 0.03f, bz - 0.192f), new Vector3(0.06f, 0.04f, 0.01f), latch);
                    y += h;
                }
            }
            if (reels)
            {
                // wire reels on a rod by the back doors, passenger side
                float rz = zc + (wid / 2f - 0.28f), ry = VanFloorY + 0.42f;
                foreach (float x in new[] { VanRear - 0.1f, VanRear - 0.8f })
                    Vb("Reel stand", new Vector3(x, VanFloorY + 0.25f, rz), new Vector3(0.04f, 0.5f, 0.3f), steel);
                VCyl("Reel rod", new Vector3(VanRear - 0.45f, ry, rz), 0.025f, 0.72f, steel, new Vector3(0, 0, 90));
                var wireColors = new[] { new Color(0.06f, 0.06f, 0.06f), new Color(0.92f, 0.92f, 0.9f), new Color(0.1f, 0.5f, 0.18f), new Color(0.75f, 0.08f, 0.06f) };
                for (int i = 0; i < 4; i++)
                {
                    float x = VanRear - 0.2f - i * 0.15f;
                    VCyl("Reel flange", new Vector3(x, ry, rz), 0.32f, 0.012f, VanMat("reel wood", new Color(0.6f, 0.46f, 0.3f), 0f, 0.2f), new Vector3(0, 0, 90));
                    VCyl("Wire on reel", new Vector3(x - 0.065f, ry, rz), 0.24f, 0.11f, VanMat("thhn " + i, wireColors[i], 0f, 0.55f), new Vector3(0, 0, 90));
                }
            }
            if (t.Has("ladderrack"))
            {
                // a rack on the roof with a fiberglass extension ladder (nonconductive, for electrical work)
                var rack = VanMat("rack", new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.4f);
                var fiberglass = VanMat("ladder fiberglass", new Color(0.95f, 0.78f, 0.12f), 0f, 0.55f);
                var alum = VanMat("ladder rungs", new Color(0.75f, 0.76f, 0.78f), 0.8f, 0.5f);
                foreach (float x in new[] { VanRear - 0.35f, cargoMid, VanCargoFront + 0.2f })
                {
                    Vb("Rack bar", new Vector3(x, roofY + 0.09f, zc), new Vector3(0.05f, 0.04f, wid + 0.06f), rack);
                    foreach (float s in new[] { -1f, 1f })
                        Vb("Rack foot", new Vector3(x, roofY + 0.04f, zc + s * (wid / 2f - 0.05f)), new Vector3(0.05f, 0.08f, 0.05f), rack);
                }
                float lx = VanRear - 1.5f, len = 3.6f, ly = roofY + 0.14f, lz = zc - 0.35f;
                foreach (float s in new[] { -1f, 1f })
                    Vb("Ladder rail", new Vector3(lx, ly, lz + s * 0.21f), new Vector3(len, 0.08f, 0.03f), fiberglass);
                for (float x = lx - len / 2f + 0.15f; x < lx + len / 2f; x += 0.3f)
                    VCyl("Ladder rung", new Vector3(x, ly, lz), 0.03f, 0.42f, alum, new Vector3(90, 0, 0));
            }
            if (t.Has("conduittube"))
            {
                var pvc = VanMat("conduit tube", new Color(0.58f, 0.59f, 0.6f), 0f, 0.45f);
                float cy = roofY + 0.2f, cz = zc + 0.55f;
                VCyl("Conduit tube", new Vector3(VanRear - 1.6f, cy, cz), 0.16f, 3.4f, pvc, new Vector3(0, 0, 90));
                foreach (float x in new[] { VanRear + 0.1f, VanRear - 3.3f })
                    VCyl("Tube cap", new Vector3(x, cy, cz), 0.18f, 0.06f, black, new Vector3(0, 0, 90));
            }

            // the whole van is one click target
            var col = vanRoot.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3((VanFront + VanRear) / 2f, (FloorY + roofY) / 2f, zc);
            col.size = new Vector3(VanRear - VanFront, roofY - FloorY, wid);
            MakeClickable(vanRoot.gameObject, "truck", "Your service van: click it (or press T nearby) for what's on the truck, the supply house and upgrades");
        }

        /// <summary>One item of stock in its spot on a shelf (or the floor): boxes of cable, a coil of MC, breakers in their
        /// boxes, bags of connectors, a box of wire nuts.</summary>
        void BuildStockItem(StockDef d, int units, Vector3 at, float room)
        {
            var cardboard = VanMat("cardboard", new Color(0.66f, 0.52f, 0.34f), 0f, 0.15f);
            switch (d.Kind)
            {
                case StockKind.Cable:
                {
                    var def = Catalog.Cable(d.Id);
                    int packs = Mathf.Clamp(Mathf.CeilToInt(units / (float)d.PackQty), 1, 2);
                    if (def.Kind == CableKind.MC)
                    {
                        var armor = VanMat("mc armor", new Color(0.7f, 0.72f, 0.74f), 0.75f, 0.45f, PanelArt.Noise, 4f);
                        for (int i = 0; i < packs; i++)
                            VCyl("MC coil", at + new Vector3(0, 0.06f + i * 0.13f, 0), 0.3f, 0.12f, armor);
                    }
                    else
                    {
                        var band = VanMat("jacket " + def.JacketColor, JacketColor(def), 0f, 0.4f);
                        float h = units < d.PackQty / 2 ? 0.1f : 0.17f;   // a 50 ft coil is a smaller box
                        for (int i = 0; i < packs && (i + 1) * h <= room; i++)
                        {
                            Vb("Cable box", at + new Vector3(0, h / 2f + i * h, 0), new Vector3(0.3f, h - 0.005f, 0.3f), cardboard);
                            Vb("Cable box band", at + new Vector3(0, h / 2f + i * h, 0), new Vector3(0.302f, h * 0.35f, 0.302f), band);
                        }
                    }
                    break;
                }
                case StockKind.Breaker:
                {
                    var box = VanMat("breaker box", new Color(0.86f, 0.86f, 0.83f), 0f, 0.3f);
                    var stripe = VanMat("breaker stripe", new Color(0.12f, 0.2f, 0.4f), 0f, 0.4f);
                    int show = Mathf.Min(units, 4);
                    for (int i = 0; i < show; i++)
                    {
                        var p = at + new Vector3(0.11f - i * 0.075f, 0.05f, 0);
                        Vb("Breaker box", p, new Vector3(0.065f, 0.1f, 0.09f), box);
                        Vb("Breaker box stripe", p + new Vector3(0, 0.02f, 0), new Vector3(0.067f, 0.02f, 0.092f), stripe);
                    }
                    break;
                }
                case StockKind.WireNut:
                    Vb("Wire nut box", at + new Vector3(0, 0.04f, 0), new Vector3(0.2f, 0.08f, 0.14f), VanMat("wire nut box", new Color(0.85f, 0.75f, 0.2f), 0f, 0.4f));
                    break;
                default:
                    Vb("Connector bag", at + new Vector3(0, 0.03f, 0), new Vector3(0.18f, 0.06f, 0.2f), VanMat("parts bag", new Color(0.82f, 0.86f, 0.9f), 0f, 0.9f));
                    break;
            }
        }

        // ================= the yard =================

        const float SidingTile = 0.8f;   // the siding texture has 8 laps of 4 in (10 cm) per tile
        Color SidingColor => housePlan == null || !housePlan.Generated ? new Color(0.79f, 0.78f, 0.72f)
            : new Color((float)housePlan.SidingR, (float)housePlan.SidingG, (float)housePlan.SidingB);

        GameObject Yd(string name, Vector3 pos, Vector3 size, Material mat, bool shadows = false)
        {
            var go = Box(name, pos, size, mat, yard);
            NoCollider(go);
            // the roofs and walls must not shade the garage, which the low "shop light" lights from outside
            if (!shadows) go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        GameObject YdShape(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(yard, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            NoCollider(go);
            return go;
        }

        Material SidingMat(float len, float h, float y0)
        {
            var m = PanelArt.Mat(SidingColor, 0f, 0.35f);
            houseMats["siding " + houseMats.Count] = m;   // v1.7.2 fix: freed with the house (was leaked every job)
            m.mainTexture = Siding;
            m.mainTextureScale = new Vector2(Mathf.Max(0.05f, len / SidingTile), Mathf.Max(0.05f, h / SidingTile));
            m.mainTextureOffset = new Vector2(0f, (y0 - FloorY) / SidingTile);
            return m;
        }

        Material TiledMat(Color c, Texture2D tex, float u, float v, float smooth = 0.2f)
        {
            var m = PanelArt.Mat(c, 0f, smooth);
            houseMats["tiled " + houseMats.Count] = m;    // v1.7.2 fix: freed with the house
            m.mainTexture = tex;
            m.mainTextureScale = new Vector2(Mathf.Max(0.05f, u), Mathf.Max(0.05f, v));
            Surfaces.BumpFromAlbedo(m, 0.8f);   // siding laps, shingle courses and fence boards catch the light
            return m;
        }

        /// <summary>Lap siding on an outside wall: the box from (x0, z0) to (x1, z1), y0 to y1 above the floor.</summary>
        GameObject SidingBox(string name, float x0, float z0, float x1, float z1, float y0, float y1) =>
            Yd(name, new Vector3((x0 + x1) / 2f, FloorY + (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0),
               SidingMat(Mathf.Max(x1 - x0, z1 - z0), y1 - y0, FloorY + y0));

        /// <summary>A roof slab from the eave line up to the ridge line. lo and hi are the middles of the eave and the ridge;
        /// width runs along the ridge. s0 and s1 are distances up the slope from the eave (s0 below 0 is the overhang).</summary>
        GameObject RoofSlab(string name, Vector3 lo, Vector3 hi, float width, float s0, float s1, float lift, float thick, Material mat)
        {
            var dir = (hi - lo).normalized;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var up = rot * Vector3.up;
            var a = lo + dir * s0;
            var b = lo + dir * s1;
            var go = Yd(name, (a + b) / 2f + up * (lift + thick / 2f), new Vector3(width, thick, s1 - s0), mat);
            go.transform.localRotation = rot;
            return go;
        }

        /// <summary>A flat triangle seen from both sides, with siding texture laid out in meters (gable ends).</summary>
        GameObject Tri(string name, Vector3 a, Vector3 b, Vector3 c, Material mat, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : yard, false);
            var along = b - a;
            along.y = 0f;
            along.Normalize();
            Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p - a, along) / SidingTile, (p.y - FloorY) / SidingTile);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { a, b, c, a, b, c };
            mesh.uv = new[] { Uv(a), Uv(b), Uv(c), Uv(a), Uv(b), Uv(c) };
            mesh.triangles = new[] { 0, 1, 2, 5, 4, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Built once, with the house: the driveway and yard on the garage door side, siding and roofs.</summary>
        void BuildYard()
        {
            yard = new GameObject("Yard").transform;
            yard.SetParent(house, false);
            // a little haze far out, so the lawn fades into the sky instead of ending at an edge (rooms are too small to notice it)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HorizonColor;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 40f;
            var trim = VanMat("trim", new Color(0.95f, 0.95f, 0.93f), 0f, 0.5f);
            var concrete = VanMat("driveway", new Color(0.66f, 0.65f, 0.62f), 0f, 0.2f, PanelArt.Noise, 6f);
            var joint = VanMat("joint", new Color(0.3f, 0.3f, 0.3f), 0f, 0.2f);
            var leaf = VanMat("hedge", new Color(0.17f, 0.32f, 0.13f), 0f, 0.15f, Carpet, 3f);
            var post = VanMat("fence post", new Color(0.5f, 0.38f, 0.25f), 0f, 0.2f, PanelArt.Noise, 2f);
            var bark = VanMat("bark", new Color(0.36f, 0.27f, 0.2f), 0f, 0.15f, PanelArt.Noise, 2f);
            bool gen = housePlan != null && housePlan.Generated;
            var shutter = VanMat("shutter", gen ? new Color((float)housePlan.DoorR, (float)housePlan.DoorG, (float)housePlan.DoorB) : new Color(0.2f, 0.27f, 0.33f), 0f, 0.35f);
            float sh = gen ? (float)housePlan.ShingleShade : 0.34f;
            var shingleColor = new Color(sh, sh, sh * 1.06f);
            var g = solids[Level.Main];

            // ---- ground: lawn all around (not under the house: the crawl space is there), the driveway in front of the garage door ----
            float lawnY = FloorY - 0.06f;   // lawn top 4 cm below the floors, the driveway 2 cm
            void Lawn(float x0, float z0, float x1, float z1) =>
                Yd("Lawn", new Vector3((x0 + x1) / 2f, lawnY, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.04f, z1 - z0),
                   TiledMat(new Color(0.95f, 0.95f, 0.95f), DetailTextures.Grass(), (x1 - x0) / DetailTextures.GrassMeters, (z1 - z0) / DetailTextures.GrassMeters, 0.08f));
            Lawn(-40f, -40f, HX0, 40f);
            Lawn(HX1, -40f, 40f, 40f);
            Lawn(HX0, -40f, HX1, HZ0);
            Lawn(HX0, 0.3f, HX1, 40f);
            Lawn(3.3f, HZ1, HX1, 0.3f);
            Yd("Driveway", new Vector3(-7.5f, FloorY - 0.07f, -1.5f), new Vector3(9f, 0.1f, 5f), concrete);
            Yd("Control joint", new Vector3(-7.5f, FloorY - 0.019f, -1.5f), new Vector3(0.01f, 0.002f, 5f), joint);
            Yd("Control joint", new Vector3(-7.5f, FloorY - 0.019f, -1.5f), new Vector3(9f, 0.002f, 0.01f), joint);

            // ---- a privacy fence around the side yard, with a gate by the garage ----
            const float fenceH = 1.8f;
            void Fence(float x0, float z0, float x1, float z1)
            {
                bool alongX = x1 - x0 > z1 - z0;
                float len = alongX ? x1 - x0 : z1 - z0;
                Yd("Fence", new Vector3((x0 + x1) / 2f, FloorY + fenceH / 2f, (z0 + z1) / 2f), alongX ? new Vector3(len, fenceH, 0.03f) : new Vector3(0.03f, fenceH, len),
                   TiledMat(new Color(0.62f, 0.48f, 0.32f), Planks, len / 1.2f, fenceH / 1.2f), true);
                int posts = Mathf.Max(1, Mathf.CeilToInt(len / 2.4f));
                for (int i = 0; i <= posts; i++)
                {
                    float a = i * len / posts;
                    Yd("Fence post", alongX ? new Vector3(x0 + a, FloorY + 0.95f, z0) : new Vector3(x0, FloorY + 0.95f, z0 + a), new Vector3(0.09f, 1.9f, 0.09f), post, true);
                }
                Yd("Fence cap", new Vector3((x0 + x1) / 2f, FloorY + fenceH + 0.015f, (z0 + z1) / 2f), alongX ? new Vector3(len, 0.03f, 0.1f) : new Vector3(0.1f, 0.03f, len), post, true);
            }
            Fence(-13.15f, 2.75f, -3.15f, 2.75f);   // back
            Fence(-13.15f, -6f, -13.15f, 2.75f);    // far side
            Fence(-3.15f, 0.3f, -3.15f, 2.75f);     // between the garage and the back fence
            Yd("Gate", new Vector3(-3.185f, FloorY + 0.95f, 1.55f), new Vector3(0.02f, 1.7f, 1.0f), post, true);
            Yd("Gate latch", new Vector3(-3.2f, FloorY + 1.1f, 1.1f), new Vector3(0.02f, 0.06f, 0.12f), VanMat("van black", new Color(0.07f, 0.07f, 0.08f), 0f, 0.35f));
            g.Add(Rect.MinMaxRect(-13.3f, 2.6f, -3.0f, 2.9f));
            g.Add(Rect.MinMaxRect(-13.3f, -6f, -13.0f, 2.9f));
            g.Add(Rect.MinMaxRect(-3.3f, 0.3f, -3.0f, 2.9f));

            // ---- a hedge along the side of the house, shrubs under the bedroom window, a maple in the corner ----
            // v1.6: real leaves (Foliage.cs): a clipped boxwood hedge in three overlapping sections, so its top isn't ruler-straight
            for (int i = 0; i < 3; i++)
                Foliage.Plant(yard, "Hedge", new Vector3(-12f + i * 2f, FloorY + 0.66f + (i == 1 ? 0.04f : 0f), -4.5f), new Vector3(2.25f, 1.32f, 0.9f), LeafKind.Boxwood, 900 + i + (housePlan?.Seed ?? 0), round: false);
            g.Add(Rect.MinMaxRect(-13f, -6f, HX0, HZ1));
            foreach (float x in new[] { -6.4f, -3.85f })
            {
                Foliage.Plant(yard, "Shrub", new Vector3(x, FloorY + 0.34f, -3.68f), new Vector3(0.8f, 0.72f, 0.64f), LeafKind.Boxwood, (int)(x * 100) + (housePlan?.Seed ?? 0));
                g.Add(Rect.MinMaxRect(x - 0.33f, HZ1, x + 0.33f, -3.4f));
            }
            // v1.15: a real scanned tree (ModelLib.cs; its thousands of leaves baked down to cards), 4 m tall so it stays
            // under the service drop. The scan's trunk stands off-center under its crown, so the model is placed for the
            // trunk to come up at -11.4, 1.4 with the crown leaning out over the far fence; the cylinder trunk and leaf-card crowns only when the model is missing
            int yardLayer = yard.gameObject.layer;
            if (ModelLib.Spawn(yard, yardLayer, "island_tree_02", new Vector3(-12.46f, FloorY - 0.06f, 1.27f), -90f, new Vector3(0f, 4.0f, 0f)) == null)
            {
                YdShape(PrimitiveType.Cylinder, "Tree trunk", new Vector3(-11.4f, FloorY + 1.3f, 1.4f), new Vector3(0.3f, 1.3f, 0.3f), bark);
                foreach (var (o, sz) in new[] { (new Vector3(0f, 3.3f, 0f), 2.6f), (new Vector3(0.6f, 2.8f, -0.4f), 1.8f), (new Vector3(-0.5f, 3.0f, 0.5f), 1.9f), (new Vector3(0.1f, 4.1f, 0.1f), 1.7f) })
                    Foliage.Plant(yard, "Tree crown", new Vector3(-11.4f, FloorY, 1.4f) + o, new Vector3(sz, sz * 0.85f, sz), LeafKind.Broadleaf, (int)(sz * 1000) + (housePlan?.Seed ?? 0));
            }
            // v1.15: a scanned folding patio table and two chairs on the grass by the back fence, and a planter box of boxwood
            if (ModelLib.Spawn(yard, yardLayer, "outdoor_table_chair_set_01", new Vector3(-6.5f, FloorY - 0.04f, 1.95f), 90f) != null)
                g.Add(Rect.MinMaxRect(-7.36f, 1.58f, -5.64f, 2.32f));
            if (ModelLib.Spawn(yard, yardLayer, "planter_box_01", new Vector3(-8.9f, FloorY - 0.04f, 2.42f), 0f) != null)
            {
                Foliage.Plant(yard, "Planter shrub", new Vector3(-8.9f, FloorY + 0.52f, 2.42f), new Vector3(0.86f, 0.42f, 0.38f), LeafKind.Boxwood, 77 + (housePlan?.Seed ?? 0), round: false);
                g.Add(Rect.MinMaxRect(-9.36f, 2.2f, -8.44f, 2.64f));
            }
            g.Add(Rect.MinMaxRect(-11.6f, 1.2f, -11.2f, 1.6f));
            g.Add(VanRect);   // the van never moves, so its footprint is part of the yard

            // ---- siding: the garage's door side and back, the house wall along the driveway, the house's end wall ----
            const float t = 0.03f;
            float garageTop = CeilingY - FloorY + 0.14f, houseTop = HouseCeilY - FloorY + 0.2f;
            float d0 = DoorZ - DoorW / 2f, d1 = DoorZ + DoorW / 2f;
            SidingBox("Garage siding", -3.3f - t, FrontZ, -3.3f, d0, 0f, garageTop);
            SidingBox("Garage siding", -3.3f - t, d1, -3.3f, 0.3f + t, 0f, garageTop);
            SidingBox("Garage siding", -3.3f - t, d0, -3.3f, d1, DoorH, garageTop);
            garageBackSiding = SidingBox("Garage siding", -3.3f, 0.3f, 3.3f, 0.3f + t, 0f, garageTop);   // comes off for the bonus room addition
            float tx = -3.3f - t - 0.01f;
            foreach (float z in new[] { d0 - 0.05f, d1 + 0.05f })
                Yd("Door trim", new Vector3(tx, FloorY + DoorH / 2f, z), new Vector3(0.02f, DoorH, 0.1f), trim);
            Yd("Door trim", new Vector3(tx, FloorY + DoorH + 0.05f, DoorZ), new Vector3(0.02f, 0.1f, DoorW + 0.2f), trim);
            Yd("Corner board", new Vector3(tx, FloorY + garageTop / 2f, 0.3f + t - 0.05f), new Vector3(0.02f, garageTop, 0.1f), trim);
            // a porch light beside the garage door
            var lantern = VanMat("lantern glass", new Color(1f, 0.92f, 0.7f), 0f, 0.8f);
            PanelArt.SetEmission(lantern, new Color(1f, 0.85f, 0.55f) * 0.8f);
            Yd("Wall light", new Vector3(tx - 0.04f, FloorY + 2.0f, d0 - 0.35f), new Vector3(0.08f, 0.26f, 0.14f), VanMat("van black", new Color(0.07f, 0.07f, 0.08f), 0f, 0.35f));
            Yd("Wall light glass", new Vector3(tx - 0.085f, FloorY + 2.0f, d0 - 0.35f), new Vector3(0.01f, 0.18f, 0.1f), lantern);

            // the house wall along the driveway, with that room's windows cut into the siding
            const float winY0 = 0.9f, winY1 = 2.05f;
            float wz0 = HZ1, wz1 = HZ1 + t;
            var drivewayWindows = openings.Where(o => o.ZWall && Mathf.Abs(o.Line - HZ1) < 0.01f && o.Kind == OKind.Window && o.Center + o.Width / 2f < -3.3f - t)
                                          .OrderBy(o => o.Center).ToList();
            float sx = HX0 - t;
            // v1.6: clear glass that reflects the sky, with the room behind it: a dim interior and curtains drawn to the sides
            Material darkGlass;
            if (!vanMats.TryGetValue("window glass clear", out darkGlass) || darkGlass == null)
                vanMats["window glass clear"] = darkGlass = PanelArt.Glass(new Color(0.55f, 0.62f, 0.66f), 0.14f);
            var interior = VanMat("window interior", new Color(0.16f, 0.15f, 0.14f), 0f, 0.1f, PanelArt.Noise, 1f);
            var curtain = VanMat("window curtain", new Color(0.86f, 0.83f, 0.76f), 0f, 0.15f, Surfaces.Albedo(Surface.Felt), 2f);
            foreach (var w in drivewayWindows)
            {
                float winX0 = w.Center - w.Width / 2f, winX1 = w.Center + w.Width / 2f;
                SidingBox("House siding", sx, wz0, winX0, wz1, 0f, houseTop);
                SidingBox("House siding", winX0, wz0, winX1, wz1, 0f, winY0);
                SidingBox("House siding", winX0, wz0, winX1, wz1, winY1, houseTop);
                sx = winX1;
                foreach (float x in new[] { winX0 - 0.04f, winX1 + 0.04f })
                    Yd("Window trim", new Vector3(x, FloorY + (winY0 + winY1) / 2f, wz1 + 0.01f), new Vector3(0.08f, winY1 - winY0 + 0.16f, 0.02f), trim);
                Yd("Window trim", new Vector3((winX0 + winX1) / 2f, FloorY + winY1 + 0.04f, wz1 + 0.01f), new Vector3(winX1 - winX0 + 0.16f, 0.08f, 0.02f), trim);
                Yd("Window sill", new Vector3((winX0 + winX1) / 2f, FloorY + winY0 - 0.03f, wz1 + 0.03f), new Vector3(winX1 - winX0 + 0.2f, 0.04f, 0.07f), trim);
                // from outside the glass reads dark, with a white grille (the room's own pane shows daylight from inside)
                float wcx = (winX0 + winX1) / 2f, wcy = FloorY + (winY0 + winY1) / 2f, ww = winX1 - winX0, wh = winY1 - winY0;
                Yd("Window interior", new Vector3(wcx, wcy, HZ1 + 0.004f), new Vector3(ww, wh, 0.004f), interior);
                foreach (float e in new[] { -1f, 1f })
                {
                    // gathered curtain panels: a few slim folds each, lighter where the light hits a fold
                    for (int f = 0; f < 4; f++)
                        Yd("Curtain", new Vector3(wcx + e * (ww / 2f - 0.035f - f * 0.055f), wcy, HZ1 + 0.009f + (f % 2) * 0.003f), new Vector3(0.06f, wh, 0.004f), curtain);
                }
                Yd("Window glass", new Vector3(wcx, wcy, HZ1 + 0.022f), new Vector3(ww, wh, 0.004f), darkGlass);
                Yd("Window rail", new Vector3((winX0 + winX1) / 2f, FloorY + (winY0 + winY1) / 2f, HZ1 + 0.026f), new Vector3(winX1 - winX0, 0.035f, 0.006f), trim);
                Yd("Window stile", new Vector3((winX0 + winX1) / 2f, FloorY + (winY0 + winY1) / 2f, HZ1 + 0.026f), new Vector3(0.03f, winY1 - winY0, 0.006f), trim);
                foreach (float x in new[] { winX0 - 0.32f, winX1 + 0.32f })
                    Yd("Shutter", new Vector3(x, FloorY + (winY0 + winY1) / 2f, wz1 + 0.016f), new Vector3(0.4f, winY1 - winY0, 0.03f), shutter);
            }
            SidingBox("House siding", sx, wz0, -3.3f - t, wz1, 0f, houseTop);
            Yd("Corner board", new Vector3(HX0 - t - 0.01f, FloorY + houseTop / 2f, wz1 - 0.05f), new Vector3(0.02f, houseTop, 0.1f), trim);
            // the house's end wall and its gable, seen over the hedge
            SidingBox("House siding", HX0 - t, HZ0 - t, HX0, HZ1 + t, 0f, houseTop);
            float eaveY = HouseCeilY + 0.2f, peakY = HouseCeilY + 0.15f + RoofRise + 0.1f;
            var sidingTri = SidingMat(SidingTile, SidingTile, FloorY);
            Tri("Gable siding", new Vector3(HX0 - t, eaveY, HZ1 + t), new Vector3(HX0 - t, eaveY, HZ0 - t), new Vector3(HX0 - t, peakY, RidgeZ), sidingTri);

            // ---- roofs: shingles over the house's two slopes (sitting on the attic's sheathing) and a gable roof on the garage ----
            float ridgeY = HouseCeilY + 0.15f + RoofRise, slope = new Vector2(HZ1 - RidgeZ, RoofRise).magnitude;
            void HouseSlope(float x0, float x1, float eaveZ, float s0)
            {
                float xm = (x0 + x1) / 2f;
                RoofSlab("Shingles", new Vector3(xm, HouseCeilY + 0.15f, eaveZ), new Vector3(xm, ridgeY, RidgeZ), x1 - x0, s0, slope, 0.192f, 0.03f,
                         TiledMat(shingleColor, Shingles, (x1 - x0) / 0.84f, (slope - s0) / 0.84f, 0.25f));
            }
            HouseSlope(HX0 - 0.3f, -3.3f, HZ1, -0.35f);
            HouseSlope(-3.3f, 3.3f, HZ1, 0.3f);           // no overhang into the garage
            HouseSlope(3.3f, HX1 + 0.3f, HZ1, -0.35f);
            HouseSlope(HX0 - 0.3f, HX1 + 0.3f, HZ0, -0.35f);
            var ridgeMat = VanMat("ridge cap", shingleColor * 0.85f, 0f, 0.25f);
            Yd("Ridge cap", new Vector3((HX0 + HX1) / 2f, ridgeY + 0.23f, RidgeZ), new Vector3(HX1 - HX0 + 0.6f, 0.06f, 0.34f), ridgeMat);
            var fascia = VanMat("fascia", new Color(0.95f, 0.95f, 0.93f), 0f, 0.45f);
            Yd("Fascia", new Vector3((HX0 - 0.3f - 3.3f) / 2f, HouseCeilY + 0.05f, HZ1 + 0.3f), new Vector3(-3.3f - HX0 + 0.3f, 0.16f, 0.03f), fascia);

            float gEave = CeilingY + 0.12f, gRidge = CeilingY + 1.32f;
            // the garage roof overhangs its back wall; with the bonus room addition built against that wall (rough-in jobs)
            // it stops at the wall instead (RoughWork.cs switches between the two)
            garageRoofNormal = GarageRoof(0.6f, gEave, gRidge, shingleColor, ridgeMat, fascia);
            garageRoofShort = GarageRoof(0.1f, gEave, gRidge, shingleColor, ridgeMat, fascia);
            foreach (var go in garageRoofShort) go.SetActive(false);
            float gy = FloorY + garageTop;
            foreach (float z in new[] { 0.3f + t, FrontZ })
            {
                var gable = Tri("Garage gable", new Vector3(-3.3f, gy, z), new Vector3(3.3f, gy, z), new Vector3(0f, gRidge - 0.02f, z), sidingTri);
                if (z > 0f) garageBackGable = gable;
            }

            // v1.6: a reflection probe for the whole yard, so window glass, the van's paint and chrome reflect the sky,
            // the house and the trees instead of a flat color
            var pgo = new GameObject("Yard reflections");
            pgo.transform.SetParent(yard, false);
            pgo.transform.position = new Vector3(-8f, FloorY + 1.6f, -1.5f);
            var probe = pgo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(26f, 10f, 22f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.hdr = true;
            probe.nearClipPlane = 0.1f;
            probe.farClipPlane = 60f;
            probe.importance = 0;   // the garage's and the bonus room's own probes win inside them
            probe.clearFlags = skyMat != null ? UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox : UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = SkyColor;
            probe.RenderProbe();
        }

        List<GameObject> GarageRoof(float gz1, float gEave, float gRidge, Color shingleColor, Material ridgeMat, Material fascia)
        {
            var parts = new List<GameObject>();
            float gz0 = FrontZ - 0.05f, gzm = (gz0 + gz1) / 2f;
            float gSlope = new Vector2(3.35f, gRidge - gEave).magnitude;
            foreach (float side in new[] { -1f, 1f })
                parts.Add(RoofSlab("Garage shingles", new Vector3(side * 3.35f, gEave, gzm), new Vector3(0f, gRidge, gzm), gz1 - gz0, -0.3f, gSlope, 0f, 0.03f,
                         TiledMat(shingleColor, Shingles, (gz1 - gz0) / 0.84f, (gSlope + 0.3f) / 0.84f, 0.25f)));
            parts.Add(Yd("Ridge cap", new Vector3(0f, gRidge + 0.045f, gzm), new Vector3(0.3f, 0.05f, gz1 - gz0), ridgeMat));
            parts.Add(Yd("Fascia", new Vector3(-3.62f, gEave - 0.12f, gzm), new Vector3(0.03f, 0.16f, gz1 - gz0), fascia));
            return parts;
        }

        // ---- procedural textures: lap siding and asphalt shingles (grayscale, tinted by the material) ----

        static Texture2D siding, shingles;

        static Texture2D Siding => siding ??= DetailTextures.Siding();   // v1.6: higher-res detail (DetailTextures.cs)

        static Texture2D Shingles => shingles ??= DetailTextures.Shingles();   // v1.6: higher-res detail (DetailTextures.cs)
    }
}

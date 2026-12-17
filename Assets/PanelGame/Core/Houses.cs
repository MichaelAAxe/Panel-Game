// The houses you get sent to. Each plan lists its rooms; the panel's existing circuits are built from them, so the
// receptacles you test in a room are fed by a real breaker in the panel. The 3D layouts live in the Runtime folder.
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public enum RoomUse { Bedroom, Kitchen, Dining, Living, Family, Bath, Laundry, Utility, Hall, Office, Garage, Basement }

    public sealed class PlanRoom
    {
        public string Name;
        public RoomUse Use;
        public int Floor;   // 0 main floor, 1 second, 2 third, -1 basement
        /// <summary>Its devices are decorator style (rectangular faces, Decora-type plates).</summary>
        public bool Decora;
    }

    public sealed class HousePlan
    {
        public string Id;
        public string Name;       // what the work order calls it, e.g. "a 1970s ranch with a crawl space"
        public int Stories = 1;
        public bool Attic = true, Crawl, Basement, BasementFinished;
        public readonly List<PlanRoom> Rooms = new List<PlanRoom>();

        public PlanRoom Add(string name, RoomUse use, int floor = 0)
        {
            var r = new PlanRoom { Name = name, Use = use, Floor = floor };
            Rooms.Add(r);
            return r;
        }

        public IEnumerable<PlanRoom> OfUse(RoomUse u) => Rooms.Where(r => r.Use == u);
    }

    public static class Houses
    {
        /// <summary>The single-story ranch attached to the garage: 11 rooms, an attic and a crawl space.
        /// Names match the rooms built in Runtime/House.cs.</summary>
        public static HousePlan Rancher()
        {
            var h = new HousePlan { Id = "rancher", Name = "a 1970s ranch with a crawl space", Stories = 1, Attic = true, Crawl = true };
            h.Add("Kid's bedroom", RoomUse.Bedroom);
            h.Add("Utility room", RoomUse.Utility);
            h.Add("Laundry room", RoomUse.Laundry).Decora = true;
            h.Add("Kitchen", RoomUse.Kitchen).Decora = true;
            h.Add("Dining room", RoomUse.Dining).Decora = true;
            h.Add("Hallway", RoomUse.Hall);
            h.Add("Main bedroom", RoomUse.Bedroom).Decora = true;
            h.Add("Main bathroom", RoomUse.Bath).Decora = true;
            h.Add("Hall bathroom", RoomUse.Bath);
            h.Add("Office", RoomUse.Office);
            h.Add("Living room", RoomUse.Living).Decora = true;
            h.Add("Garage", RoomUse.Garage);
            return h;
        }

        public static readonly string[] Ids = { "rancher" };

        public static HousePlan Get(string id) => id switch
        {
            _ => Rancher(),
        };
    }
}

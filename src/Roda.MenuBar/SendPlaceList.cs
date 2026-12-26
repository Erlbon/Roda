// Roda addition (25 Dec 2026, card 4258A). Licensed under the Apache License 2.0, like the rest of this tree.
// The devices the drop slot can send files to: the phone of the Phone room, and the person's own machines on Tailscale.
// Desktop build only.
#if !RODAPE
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Roda.ActionCentre;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal static class SendPlaceList
    {
        public static async Task<IReadOnlyList<SendPlace>> ReadAsync()
        {
            var places = new List<SendPlace>();
            if (ThePhone() is SendPlace phone) places.Add(phone);
            if (Tailscale.ExePath() == null) return places;
            List<TailscalePeer> peers = await Task.Run(Tailscale.Read);
            if (peers == null) places.Add(new SendPlace { Name = "Tailscale", State = L("not running or not signed in") });
            else places.AddRange(peers.Where(p => p.Mine && p.Addresses.Count > 0).Select(OnTailscale));
            return places;
        }

        /// <summary>The Phone room's phone as it was at the room's last look; null when there is none.</summary>
        private static SendPlace ThePhone()
        {
            PhoneRoomService room = PhoneRoomService.Instance;
            Phone here = room?.PhoneHere;
            if (here != null && Adb.Find() is Adb adb)
                return new SendPlace
                {
                    Name = here.DisplayName,
                    Address = here.Serial,
                    State = L("connected"),
                    Where = L("in Downloads"),
                    TakesFolders = true,
                    Send = (path, cancel) => adb.SendToDownloadsAsync(here.Serial, path, cancel),
                };
            return room?.Stage switch
            {
                PhoneRoomStage.Away => new SendPlace { Name = room.PhoneName, State = L("asleep, off or away") },
                PhoneRoomStage.Unauthorized => new SendPlace { Name = room.PhoneName, State = L("waits for your yes on the phone") },
                _ => null,
            };
        }

        private static SendPlace OnTailscale(TailscalePeer peer) => new SendPlace
        {
            Name = peer.ListName,
            Address = peer.Addresses[0],
            State = !peer.Online ? L("asleep or switched off") : peer.TakesFiles ? L("on Tailscale") : L("takes no files now"),
            Where = L("where Tailscale puts what it receives"),
            Send = peer.Online && peer.TakesFiles ? (path, cancel) => Tailscale.SendFileAsync(peer, path, cancel) : null,
        };
    }
}
#endif

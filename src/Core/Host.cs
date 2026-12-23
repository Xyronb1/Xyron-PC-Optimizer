using System;
using System.Collections.Generic;
using System.IO;

namespace Xyron.Core
{
    /// <summary>Puts the system layer together: live, or read-only with every write kept in memory (dry-run).</summary>
    public sealed class Host
    {
        public Sys Sys;
        public Engine Engine;
        public string Sid;            // user whose settings are shown
        public string OtherUserSid;   // set only when the app was elevated with a different account
        public string Profile;
        public string BackupPath;     // null in dry-run
        public readonly List<string> Journal = new List<string>();
        public event Action<string> JournalAdded = delegate { };

        public void Note(string line)
        {
            lock (Journal) Journal.Add(line);
            JournalAdded(line);
        }

        /// <param name="fakeBuild">Pretend to run on this Windows build; only allowed in dry-run.</param>
        public static Host Create(bool dryRun, int fakeBuild)
        {
#if PREVIEW
            dryRun = true;
#endif
            var h = new Host { Sid = DesktopUser.Sid() };
            h.OtherUserSid = h.Sid == DesktopUser.ProcessSid ? null : h.Sid;
            var reader = new RealRegistryReader(h.OtherUserSid);
            h.Profile = DesktopUser.Profile(reader, h.Sid);
            var os = OsInfo.Detect(reader);
            if (dryRun && fakeBuild > 0) os = new OsInfo { Build = fakeBuild, Revision = 1, EditionId = os.EditionId, Display = "dry-run" };

            var s = new Sys { Os = os, DryRun = dryRun, Journal = h.Note };
            if (dryRun)
            {
                s.Reg = new GuardedRegistry(new OverlayRegistry(reader, h.Note));
                s.Services = new GuardedServices(new OverlayServices(RealServices.Reader(reader), h.Note));
                s.Power = new OverlayPower(new RealPower(), h.Note);
                s.Memory = new OverlayMemoryAgent(new RealMemoryAgent().Get, h.Note);
            }
#if !PREVIEW
            else
            {
                s.Reg = new GuardedRegistry(new RealRegistry(h.OtherUserSid));
                s.Services = new GuardedServices(new RealServices.Live(reader));
                s.Power = new RealPower();
                s.Memory = new RealMemoryAgent();
                h.BackupPath = Path.Combine(DataFolder.Prepare(), "backup-" + h.Sid + ".json");
            }
#endif
            h.Sys = s;
            h.Engine = new Engine(s, new BackupStore(h.BackupPath));
            return h;
        }
    }
}

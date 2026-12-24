using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;

namespace HometownStoreAccess.Installer
{
    /// <summary>
    /// A game folder that needs administrator rights to install into is one the game itself cannot write to either
    /// (Steam's own library folders are open to every user). BepInEx has to write its settings and its log as the
    /// game starts, or it loads no mod. So the players get those few places, and nothing that holds a program.
    /// </summary>
    internal static class FolderRights
    {
        private static readonly SecurityIdentifier Users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);

        private static readonly SecurityIdentifier[] Everybody =
        {
            Users,
            new SecurityIdentifier(WellKnownSidType.WorldSid, null),
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
            new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
        };

        /// <summary>After an install with administrator rights; leaves alone what the players can write to already.</summary>
        public static void OpenWhatTheGameWrites(string gameDir)
        {
            foreach (string folder in ModInstaller.WrittenFolders(gameDir))
            {
                Try(() =>
                {
                    Directory.CreateDirectory(folder);
                    DirectorySecurity rights = Directory.GetAccessControl(folder);
                    if (CanWrite(rights)) return;
                    rights.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                    Directory.SetAccessControl(folder, rights);
                });
            }
            // (The log is beside the programs: only the file, made here when it is not there yet.)
            Try(() =>
            {
                string log = Path.Combine(gameDir, "BepInEx", "LogOutput.log");
                if (!File.Exists(log)) File.WriteAllText(log, string.Empty);
                FileSecurity rights = File.GetAccessControl(log);
                if (CanWrite(rights)) return;
                rights.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.Modify, AccessControlType.Allow));
                File.SetAccessControl(log, rights);
            });
        }

        /// <summary>A drive without access rights (exFAT) refuses this and does not need it: the install is still good.</summary>
        private static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (SystemException)
            {
            }
        }

        private static bool CanWrite(FileSystemSecurity security)
        {
            return security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Any(r =>
                r.AccessControlType == AccessControlType.Allow
                && (r.PropagationFlags & PropagationFlags.InheritOnly) == 0
                && (r.FileSystemRights & FileSystemRights.Modify) == FileSystemRights.Modify
                && Everybody.Contains((SecurityIdentifier)r.IdentityReference));
        }
    }
}

#nullable enable

using DTToolKit.Stores;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;

namespace DTToolKit.Services.ConfigurationServices
{
    /// <summary>Controls Windows Update related service startup and reports partial states as errors.</summary>
    internal sealed class WindowsUpdateBlockerConfigurationService : IConfigurationService
    {
        private static readonly string[] TargetServices = { "wuauserv", "dosvc", "WaaSMedicSvc", "UsoSvc", "BITS" };
        // WUB's documented default service types: Automatic=2, Manual=3.
        private static readonly (string Name, int StartType)[] EnabledServiceTypes =
        {
            ("wuauserv", 2), ("dosvc", 2), ("WaaSMedicSvc", 3), ("UsoSvc", 2), ("BITS", 2)
        };
        private readonly ConfigurationStore _store;

        public WindowsUpdateBlockerConfigurationService(
            [FromKeyedServices("WindowsUpdateBlocker")] ConfigurationStore store) => _store = store;

        public bool IsEnabled()
        {
            // The UI toggle must remain usable for partial states, including states
            // created by WUB. Windows Update's own service is the authoritative bit.
            using var controller = new ServiceController("wuauserv");
            return controller.StartType != ServiceStartMode.Disabled;
        }

        public void Enable()
        {
            foreach ((string name, int startType) in EnabledServiceTypes)
            {
                EnsureWritableServiceKey(name);
                RemoveOwnedProtectionRule(name);
                SetServiceStart(name, startType);
            }
            StartServiceIfStopped("wuauserv");
            VerifyExpectedState(expectedEnabled: true);
            _store.CurrentSetting = true;
        }

        public void Disable()
        {
            foreach (string name in TargetServices)
            {
                EnsureWritableServiceKey(name);
                StopService(name);
                RemoveOwnedProtectionRule(name);
                SetServiceStart(name, 4);
            }
            foreach (string name in TargetServices)
                SetServiceProtection(name, protect: true);

            VerifyExpectedState(expectedEnabled: false);
            _store.CurrentSetting = false;
        }

        private static void VerifyExpectedState(bool expectedEnabled)
        {
            bool actual = new WindowsUpdateBlockerConfigurationService(new ConfigurationStore()).IsEnabled();
            if (actual != expectedEnabled)
                throw new InvalidOperationException($"Windows did not apply the requested Windows Update state (expected {(expectedEnabled ? "enabled" : "disabled")}). Check service permissions and WUB protection.");
        }

        private static void StopService(string name)
        {
            using var controller = new ServiceController(name);
            controller.Refresh();
            if (controller.Status == ServiceControllerStatus.Stopped) return;
            if (controller.Status != ServiceControllerStatus.StopPending) controller.Stop();
            controller.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
        }

        private static void StartServiceIfStopped(string name)
        {
            using var controller = new ServiceController(name);
            controller.Refresh();
            if (controller.Status == ServiceControllerStatus.Running) return;
            if (controller.Status != ServiceControllerStatus.StartPending) controller.Start();
            controller.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
        }

        private static void SetServiceStart(string name, int startValue)
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{name}", writable: true)
                ?? throw new InvalidOperationException($"Cannot open the registry settings for service {name}. Run DTToolKit as administrator and check WUB service protection.");
            key.SetValue("Start", startValue, RegistryValueKind.DWord);
        }

        // WUB can deny writes to service keys even when DTToolKit is elevated.
        // Recover only the named service key so the requested toggle can be applied.
        private static void EnsureWritableServiceKey(string name)
        {
            string path = $@"SYSTEM\CurrentControlSet\Services\{name}";
            try
            {
                using var writable = Registry.LocalMachine.OpenSubKey(path, writable: true);
                if (writable is not null) return;
            }
            catch (UnauthorizedAccessException) { }

            EnablePrivilege("SeTakeOwnershipPrivilege");
            EnablePrivilege("SeRestorePrivilege");
            using (var ownerKey = Registry.LocalMachine.OpenSubKey(
                path, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.TakeOwnership))
            {
                if (ownerKey is null)
                    throw new UnauthorizedAccessException($"WUB protection blocked access to the {name} service key. Windows denied ownership recovery.");

                var owner = ownerKey.GetAccessControl(AccessControlSections.Owner);
                owner.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
                ownerKey.SetAccessControl(owner);
            }

            using var key = Registry.LocalMachine.OpenSubKey(
                path, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ChangePermissions | RegistryRights.ReadKey)
                ?? throw new UnauthorizedAccessException($"Could not reopen the {name} service key after ownership recovery.");
            var security = key.GetAccessControl();
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            // WUB's protection can use an explicit DENY for Administrators or
            // SYSTEM. A normal ALLOW rule cannot override it, so remove explicit
            // deny entries from this one service key after taking ownership.
            var rules = security.GetAccessRules(true, false, typeof(SecurityIdentifier));
            foreach (RegistryAccessRule rule in rules)
            {
                if (rule.AccessControlType == AccessControlType.Deny)
                    security.RemoveAccessRuleSpecific(rule);
            }
            security.AddAccessRule(new RegistryAccessRule(
                admins, RegistryRights.FullControl, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            key.SetAccessControl(security);
        }

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string? system, string name, out long luid);
        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokPriv1Luid state, int length, IntPtr previous, IntPtr returned);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TokPriv1Luid { public int Count; public long Luid; public int Attributes; }

        private static void EnablePrivilege(string name)
        {
            if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x0028, out IntPtr token))
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not open the process token to enable {name}.");
            try
            {
                if (!LookupPrivilegeValue(null, name, out long luid))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not find Windows privilege {name}.");
                var state = new TokPriv1Luid { Count = 1, Luid = luid, Attributes = 2 };
                if (!AdjustTokenPrivileges(token, false, ref state, 0, IntPtr.Zero, IntPtr.Zero) || Marshal.GetLastWin32Error() == 1300)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), $"Windows did not grant {name}.");
            }
            finally { CloseHandle(token); }
        }

        private static void RemoveOwnedProtectionRule(string name)
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\{name}", RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ChangePermissions | RegistryRights.ReadKey)
                ?? throw new InvalidOperationException($"Cannot open the security settings for service {name}. WUB may be protecting this service key.");

            var security = key.GetAccessControl();
            var sid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var rules = security.GetAccessRules(true, false, typeof(SecurityIdentifier));
            foreach (RegistryAccessRule rule in rules)
            {
                if (rule.AccessControlType == AccessControlType.Deny && rule.IdentityReference == sid &&
                    (rule.RegistryRights & (RegistryRights.SetValue | RegistryRights.CreateSubKey)) != 0)
                    security.RemoveAccessRuleSpecific(rule);
            }
            key.SetAccessControl(security);
        }

        private static void SetServiceProtection(string name, bool protect)
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\{name}", RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ChangePermissions | RegistryRights.ReadKey)
                ?? throw new InvalidOperationException($"Cannot protect service {name}; the registry key is inaccessible.");

            var security = key.GetAccessControl();
            var sid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var rules = security.GetAccessRules(true, false, typeof(SecurityIdentifier));
            foreach (RegistryAccessRule rule in rules)
            {
                if (rule.AccessControlType == AccessControlType.Deny && rule.IdentityReference == sid &&
                    (rule.RegistryRights & (RegistryRights.SetValue | RegistryRights.CreateSubKey)) != 0)
                    security.RemoveAccessRuleSpecific(rule);
            }

            if (protect)
            {
                security.AddAccessRule(new RegistryAccessRule(
                    sid, RegistryRights.SetValue | RegistryRights.CreateSubKey,
                    InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));
            }
            key.SetAccessControl(security);
        }
    }
}

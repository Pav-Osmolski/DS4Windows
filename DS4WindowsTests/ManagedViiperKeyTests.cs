using System.Security.AccessControl;
using System.Security.Principal;
using DS4Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DS4WindowsTests;

[TestClass]
public class ManagedViiperKeyTests
{
    private static readonly SecurityIdentifier StandardUser = new("S-1-5-21-111-222-333-1001");
    private static readonly SecurityIdentifier AlternateAdmin = new("S-1-5-21-111-222-333-1002");
    private static readonly SecurityIdentifier OtherUser = new("S-1-5-21-111-222-333-1003");

    [TestMethod]
    public void SetupAuthorizesOnlyTheInteractiveAccountUsingSeparateAdministratorCredentials()
    {
        Assert.IsTrue(ManagedViiperKey.CanProvision(AlternateAdmin, StandardUser, StandardUser));
        Assert.IsFalse(ManagedViiperKey.CanProvision(StandardUser, StandardUser, StandardUser));
        Assert.IsFalse(ManagedViiperKey.CanProvision(AlternateAdmin, OtherUser, StandardUser));
        Assert.IsFalse(ManagedViiperKey.CanProvision(AlternateAdmin, StandardUser, null));
    }

    [TestMethod]
    public void ManagedCredentialGrantsTheStandardAccountReadOnlyAccess()
    {
        FileSecurity security = ManagedViiperKey.CreateSecurity(StandardUser);
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        Assert.IsTrue(security.AreAccessRulesProtected);
        Assert.AreEqual(admins, security.GetOwner(typeof(SecurityIdentifier)));
        AuthorizationRuleCollection rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier));
        Assert.AreEqual(3, rules.Count);
        foreach (FileSystemAccessRule rule in rules)
        {
            Assert.AreEqual(AccessControlType.Allow, rule.AccessControlType);
            Assert.IsFalse(rule.IsInherited);
            if (rule.IdentityReference == StandardUser)
            {
                Assert.IsTrue(rule.FileSystemRights.HasFlag(FileSystemRights.ReadData));
                Assert.AreEqual(0, (int)(rule.FileSystemRights & (FileSystemRights.Write | FileSystemRights.Delete |
                    FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership)));
            }
            else
            {
                Assert.IsTrue(rule.IdentityReference == admins || rule.IdentityReference == system);
                Assert.AreEqual(FileSystemRights.FullControl, rule.FileSystemRights);
            }
        }
    }

    [TestMethod]
    public void ReachableInstalledBackendIsNotReadyWithoutSuccessfulAuthentication()
    {
        var status = new ViiperPrerequisiteStatus
        {
            ViiperInstalled = true,
            ViiperPackageCurrent = true,
            ServerRunning = true,
            UsbipInstalled = true,
            UsbipExecutableSafe = true,
            UsbipDriverFilesSafe = true,
            UsbipRuntimeReady = true,
        };
        Assert.IsTrue(status.Ready);
        status.InstalledAuthenticationFailure = ViiperAuthenticationRejectedException.Diagnostic;
        Assert.IsFalse(status.Ready);
        StringAssert.Contains(status.DisplayText, "authentication");
    }
}

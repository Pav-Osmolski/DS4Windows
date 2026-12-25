using System;

namespace DS4Windows.Installation
{
    // The elevated helper and the UI share only a fixed reason code through
    // the correlated log. Never put script text, paths or arguments on screen.
    internal enum InfrastructureFailure
    {
        Unknown, Package, Account, Permission, Busy, ViiperRunning, ScriptPolicy, Policy, Signature,
        ViiperTask, ControllerTask, Citrix, UsbipRuntime, UsbipAttached, UsbipRestart,
        UsbipIdentity, UsbipCleanup, UsbipInstall, UsbipRemove, ViiperKey,
        UsbPort, ApiPort, PortOwner, Ping, Commit, ViiperStage, UsbipStage, LaunchStage, VerifyStage
    }

    internal static class InfrastructureDiagnostic
    {
        internal static InfrastructureFailure ReadReason(string tail, string correlationId)
        {
            Guid id;
            if (!Guid.TryParseExact(correlationId, "N", out id) || string.IsNullOrWhiteSpace(tail))
                return InfrastructureFailure.Unknown;

            // A retry can reuse the correlation ID. Only the last record for
            // this transaction may explain it, even when earlier runs failed.
            string prefix = "=== DS4Windows setup invocation " + id.ToString("N") + " ";
            int index = tail.LastIndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (index < 0) return InfrastructureFailure.Unknown;
            int start = index + prefix.Length;
            int end = tail.IndexOfAny(new[] { '\r', '\n' }, start);
            string record = tail.Substring(start, (end < 0 ? tail.Length : end) - start);
            const string completed = "completed with exit code 1 === reason=";
            const string failed = "failed === reason=";
            string code = record.StartsWith(completed, StringComparison.Ordinal) ? record.Substring(completed.Length) :
                record.StartsWith(failed, StringComparison.Ordinal) ? record.Substring(failed.Length) : null;
            InfrastructureFailure reason;
            return Enum.TryParse(code, out reason) && Enum.IsDefined(typeof(InfrastructureFailure), reason) && reason.ToString() == code
                ? reason : InfrastructureFailure.Unknown;
        }

        internal static InfrastructureFailure FromException(Exception error)
        {
            if (error is UnauthorizedAccessException) return InfrastructureFailure.Permission;
            var windows = error as System.ComponentModel.Win32Exception;
            if (windows != null && windows.NativeErrorCode == 5) return InfrastructureFailure.Permission;
            return Classify(error.Message);
        }

        internal static InfrastructureFailure FromScript(string output)
        {
            const string marker = "Setup could not finish:";
            int last = output.LastIndexOf(marker, StringComparison.Ordinal);
            if (last >= 0)
            {
                int end = output.IndexOfAny(new[] { '\r', '\n' }, last);
                int start = last + marker.Length;
                var reason = Classify(output.Substring(start, (end < 0 ? output.Length : end) - start).Trim());
                if (reason != InfrastructureFailure.Unknown) return reason;
            }

            // Report only the last stage reached when the exception is
            // unfamiliar (including localised Windows errors).
            if (last < 0 && output.Contains("PSSecurityException"))
                return InfrastructureFailure.ScriptPolicy;
            int step = output.LastIndexOf("== Step ", StringComparison.Ordinal);
            if (step >= 0)
            {
                if (output.IndexOf("== Step 1 of 4 - Installing VIIPER", step, StringComparison.Ordinal) == step)
                    return InfrastructureFailure.ViiperStage;
                if (output.IndexOf("== Step 2 of 4 - Checking usbip-win2", step, StringComparison.Ordinal) == step)
                    return InfrastructureFailure.UsbipStage;
                if (output.IndexOf("== Step 3 of 4 - Verifying launch policy", step, StringComparison.Ordinal) == step)
                    return InfrastructureFailure.LaunchStage;
                if (output.IndexOf("== Step 4 of 4 - Verifying runtime readiness", step, StringComparison.Ordinal) == step)
                    return InfrastructureFailure.VerifyStage;
            }
            return InfrastructureFailure.Unknown;
        }

        private static InfrastructureFailure Classify(string message)
        {
            Func<string, bool> Starts = text => message.StartsWith(text, StringComparison.OrdinalIgnoreCase);
            if (Starts("Windows application control blocked viiper.exe from starting (Windows error "))
                return InfrastructureFailure.Policy;
            if (Starts("Windows could not verify the digital signature of viiper.exe (Windows error 577)."))
                return InfrastructureFailure.Signature;
            foreach (string name in new[] { "RunVIIPER", "RunDS4Windows" })
            {
                if (Starts("Refusing to overwrite, disable, or remove foreign root task '" + name + "'.") ||
                    Starts("Startup task '" + name + "' became a foreign same-name collision") ||
                    string.Equals(message, "Refusing to suspend an unverified startup task: " + name,
                        StringComparison.OrdinalIgnoreCase))
                    return name == "RunVIIPER" ? InfrastructureFailure.ViiperTask : InfrastructureFailure.ControllerTask;
            }
            if (Starts("Close the listed VIIPER process(es) outside the managed installation") ||
                Starts("A process named viiper.exe is not a verified VIIPER") ||
                Starts("Unable to stop the currently running VIIPER") || Starts("Unable to stop the existing VIIPER") ||
                Starts("VIIPER registration could not proceed because a VIIPER process") ||
                Starts("Unable to quiesce VIIPER") || Starts("Unable to quiesce DS4Windows") ||
                Starts("Close DS4Windows and VIIPER before"))
                return InfrastructureFailure.ViiperRunning;
            if (Starts("Another DS4Windows VIIPER setup is already running")) return InfrastructureFailure.Busy;
            if (Starts("Administrator permission is required") || Starts("Access to the path ") &&
                message.EndsWith("is denied.", StringComparison.OrdinalIgnoreCase))
                return InfrastructureFailure.Permission;
            if (Starts("Installer user context is incomplete") || Starts("Windows could not validate the installer user's profile") ||
                Starts("Installer user folders did not match") || Starts("Installer user identity did not match") ||
                Starts("Invalid target Windows user identity"))
                return InfrastructureFailure.Account;
            if (Starts("The managed DS4Windows installation is incomplete") ||
                Starts("The offline DS4Windows package is incomplete") ||
                Starts("Packaged usbip-win2 installer failed SHA256 verification") ||
                Starts("Packaged VIIPER failed SHA256 verification") || Starts("The packaged VIIPER SHA256 manifest") ||
                Starts("The Windows Installer managed DS4Windows payload is"))
                return InfrastructureFailure.Package;
            if (Starts("The ctxusbm service does not point to a known Citrix USB") ||
                Starts("Windows did not disable the Citrix USB monitor") ||
                Starts("Disabling the Citrix USB monitor requires explicit") ||
                Starts("Resolve the Citrix USB Monitor conflict"))
                return InfrastructureFailure.Citrix;
            if (Starts("USB/IP is installed, but Windows could not load its runtime files") ||
                Starts("Windows could not load the USB/IP runtime files after installation"))
                return InfrastructureFailure.UsbipRuntime;
            if (Starts("USBIP port(s) ") || Starts("Foreign USBIP port(s) ") ||
                Starts("DS4Windows-owned USBIP port") || Starts("USB/IP devices are still attached") ||
                Starts("USB/IP controller ") && message.Contains("has an imported or unclassified child device"))
                return InfrastructureFailure.UsbipAttached;
            if (Starts("USBIP replacement phase 1 is complete") || Starts("Identified USB/IP leftovers were removed"))
                return InfrastructureFailure.UsbipRestart;
            if (Starts("USB/IP components still remain after cleanup") || Starts("USB/IP removal is incomplete") ||
                Starts("Windows could not remove the identified USB/IP component") ||
                Starts("An old usbip2_ude.inf") || Starts("Old USBIP driver service(s) are still running"))
                return InfrastructureFailure.UsbipCleanup;
            if (Starts("Multiple exact usbip-win2") || Starts("Multiple uninstall records exactly match usbip-win2") ||
                Starts("The exact usbip-win2") || Starts("The installed usbip-win2 uninstaller is missing") ||
                Starts("USBIP files are present, but their installed version cannot") ||
                Starts("usbip-win2 ") && message.Contains("requires safe replacement"))
                return InfrastructureFailure.UsbipIdentity;
            if (Starts("usbip-win2 setup failed with exit code ")) return InfrastructureFailure.UsbipInstall;
            if (Starts("usbip-win2 uninstall failed with exit code ") || Starts("Could not start the usbip-win2 uninstaller"))
                return InfrastructureFailure.UsbipRemove;
            if (Starts("The managed VIIPER key could not be provisioned")) return InfrastructureFailure.ViiperKey;
            if (Starts("Infrastructure readiness readback failed")) return InfrastructureFailure.Commit;

            const string ready = "VIIPER installed, but Setup could not verify it is ready. ";
            if (Starts(ready + "Could not connect to loopback USB/IP port ")) return InfrastructureFailure.UsbPort;
            if (Starts(ready + "Could not connect to loopback API port ")) return InfrastructureFailure.ApiPort;
            if (Starts(ready + "The loopback USB/IP and API connections were not both owned") ||
                Starts(ready + "Both loopback ports accepted connections")) return InfrastructureFailure.PortOwner;
            if (Starts(ready + "The installed VIIPER accepted the API connection")) return InfrastructureFailure.Ping;
            if (Starts(ready)) return InfrastructureFailure.VerifyStage;
            return InfrastructureFailure.Unknown;
        }
    }
}

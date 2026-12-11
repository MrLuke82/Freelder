using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

namespace FreelderApp
{
    internal static class SecurityTests
    {
        private static int failures;
        private static void Check(bool condition, string name)
        {
            Console.WriteLine((condition ? "PASS: " : "FAIL: ") + name);
            if (!condition) failures++;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteFile(string path);

        private static DeleteRowTarget Snapshot(string path)
        { return new DeleteRowTarget(path, false, false, NativeFileDelete.ReadIdentity(path)); }
        private static bool DeleteVerified(DeleteRowTarget row)
        {
            int error;
            using (var pending = NativeFileDelete.OpenVerified(row, out error))
            {
                if (pending == null) { Console.WriteLine("OpenVerified error: " + error); return false; }
                bool ok = pending.MarkForDeletion(out error);
                if (!ok) Console.WriteLine("MarkForDeletion error: " + error);
                return ok;
            }
        }
        private static bool ExistsExact(string path)
        {
            string resolved; bool directory; int error;
            return NativePath.TryResolve(path, out resolved, out directory, out error);
        }
        private static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--child") { System.Threading.Thread.Sleep(30000); return; }
            var assembly = typeof(Program).Assembly;
            Check(assembly.GetName().Version.ToString() == "0.3.0.0", "Assembly version 0.3.0.0");
            var product = (System.Reflection.AssemblyProductAttribute)Attribute.GetCustomAttribute(assembly, typeof(System.Reflection.AssemblyProductAttribute));
            Check(product != null && product.Product == "Freelder", "Assembly product metadata");
            var info = (System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(assembly, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            Check(info != null && info.InformationalVersion == "0.3.0", "Assembly informational version");
            string exact;
            Check(NativePath.TryExactPath(@"C:\test\file. ", out exact) && exact == @"\\?\C:\test\file. ", "Preserve trailing dot and space");
            Check(NativePath.TryExactPath(@"\\server\share\file", out exact) && exact == @"\\?\UNC\server\share\file", "UNC path");
            Check(NativePath.TryExactPath(@"C:\", out exact), "Drive root");
            foreach (string bad in new[] { @"C:relative", @"C:\a\..\b", @"C:\a\*", @"C:\a:stream", @"\\.\PhysicalDrive0", @"\\?\GLOBALROOT\Device\HarddiskVolume1", @"relative.txt", @"C:\a\\b" })
                Check(!NativePath.TryExactPath(bad, out exact), "Reject unsafe path: " + bad);
            var result = new ScanResult();
            result.Items.Add(new LockItem { ProcessId = 123, IsProtected = false });
            result.Items.Add(new LockItem { ProcessId = 123, IsProtected = true });
            Check(!result.HasReleasableProcesses, "Protected row vetoes same PID");
            result.SkippedPathCount = 1;
            Check(result.ScanWarning.Length > 0, "Partial scan warning");
            string root = Path.Combine(Path.GetTempPath(), "Freelder-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string normal = Path.Combine(root, "file");
            string odd = @"\\?\" + normal + ".";
            string replacement = Path.Combine(root, "replacement.txt");
            string moved = Path.Combine(root, "moved.txt");
            string locked = Path.Combine(root, "locked.txt");
            string readOnly = Path.Combine(root, "readonly.txt");
            try
            {
                File.WriteAllText(normal, "keep me");
                Check(NativeFileDelete.RefreshMissing(odd, out failuresDummy) && File.ReadAllText(normal) == "keep me", "Missing anomalous name leaves normal sibling intact");
                IntPtr h = CreateFile(odd, 0x40000000, 7, IntPtr.Zero, 1, 0x80, IntPtr.Zero);
                Check(h != new IntPtr(-1), "Create exact trailing-dot file");
                if (h != new IntPtr(-1))
                {
                    CloseHandle(h);
                    Check(ExistsExact(odd) && File.Exists(normal), "Both names exist");
                    Check(DeleteVerified(Snapshot(odd)), "Delete exact anomalous file");
                    Check(!ExistsExact(odd) && File.ReadAllText(normal) == "keep me", "Normal sibling untouched");
                }
                File.WriteAllText(replacement, "original");
                var old = Snapshot(replacement);
                File.Move(replacement, moved);
                File.WriteAllText(replacement, "replacement");
                int error;
                using (var pending = NativeFileDelete.OpenVerified(old, out error))
                    Check(pending == null && File.ReadAllText(replacement) == "replacement", "Reject replacement after scan");
                using (var pending = NativeFileDelete.OpenVerified(Snapshot(replacement), out error))
                    Check(pending != null, "Open verified file for confirmation");
                Check(File.Exists(replacement), "Cancel leaves file intact");
                File.WriteAllText(locked, "locked");
                var lockRow = Snapshot(locked);
                using (var stream = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var pending = NativeFileDelete.OpenVerified(lockRow, out error))
                    Check(pending == null, "Respect sharing violation");
                File.WriteAllText(readOnly, "readonly");
                File.SetAttributes(readOnly, FileAttributes.ReadOnly);
                bool deleted = DeleteVerified(Snapshot(readOnly));
                if (deleted) Check(!File.Exists(readOnly), "Read-only deletion");
                else Check((File.GetAttributes(readOnly) & FileAttributes.ReadOnly) != 0, "Unsupported read-only deletion preserves attributes");
                Check(DeleteVerified(Snapshot(replacement)) && !File.Exists(replacement), "Ordinary verified deletion");
                using (var child = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--child") { UseShellExecute = false, CreateNoWindow = true }))
                {
                    try
                    {
                        long start;
                        Check(SafetyRules.TryGetStartTime(child.Handle, out start), "Read child creation time");
                        var item = new LockItem { ProcessId = child.Id, ProcessName = child.ProcessName, ProcessStartTime = start + 1 };
                        string reason;
                        Check(!SafetyRules.VerifyProcess(child, item, out reason), "Reject mismatched process creation time");
                        item.ProcessStartTime = start;
                        Check(SafetyRules.VerifyProcess(child, item, out reason), "Verify known test child");
                        item.IsProtected = true;
                        Check(!SafetyRules.VerifyProcess(child, item, out reason), "Reject protected child");

                    }
                    finally { if (!child.HasExited) { child.Kill(); child.WaitForExit(5000); } }
                }
            }
            catch (Exception ex) { failures++; Console.WriteLine(ex); }
            finally
            {
                DeleteFile(odd);
                foreach (string path in new[] { normal, replacement, moved, locked, readOnly })
                    if (File.Exists(path)) { File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); }
                Directory.Delete(root, false);
            }
            RunPerformanceTests();
            RunLanguageTests();
            Console.WriteLine("Failures: " + failures);
            Environment.ExitCode = failures == 0 ? 0 : 1;
        }
        private static void RunPerformanceTests()
        {
            string root = Path.Combine(Path.GetTempPath(), "Freelder-scan-" + Guid.NewGuid().ToString("N"));
            string sub = Path.Combine(root, "sub");
            string file = Path.Combine(root, "one.txt");
            Directory.CreateDirectory(sub);
            try
            {
                File.WriteAllText(file, "one");
                File.WriteAllText(Path.Combine(sub, "two.txt"), "two");
                var progress = new System.Collections.Generic.List<ScanProgress>();
                var scan = TargetScanner.Scan(root, CancellationToken.None, progress.Add);
                Check(scan.ResolveError == 0 && scan.TargetIsDirectory && scan.FilesScanned == 2 && scan.DirectoriesScanned == 2, "Directory scan counts root, child and two files");
                Check(progress.Count >= 2 && progress[0].Files == 0 && progress[progress.Count - 1].Files == 2 && progress[0].Percent == -1, "Directory progress snapshots and unknown total");
                var single = TargetScanner.Scan(file, CancellationToken.None, null);
                Check(single.ResolveError == 0 && !single.TargetIsDirectory && single.FilesScanned == 1 && single.DirectoriesScanned == 0, "Single file count");
                var missing = TargetScanner.Scan(Path.Combine(root, "missing.txt"), CancellationToken.None, null);
                Check(missing.ResolveError != 0 && missing.FilesScanned == 0, "Missing target is not a successful scan");
                using (var cancel = new CancellationTokenSource())
                {
                    cancel.Cancel();
                    bool stopped = false;
                    try { TargetScanner.Scan(root, cancel.Token, null); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped, "Pre-cancelled scan stops");
                    stopped = false;
                    try { DirectHandleScanner.GetProcessesHoldingPath(file, cancel.Token); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped, "Handle scanner respects pre-cancellation");
                }
                using (var cancel = new CancellationTokenSource())
                {
                    bool stopped = false;
                    try { TargetScanner.Scan(root, cancel.Token, delegate(ScanProgress update) { cancel.Cancel(); }); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped, "Cancellation during scan discards result");
                }
                using (var cancel = new CancellationTokenSource())
                {
                    string exactRoot;
                    NativePath.TryExactPath(root, out exactRoot);
                    int visits = 0;
                    bool stopped = false;
                    try { NativePath.Enumerate(exactRoot, cancel.Token, delegate(NativePath.Entry entry) { visits++; cancel.Cancel(); }); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped && visits == 1, "Streaming enumeration stops after cancellation");
                }
                var again = TargetScanner.Scan(root, CancellationToken.None, null);
                Check(again.FilesScanned == 2 && File.ReadAllText(file) == "one", "Rescan works and files are unchanged");
                string report = ScanReport.Format(root, "Completata", "test", new ScanProgress(scan, 100), scan, TimeSpan.Zero);
                Check(report.Contains("Freelder 0.3.0") && report.Contains("File analizzati: 2") && report.Contains("Cartelle analizzate: 2") && report.Contains(root), "Report includes version, path and counts");
                string partial = ScanReport.Format(root, "Annullata", "test", null, null, TimeSpan.Zero);
                Check(partial.Contains("Annullata") && !partial.Contains("Accesso DELETE radice"), "Cancelled report does not imply a verified result");
            }
            catch (Exception ex) { failures++; Console.WriteLine(ex); }
            finally { Directory.Delete(root, true); }
        }
        private static void RunLanguageTests()
        {
            Check(!Language.Resolve(null, "it"), "Italian Windows default");
            Check(Language.Resolve(null, "de"), "English fallback for unsupported locale");
            Check(Language.Resolve("en", "it") && !Language.Resolve("it", "en"), "Saved language overrides system language");
            Check(!Language.Resolve("invalid", "it"), "Invalid saved preference falls back to system language");
            Language.Select(true);
            try
            {
                Check(Language.Text("Italiano", "English") == "English", "English text selection");
                var scan = new ScanResult { FilesScanned = 2, DirectoriesScanned = 1, SkippedPathCount = 1 };
                string report = ScanReport.Format(@"C:\test", "Completed", "test", new ScanProgress(scan, 100), scan, TimeSpan.Zero);
                Check(report.Contains("Files scanned: 2") && report.Contains("Folders scanned: 1") && report.Contains(@"C:\test"), "English report preserves path and counts");
                Check(scan.ScanWarning.Contains("Partial scan:") && scan.ScanWarning.Contains("skipped"), "English partial scan warning");
                var item = new LockItem { ProcessId = 123, IsProtected = true, ProtectionReason = "test" };
                Check(item.SafetyText == "PROTECTED — test", "English protected process label");
            }
            finally { Language.Select(false); }
            Check(Language.Text("Italiano", "English") == "Italiano", "Italian text selection restored");
        }
        private static int failuresDummy;
    }
}
